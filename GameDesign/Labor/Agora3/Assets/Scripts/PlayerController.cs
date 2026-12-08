using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

// Der Ball ist der Händler: Er trägt ein kleines Inventar (Teile und fertige
// Produkte), hat Münzen und einen Ruf. Unzufriedene Kunden kosten Ruf.
//   Gewonnen: coinsToWin Münzen verdient
//   Verloren: Ruf ist auf 0
// Die getragenen Dinge kreisen als kleine Würfel (Teile) bzw. Kugeln (Produkte) um den Ball.
public class BallGameLogic : MonoBehaviour
{
    public TextMeshProUGUI countText;
    public GameObject winTextObject;

    [Header("Handel")]
    public int startCoins = 6;
    public int coinsToWin = 60;
    [Tooltip("Runden-Highscore-Modus: Spiel endet nicht bei coinsToWin, sondern läuft über Runden weiter")]
    public bool endlessRounds = true;
    [Tooltip("So viele Dinge (Teile + Produkte) kann der Ball gleichzeitig tragen")]
    public int maxInventory = 4;

    [Header("Ruf (Leben)")]
    [Tooltip("So viele Kunden dürfen unzufrieden gehen, bevor das Spiel verloren ist")]
    public int lives = 3;

    [Header("Inventar-Anzeige")]
    public float orbitRadius = 0.85f;
    public float orbitHeight = 0.55f;
    public float orbitSpeed = 90f;

    // Ein Kunde ist unzufrieden gegangen (Kamera wackelt)
    public event System.Action Hit;
    // Ein Käufer-Bonus hat sich geändert (z. B. Preise am Markt aktualisieren)
    public event System.Action BonusesChanged;

    public int Coins { get; private set; }
    public int Served { get; private set; }
    public int Highscore { get; private set; }
    public int HappyPoliticians { get; private set; }
    public int HappyCitizens { get; private set; }
    public int HappyBankers { get; private set; }
    public bool IsPaused { get; set; }

    // Karten-Boosts aus dem Runden-Shop
    private float cardSaleBonus;
    private float cardSpeedBonus;
    private float cardBuyDiscount;
    public float PatienceMultiplier { get; private set; } = 1f;
    public float BallSpeedMultiplier { get; private set; } = 1f;
    public float PopulationBuffMultiplier { get; private set; } = 1f;
    public float WallSpawnChanceMultiplier { get; private set; } = 1f;
    public int ExtraTipBonus { get; private set; }
    public int ExtraFactoryStock { get; private set; }

    // Boni durch zufriedene Käufer (* PopulationBuffMultiplier) + gekaufte Aktionskarten:
    //   Politiker (blau): Steuer runter -> Verkauf bringt mehr ein (+15%) & Einkauf etwas günstiger (-8%)
    //   Bürger    (rot):  Maschinen produzieren & Kombinieren schneller (+20% Tempo)
    //   Bänker    (grün): Waren billiger einkaufen (-20% Einkaufspreis)
    public float SaleMultiplier => 1f + HappyPoliticians * 0.15f * PopulationBuffMultiplier + cardSaleBonus;
    public float SpeedMultiplier => Mathf.Min(4.5f, 1f + HappyCitizens * 0.20f * PopulationBuffMultiplier + cardSpeedBonus);
    public float BuyDiscount01 => Mathf.Min(0.85f,
        (HappyBankers * 0.20f + Mathf.Min(0.32f, HappyPoliticians * 0.08f)) * PopulationBuffMultiplier + cardBuyDiscount);
    public float BuyMultiplier => 1f - BuyDiscount01;

    private const string HighscoreKey = "Agora3_Highscore";

    public int GetBuyPrice(int basePrice)
    {
        if (basePrice <= 0) return 0;
        return Mathf.Max(1, Mathf.FloorToInt(basePrice * BuyMultiplier));
    }

    public int GetSaleReward(int baseReward)
    {
        return Mathf.Max(1, Mathf.RoundToInt(baseReward * SaleMultiplier));
    }

    public IReadOnlyList<string> Inventory => inventory;
    public bool IsFull => inventory.Count >= maxInventory;
    public bool HasWon { get; private set; }
    public bool HasLost { get; private set; }
    public bool IsGameOver => HasWon || HasLost;

    private readonly List<string> inventory = new List<string>();
    private readonly List<GameObject> inventoryVisuals = new List<GameObject>();
    private Transform orbit;
    private Material baseMaterial;

    // Drei visuelle Käufer-Anzeigen (jeweils 3 Rechtecke: Politiker, Bürger, Bänker)
    private const int BuyerSlotsPerType = 3;
    private readonly Image[,] buyerSlotFills = new Image[3, BuyerSlotsPerType];
    private static readonly Color EmptySlotFillColor = new Color(0.10f, 0.12f, 0.16f, 0.85f);

    void Awake()
    {
        Coins = startCoins;
        Highscore = PlayerPrefs.GetInt(HighscoreKey, 0);
        orbit = new GameObject("InventoryOrbit").transform;

        GameObject temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
        baseMaterial = temp.GetComponent<Renderer>().sharedMaterial;
        Destroy(temp);
    }

    void Start()
    {
        FindMissingUi();
        if (winTextObject != null) winTextObject.SetActive(false);
        if (countText != null)
        {
            // Platz für die Geldanzeige oben links
            countText.rectTransform.sizeDelta = new Vector2(400f, 50f);
            countText.textWrappingMode = TextWrappingModes.NoWrap;
            countText.richText = true;
            countText.fontSize = 30f;
            countText.outlineWidth = 0.15f;
            countText.outlineColor = Color.black;
        }
        CreateBuyerMetersUi();
        RefreshUi();
    }

    void OnDestroy()
    {
        if (orbit != null) Destroy(orbit.gameObject);
    }

    // Falls die Verknüpfungen im Inspector verloren gegangen sind:
    // Texte über ihren Namen in der Szene suchen ("CountText" / "WinText").
    void FindMissingUi()
    {
        if (countText != null && winTextObject != null) return;

        TextMeshProUGUI[] texts = FindObjectsByType<TextMeshProUGUI>(FindObjectsInactive.Include);
        foreach (TextMeshProUGUI t in texts)
        {
            if (countText == null && t.name == "CountText") countText = t;
            if (winTextObject == null && t.name == "WinText") winTextObject = t.gameObject;
        }

        if (countText == null || winTextObject == null)
            Debug.LogWarning("BallGameLogic: CountText oder WinText nicht gefunden – bitte im Inspector zuweisen.", this);
    }

    void Update()
    {
        Keyboard kb = Keyboard.current;
        Gamepad pad = Gamepad.current;

        // Q / Gamepad-West: ältestes Ding wegwerfen (falls man sich verkauft hat)
        bool drop = (kb != null && (kb.qKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame))
                    || (pad != null && pad.buttonWest.wasPressedThisFrame);
        if (drop && !IsGameOver && !IsPaused && inventory.Count > 0)
        {
            inventory.RemoveAt(0);
            InventoryChanged();
        }

        // R: nach Spielende neu starten
        bool restart = (kb != null && kb.rKey.wasPressedThisFrame) || (pad != null && pad.startButton.wasPressedThisFrame);
        if (restart && IsGameOver)
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);

        UpdateOrbit();
    }

    // ---------- Inventar ----------

    public bool TryAdd(string item)
    {
        if (IsFull || IsGameOver) return false;
        inventory.Add(item);
        InventoryChanged();
        return true;
    }

    public int CountOf(string item)
    {
        int n = 0;
        foreach (string i in inventory) if (i == item) n++;
        return n;
    }

    public bool Has(string item) => inventory.Contains(item);

    // Sind alle Teile des Rezepts (mit Mehrfachnennung) im Inventar?
    public bool HasAll(IList<string> parts)
    {
        List<string> rest = new List<string>(inventory);
        foreach (string p in parts)
            if (!rest.Remove(p)) return false;
        return true;
    }

    // Teile, die für das Rezept noch fehlen
    public List<string> Missing(IList<string> parts)
    {
        List<string> rest = new List<string>(inventory);
        List<string> missing = new List<string>();
        foreach (string p in parts)
            if (!rest.Remove(p)) missing.Add(p);
        return missing;
    }

    // Ersetzt die Teile durch das fertige Produkt
    public bool Assemble(TradeCatalog.Product product)
    {
        if (!HasAll(product.parts)) return false;
        foreach (string p in product.parts) inventory.Remove(p);
        inventory.Add(product.name);
        InventoryChanged();
        return true;
    }

    // ---------- Geld & Kunden ----------

    public bool TryPay(int amount)
    {
        if (Coins < amount || IsGameOver) return false;
        Coins -= amount;
        RefreshUi();
        return true;
    }

    // Boost-Karte im Runden-Shop kaufen & sofort anwenden
    public bool TryBuyBoost(TradeCatalog.BoostCard card)
    {
        if (card == null || IsGameOver) return false;
        if (!TryPay(card.cost)) return false;

        switch (card.kind)
        {
            case TradeCatalog.BoostKind.ProductionSpeed:   cardSpeedBonus += 0.25f; break;
            case TradeCatalog.BoostKind.SaleRevenue:       cardSaleBonus += 0.20f; break;
            case TradeCatalog.BoostKind.BuyDiscount:       cardBuyDiscount += 0.15f; break;
            case TradeCatalog.BoostKind.InventorySlot:     maxInventory += 1; break;
            case TradeCatalog.BoostKind.BallSpeed:         BallSpeedMultiplier += 0.20f; break;
            case TradeCatalog.BoostKind.CustomerPatience:  PatienceMultiplier += 0.25f; break;
            case TradeCatalog.BoostKind.ExtraTip:          ExtraTipBonus += 3; break;
            case TradeCatalog.BoostKind.RestoreReputation:       lives += 1; break;
            case TradeCatalog.BoostKind.FactoryStorage:          ExtraFactoryStock += 1; break;
            case TradeCatalog.BoostKind.FewerWallSpawns:         WallSpawnChanceMultiplier *= 0.60f; break;
            case TradeCatalog.BoostKind.StrongerPopulationBuffs: PopulationBuffMultiplier += 0.50f; break;
        }

        RefreshUi();
        BonusesChanged?.Invoke();
        return true;
    }

    // Kunde bekommt sein Produkt -> Münzen + Käufer-Bonus
    public bool TryDeliver(string product, int reward, TradeCatalog.CustomerType customerType)
    {
        if (IsGameOver || !inventory.Remove(product)) return false;
        Coins += reward;
        Served++;
        if (Served > Highscore)
        {
            Highscore = Served;
            PlayerPrefs.SetInt(HighscoreKey, Highscore);
            PlayerPrefs.Save();
        }
        switch (customerType)
        {
            case TradeCatalog.CustomerType.Politician: HappyPoliticians++; break;
            case TradeCatalog.CustomerType.Citizen:    HappyCitizens++;    break;
            case TradeCatalog.CustomerType.Banker:     HappyBankers++;     break;
        }
        InventoryChanged();
        BonusesChanged?.Invoke();
        if (!endlessRounds && Coins >= coinsToWin) EndGame(true);
        return true;
    }

    public bool TryDeliver(string product, int reward) =>
        TryDeliver(product, reward, TradeCatalog.CustomerType.Citizen);

    // Kunde ist unzufrieden gegangen
    public void LoseReputation()
    {
        if (IsGameOver) return;
        lives = Mathf.Max(0, lives - 1);
        Hit?.Invoke();
        RefreshUi();
        if (lives <= 0) EndGame(false);
    }

    void EndGame(bool won)
    {
        HasWon = won;
        HasLost = !won;
        RefreshUi();
        if (winTextObject != null)
        {
            winTextObject.SetActive(true);
            winTextObject.GetComponent<TextMeshProUGUI>().text = won
                ? $"Gewonnen!\n<size=50%>Happy-Score: {Served}  |  Highscore: {Highscore} – R für neues Spiel</size>"
                : $"Spiel vorbei!\n<size=50%>Happy-Score: {Served}  |  Highscore: {Highscore}\nR für neues Spiel</size>";
        }
    }

    // ---------- Anzeige ----------

    void InventoryChanged()
    {
        RebuildVisuals();
        RefreshUi();
    }

    void CreateBuyerMetersUi()
    {
        Canvas canvas = countText != null ? countText.canvas : FindAnyObjectByType<Canvas>();
        if (canvas == null) return;

        GameObject root = new GameObject("BuyerMeters", typeof(RectTransform));
        root.transform.SetParent(canvas.transform, false);
        RectTransform rootRt = root.GetComponent<RectTransform>();
        rootRt.anchorMin = rootRt.anchorMax = rootRt.pivot = new Vector2(0f, 1f);
        rootRt.anchoredPosition = new Vector2(18f, -64f);
        rootRt.sizeDelta = new Vector2(160f, 120f);

        TradeCatalog.CustomerType[] types =
        {
            TradeCatalog.CustomerType.Politician,
            TradeCatalog.CustomerType.Citizen,
            TradeCatalog.CustomerType.Banker
        };

        const float slotW = 36f;
        const float slotH = 22f;
        const float gapX = 8f;
        const float gapY = 10f;
        const float border = 3f;

        for (int row = 0; row < types.Length; row++)
        {
            Color typeColor = TradeCatalog.ProfileOf(types[row]).color;
            for (int col = 0; col < BuyerSlotsPerType; col++)
            {
                GameObject frame = new GameObject($"BuyerSlot_{row}_{col}", typeof(RectTransform), typeof(Image));
                frame.transform.SetParent(root.transform, false);
                RectTransform frameRt = frame.GetComponent<RectTransform>();
                frameRt.anchorMin = frameRt.anchorMax = frameRt.pivot = new Vector2(0f, 1f);
                frameRt.anchoredPosition = new Vector2(col * (slotW + gapX), -row * (slotH + gapY));
                frameRt.sizeDelta = new Vector2(slotW, slotH);
                frame.GetComponent<Image>().color = typeColor;

                GameObject inner = new GameObject("Fill", typeof(RectTransform), typeof(Image));
                inner.transform.SetParent(frame.transform, false);
                RectTransform innerRt = inner.GetComponent<RectTransform>();
                innerRt.anchorMin = Vector2.zero;
                innerRt.anchorMax = Vector2.one;
                innerRt.offsetMin = new Vector2(border, border);
                innerRt.offsetMax = new Vector2(-border, -border);
                Image fillImg = inner.GetComponent<Image>();
                fillImg.color = EmptySlotFillColor;
                buyerSlotFills[row, col] = fillImg;
            }
        }
    }

    void RefreshUi()
    {
        if (countText != null)
            countText.text = $"<b>Geld:</b> <color=#FFD94A>{Coins} G</color>";

        int[] counts = { HappyPoliticians, HappyCitizens, HappyBankers };
        TradeCatalog.CustomerType[] types =
        {
            TradeCatalog.CustomerType.Politician,
            TradeCatalog.CustomerType.Citizen,
            TradeCatalog.CustomerType.Banker
        };

        for (int row = 0; row < types.Length; row++)
        {
            Color filledColor = TradeCatalog.ProfileOf(types[row]).color;
            for (int col = 0; col < BuyerSlotsPerType; col++)
            {
                Image img = buyerSlotFills[row, col];
                if (img == null) continue;
                img.color = col < counts[row] ? filledColor : EmptySlotFillColor;
            }
        }
    }

    void RebuildVisuals()
    {
        foreach (GameObject v in inventoryVisuals) Destroy(v);
        inventoryVisuals.Clear();

        foreach (string item in inventory)
        {
            bool part = TradeCatalog.IsPart(item);
            GameObject v = GameObject.CreatePrimitive(part ? PrimitiveType.Cube : PrimitiveType.Sphere);
            v.name = "Carry " + item;
            Destroy(v.GetComponent<Collider>());
            v.transform.SetParent(orbit, false);
            v.transform.localScale = Vector3.one * (part ? 0.28f : 0.4f);
            Material m = new Material(baseMaterial) { color = TradeCatalog.ColorOf(item) };
            if (!part && m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", TradeCatalog.ColorOf(item) * 0.4f);
            }
            v.GetComponent<Renderer>().material = m;
            inventoryVisuals.Add(v);
        }
    }

    void UpdateOrbit()
    {
        orbit.position = transform.position + Vector3.up * orbitHeight;
        int n = inventoryVisuals.Count;
        for (int i = 0; i < n; i++)
        {
            float angle = Time.time * orbitSpeed + i * 360f / n;
            Vector3 offset = Quaternion.Euler(0f, angle, 0f) * Vector3.forward * orbitRadius;
            inventoryVisuals[i].transform.localPosition = offset;
            inventoryVisuals[i].transform.localRotation = Quaternion.Euler(0f, angle * 2f, 0f);
        }
    }
}
