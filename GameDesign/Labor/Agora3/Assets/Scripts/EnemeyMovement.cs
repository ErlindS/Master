using UnityEngine;
using UnityEngine.AI;
using TMPro;

// Kunde (die roten Kugeln, früher die Gegner).
// Er kommt durch einen Eingang aufs Brett, läuft zu einem freien Platz an der
// Theke und zeigt in einer Sprechblase, was er haben will. Rollt der Ball mit
// dem passenden Produkt zu ihm, bezahlt er und geht zufrieden. Läuft seine
// Geduld ab, geht er verärgert (kostet Ruf).
//
// Bewegung wie bisher: Der NavMeshAgent rechnet auf dem festen NavMesh an der
// Ausgangslage des Bretts, die sichtbare Position wird um den Brett-Versatz verschoben.
public class EnemyMovement : MonoBehaviour
{
    public enum State { Arriving, Waiting, Leaving }

    // Reference to the player's transform.
    public Transform player;

    // Das bewegliche Spielfeld (wird automatisch gesucht, falls leer).
    public Transform board;

    [Tooltip("Abstand (waagerecht, Mitte zu Mitte), ab dem der Ball dem Kunden etwas übergeben kann")]
    public float catchDistance = 1.25f;

    [Header("Kunde")]
    public float walkSpeed = 3f;
    public float bubbleHeight = 2.1f;
    [Tooltip("Gesamtgröße der Sprechblase")]
    public float bubbleScale = 0.8f;
    public Color bubbleColorHappy = new Color(0.45f, 0.95f, 0.45f);
    public Color bubbleColorAngry = new Color(1f, 0.35f, 0.3f);

    public State CurrentState { get; private set; } = State.Arriving;
    public TradeCatalog.Product Wish { get; private set; }
    public TradeCatalog.CustomerType BuyerType { get; private set; }
    public float PatienceLeft => patience;
    public float Patience01 => maxPatience > 0f ? patience / maxPatience : 0f;
    public int CounterSlot { get; private set; } = -1;
    public int EffectiveReward => ball != null ? ball.GetSaleReward(baseReward) : baseReward;
    public bool IsInfected { get; set; }

    private BallGameLogic ball;
    private LevelManager shop;
    private NavMeshAgent navMeshAgent;
    private Vector3 boardStartPosition;
    private Vector3 counterNav, exitNav;
    private float patience, maxPatience;
    private int baseReward;

    private Transform bubble;
    private Material borderMaterial;
    private Material barMaterial;
    private Transform patienceBar;
    private TextMeshPro headerLabel;
    private GameObject deliverRing;
    private TextMeshPro deliverTag;
    private float leaveTimer;

    // Awake statt Start: Der LevelManager klont Kunden und platziert sie
    // sofort danach mit Teleport() – dafür muss alles schon eingerichtet sein.
    void Awake()
    {
        navMeshAgent = GetComponent<NavMeshAgent>();
        navMeshAgent.autoBraking = true;
        navMeshAgent.stoppingDistance = 0.05f;
        navMeshAgent.acceleration = 20f;
        navMeshAgent.angularSpeed = 720f;

        if (player != null) ball = player.GetComponent<BallGameLogic>();

        PlaygroundMovement playground = board != null
            ? board.GetComponent<PlaygroundMovement>()
            : FindAnyObjectByType<PlaygroundMovement>();

        if (playground != null)
        {
            board = playground.transform;
            boardStartPosition = playground.StartPosition;
            navMeshAgent.updatePosition = false;
        }
        else board = null;
    }

    // Vom LevelManager direkt nach dem Klonen aufgerufen (NavMesh-Koordinaten)
    public void Setup(LevelManager shop, BallGameLogic ball, TradeCatalog.Product wish,
                      TradeCatalog.CustomerType buyerType, float patience,
                      int reward, int counterSlot, Vector3 counterNav, Vector3 exitNav)
    {
        this.shop = shop;
        this.ball = ball;
        if (ball != null) player = ball.transform;
        Wish = wish;
        BuyerType = buyerType;
        maxPatience = this.patience = patience;
        this.baseReward = reward;
        CounterSlot = counterSlot;
        this.counterNav = counterNav;
        this.exitNav = exitNav;

        ApplyBuyerColor();

        navMeshAgent.speed = walkSpeed;
        CurrentState = State.Arriving;
        if (navMeshAgent.isOnNavMesh) navMeshAgent.SetDestination(counterNav);
        CreateBubble();
    }

    void ApplyBuyerColor()
    {
        Color c = TradeCatalog.ProfileOf(BuyerType).color;
        foreach (Renderer r in GetComponentsInChildren<Renderer>())
        {
            Material m = new Material(r.sharedMaterial);
            m.color = c;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", c * 0.25f);
            }
            r.material = m;
        }
    }

    public void RefreshRewardLabel()
    {
        if (headerLabel == null) return;
        TradeCatalog.CustomerProfile profile = TradeCatalog.ProfileOf(BuyerType);
        headerLabel.text = $"<color=#FFFFFF><b>{profile.name.ToUpper()}</b></color>  <color=#FFE680><b>+{EffectiveReward} G</b></color>";
    }

    public void AttachAccessory(GameObject accessory)
    {
        if (accessory == null) return;
        accessory.transform.SetParent(transform, false);
    }

    public void SetBodyTint(Color color, float emission = 0.25f)
    {
        foreach (Renderer r in GetComponentsInChildren<Renderer>())
        {
            if (bubble != null && r.transform.IsChildOf(bubble)) continue;
            Material m = new Material(r.sharedMaterial);
            m.color = color;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", color * emission);
            }
            r.material = m;
        }
    }

    public void SetWalkSpeedMultiplier(float multiplier)
    {
        if (navMeshAgent != null)
            navMeshAgent.speed = Mathf.Max(0.4f, walkSpeed * multiplier);
    }

    public void Teleport(Vector3 navMeshPosition)
    {
        navMeshAgent.Warp(navMeshPosition);
        if (board != null)
            transform.position = navMeshAgent.nextPosition + (board.position - boardStartPosition);
        // Nach einem NavMesh-Neubau das aktuelle Ziel wieder setzen
        if (navMeshAgent.isOnNavMesh && Wish != null)
            navMeshAgent.SetDestination(CurrentState == State.Leaving ? exitNav : counterNav);
    }

    // Nach einem NavMesh-Neubau (neue Zufallsmauern) wieder auf dem NavMesh einrasten
    public void OnNavMeshRebuilt()
    {
        if (navMeshAgent == null) return;
        Vector3 pos = navMeshAgent.nextPosition;
        if (NavMesh.SamplePosition(pos, out NavMeshHit hit, 3f, NavMesh.AllAreas)) pos = hit.position;
        Teleport(pos);
    }

    void Update()
    {
        Vector3 boardDelta = board != null ? board.position - boardStartPosition : Vector3.zero;
        if (board != null) transform.position = navMeshAgent.nextPosition + boardDelta;

        if (Wish == null) return; // nur die Vorlage
        if (ball != null && ball.IsPaused) return;
        if (ball != null && ball.IsGameOver && CurrentState != State.Leaving) Leave(false);

        switch (CurrentState)
        {
            case State.Arriving:
                if (ReachedDestination()) CurrentState = State.Waiting;
                TryReceive(); // auch schon unterwegs annehmen
                break;

            case State.Waiting:
                patience -= Time.deltaTime;
                if (patience <= 0f) { Leave(true); break; }
                TryReceive();
                break;

            case State.Leaving:
                leaveTimer += Time.deltaTime;
                if (ReachedDestination() || leaveTimer > 12f)
                {
                    // Schrumpfen und verschwinden
                    transform.localScale = Vector3.MoveTowards(transform.localScale, Vector3.zero, 3f * Time.deltaTime);
                    if (transform.localScale.x <= 0.01f) Destroy(gameObject);
                }
                break;
        }

        UpdateBubble();
    }

    bool ReachedDestination()
    {
        if (!navMeshAgent.isOnNavMesh || navMeshAgent.pathPending) return false;
        return navMeshAgent.remainingDistance <= 0.15f;
    }

    // Ball nah genug und hat das gewünschte Produkt dabei?
    void TryReceive()
    {
        if (player == null || ball == null) return;
        Vector3 diff = player.position - transform.position;
        diff.y = 0f;
        if (diff.sqrMagnitude > catchDistance * catchDistance) return;

        int rawTip = Mathf.RoundToInt(Patience01 * 3f) + ball.ExtraTipBonus; // schnell bedient = Trinkgeld
        int tip = Mathf.RoundToInt(rawTip * ball.EffectiveTipMultiplier);
        int totalPayout = EffectiveReward + tip;
        if (ball.TryDeliver(Wish.name, totalPayout, BuyerType))
        {
            if (shop != null) shop.OnCustomerServed(this, totalPayout);
            Leave(false);
        }
    }

    void Leave(bool angry)
    {
        if (CurrentState == State.Leaving) return;
        CurrentState = State.Leaving;
        if (angry && shop != null) shop.OnCustomerAngry(this);
        if (shop != null) shop.OnCustomerLeaving(this);
        if (navMeshAgent.isOnNavMesh) navMeshAgent.SetDestination(exitNav);
        if (bubble != null) Destroy(bubble.gameObject);
        if (deliverRing != null) Destroy(deliverRing);
    }

    // ---------- Sprechblase ----------

    const float BubbleWidth = 3.55f, BubbleHeight = 2.25f;

    // Weiße Sprechblase mit farbigem Fraktions-Balken (BÜRGER / POLITIKER / UNTERNEHMER):
    //   oben: farbiger Balken mit Kundentyp + Erlös
    //   Mitte: benötigte Teile + Pfeil + kombinierter geteilter Farbkreis
    //   unten: Geduld-Balken + leuchtender Bodenring, wenn das fertige Produkt bereit ist
    void CreateBubble()
    {
        bubble = new GameObject("WishBubble").transform;
        bubble.SetParent(transform, false);
        bubble.localPosition = Vector3.up * bubbleHeight;
        bubble.localScale = Vector3.one * bubbleScale;

        borderMaterial = UnlitMaterial(bubbleColorHappy);
        Material white = UnlitMaterial(Color.white);
        Color factionColor = TradeCatalog.ProfileOf(BuyerType).color;

        // Rand & Hintergrund
        Quad("Border", new Vector3(0f, 0f, 0.02f), new Vector2(BubbleWidth + 0.16f, BubbleHeight + 0.16f), borderMaterial);
        Quad("Background", Vector3.zero, new Vector2(BubbleWidth, BubbleHeight), white);
        // Farbiger Fraktions-Kopfbalken (damit man sofort sieht, wen man bedient)
        Quad("FactionHeader", new Vector3(0f, 0.78f, -0.008f), new Vector2(BubbleWidth - 0.06f, 0.56f), UnlitMaterial(factionColor));
        // Zipfel nach unten zum Kunden
        Quad("Tail", new Vector3(0f, -BubbleHeight / 2f - 0.05f, 0.02f), new Vector2(0.45f, 0.45f), borderMaterial)
            .localRotation = Quaternion.Euler(0f, 0f, 45f);

        // Käufertyp + Erlös auf dem farbigen Kopfbalken
        GameObject headerGo = new GameObject("HeaderLabel");
        headerGo.transform.SetParent(bubble, false);
        headerGo.transform.localPosition = new Vector3(0f, 0.78f, -0.02f);
        headerLabel = headerGo.AddComponent<TextMeshPro>();
        headerLabel.rectTransform.sizeDelta = new Vector2(BubbleWidth - 0.14f, 0.52f);
        headerLabel.alignment = TextAlignmentOptions.Center;
        headerLabel.fontSize = 3.0f;
        headerLabel.richText = true;
        headerLabel.textWrappingMode = TextWrappingModes.NoWrap;
        RefreshRewardLabel();

        // Links: benötigte Einzelteile als farbige Kästchen -> rechts: kombinierter geteilter Farbkreis
        int n = Wish.parts.Length;
        float partSize = n >= 3 ? 0.42f : 0.50f;
        float spacing = n >= 3 ? 0.50f : 0.62f;
        float leftCenter = -0.68f;
        for (int i = 0; i < n; i++)
        {
            float x = leftCenter + (i - (n - 1) / 2f) * spacing;
            string part = Wish.parts[i];
            Quad("Icon " + part, new Vector3(x, -0.06f, -0.01f), new Vector2(partSize, partSize),
                 UnlitMaterial(TradeCatalog.ColorOf(part)));
        }

        // Pfeil "→" zwischen Teilen und kombiniertem Farbkreis
        GameObject arrowGo = new GameObject("CombineArrow");
        arrowGo.transform.SetParent(bubble, false);
        arrowGo.transform.localPosition = new Vector3(0.32f, -0.06f, -0.02f);
        TextMeshPro arrow = arrowGo.AddComponent<TextMeshPro>();
        arrow.rectTransform.sizeDelta = new Vector2(0.6f, 0.5f);
        arrow.alignment = TextAlignmentOptions.Center;
        arrow.fontSize = 3.4f;
        arrow.color = new Color(0.25f, 0.27f, 0.32f);
        arrow.text = "<b>→</b>";

        // Kombinierter Farbkreis (z. B. halb Braun / halb Blau-Grau)
        ProceduralPropFactory.CreateSplitCircleBadge("CombinedCircle", bubble, new Vector3(1.02f, -0.06f, -0.015f), 0.88f, Wish, false);

        // "LIEFERN!"-Hinweis über der Blase (leuchtet auf, wenn der Spieler das Produkt dabei hat)
        GameObject deliverGo = new GameObject("DeliverTag");
        deliverGo.transform.SetParent(bubble, false);
        deliverGo.transform.localPosition = new Vector3(0f, 1.38f, -0.02f);
        deliverTag = deliverGo.AddComponent<TextMeshPro>();
        deliverTag.rectTransform.sizeDelta = new Vector2(BubbleWidth, 0.5f);
        deliverTag.alignment = TextAlignmentOptions.Center;
        deliverTag.fontSize = 3.6f;
        deliverTag.richText = true;
        deliverTag.text = "<color=#55FF77><b>▼ LIEFERN! ▼</b></color>";
        deliverTag.gameObject.SetActive(false);

        // Leuchtender Bodenring unter dem Kunden, wenn er jetzt bedient werden kann
        deliverRing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        deliverRing.name = "DeliverHighlightRing";
        Destroy(deliverRing.GetComponent<Collider>());
        deliverRing.transform.SetParent(transform, false);
        deliverRing.transform.localPosition = Vector3.up * 0.05f;
        deliverRing.transform.localScale = new Vector3(1.85f, 0.02f, 1.85f);
        deliverRing.GetComponent<Renderer>().material = ProceduralPropFactory.MakeTransparent(
            new Color(factionColor.r, factionColor.g, factionColor.b, 0.55f), 0.85f);
        deliverRing.SetActive(false);

        // Geduld-Balken
        barMaterial = UnlitMaterial(bubbleColorHappy);
        patienceBar = Quad("PatienceBar", new Vector3(0f, -0.84f, -0.01f), new Vector2(BubbleWidth - 0.3f, 0.14f), barMaterial);
    }

    Transform Quad(string name, Vector3 localPos, Vector2 size, Material mat)
    {
        GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        q.name = name;
        Destroy(q.GetComponent<Collider>());
        q.transform.SetParent(bubble, false);
        q.transform.localPosition = localPos;
        q.transform.localScale = new Vector3(size.x, size.y, 1f);
        Renderer r = q.GetComponent<Renderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return q.transform;
    }

    // Unbeleuchtet, damit die Farben in der Blase klar und hell bleiben
    static Material UnlitMaterial(Color color)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Unlit/Color");
        Material m = shader != null ? new Material(shader) : new Material(Shader.Find("Standard"));
        m.color = color;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
        return m;
    }

    void SetColor(Material m, Color c)
    {
        m.color = c;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
    }

    void UpdateBubble()
    {
        if (bubble == null) return;
        Camera cam = Camera.main;
        if (cam != null) bubble.rotation = cam.transform.rotation;

        float k = Patience01;
        Color c = Color.Lerp(bubbleColorAngry, bubbleColorHappy, k);
        SetColor(borderMaterial, c);
        SetColor(barMaterial, c);
        float full = BubbleWidth - 0.3f;
        patienceBar.localScale = new Vector3(Mathf.Max(0.001f, full * k), 0.14f, 1f);
        patienceBar.localPosition = new Vector3(-full / 2f * (1f - k), -0.84f, -0.01f);

        // Leucht-Markierung, wenn der Spieler das gewünschte fertige Produkt dabei hat
        bool canDeliver = ball != null && Wish != null && CurrentState != State.Leaving && ball.Has(Wish.name);
        if (deliverTag != null) deliverTag.gameObject.SetActive(canDeliver);
        if (deliverRing != null)
        {
            deliverRing.SetActive(canDeliver);
            if (canDeliver)
            {
                float s = 1.75f + 0.28f * Mathf.Sin(Time.time * 7f);
                deliverRing.transform.localScale = new Vector3(s, 0.02f, s);
            }
        }

        // Kurz vor Schluss wippt die Blase ungeduldig
        float wobble = k < 0.25f ? Mathf.Sin(Time.time * 20f) * 0.06f : 0f;
        bubble.localPosition = Vector3.up * (bubbleHeight + wobble);
    }
}
