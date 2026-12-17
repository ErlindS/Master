using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// Minimalistisches HUD-Badge (oben Mitte), kurzer Ausbruchs-Banner
// sowie das "AGORA TAGESBLATT"-Nachrichtenfenster rechts am Bildschirmrand,
// damit man laufend sieht, welche Auswirkungen das eigene Handeln auf die Welt hat.
public class ScenarioUI : MonoBehaviour
{
    private const int MaxHeadlines = 6;

    private ScenarioManager manager;
    private BallGameLogic ball;

    // Oben Mitte: Szenario-Status & Ausbruchs-Banner
    private GameObject hudRoot;
    private Image hudBorder;
    private TextMeshProUGUI hudLabel;

    private GameObject bannerRoot;
    private Image bannerBorder;
    private TextMeshProUGUI bannerTitle;
    private TextMeshProUGUI bannerBody;
    private float bannerTimer;

    // Rechts: Zeitungsfenster ("AGORA TAGESBLATT")
    private GameObject paperRoot;
    private TextMeshProUGUI paperEdition;
    private TextMeshProUGUI paperStatus;
    private readonly List<NewsRow> newsRows = new List<NewsRow>();
    private readonly List<NewsEntry> entries = new List<NewsEntry>();

    private class NewsRow
    {
        public GameObject root;
        public Image accentBar;
        public TextMeshProUGUI text;
    }

    private struct NewsEntry
    {
        public string text;
        public Color accent;
    }

    private static readonly Color BgDark      = new Color(0.06f, 0.07f, 0.10f, 0.88f);
    private static readonly Color PaperBg     = new Color(0.95f, 0.93f, 0.88f, 0.94f);
    private static readonly Color PaperBorder = new Color(0.20f, 0.18f, 0.16f, 1f);
    private static readonly Color PaperRule   = new Color(0.28f, 0.25f, 0.22f, 0.75f);
    private static readonly Color InkDark     = new Color(0.11f, 0.10f, 0.09f, 1f);
    private static readonly Color InkMuted    = new Color(0.36f, 0.34f, 0.30f, 1f);
    private static readonly Color TextLight   = new Color(0.94f, 0.95f, 0.97f, 1f);
    private static readonly Color TextMuted   = new Color(0.68f, 0.72f, 0.80f, 1f);

    public void Init(ScenarioManager scenarioManager, BallGameLogic ballLogic)
    {
        manager = scenarioManager;
        ball = ballLogic;
        BuildUi();
        if (manager != null)
            manager.ScenarioChanged += OnScenarioChanged;

        AddNewsHeadline("<b>Handel eröffnet:</b> Bediene Bürger, Politiker oder Unternehmer – deine Wahl formt die Welt.", new Color(0.42f, 0.40f, 0.36f));
        RefreshHud();
    }

    void OnDestroy()
    {
        if (manager != null)
            manager.ScenarioChanged -= OnScenarioChanged;
    }

    void OnScenarioChanged(ScenarioId id, ScenarioStage stage)
    {
        RefreshHud();
    }

    public void ReportCustomerServed(TradeCatalog.CustomerType type, string productName)
    {
        TradeCatalog.CustomerProfile p = TradeCatalog.ProfileOf(type);
        string msg = type switch
        {
            TradeCatalog.CustomerType.Citizen =>
                $"<b>Bürger bedient ({productName}):</b> Konsum & Stimmung im Volk steigen.",
            TradeCatalog.CustomerType.Politician =>
                $"<b>Politiker bedient ({productName}):</b> Einfluss & Regulierung wachsen.",
            _ =>
                $"<b>Unternehmer bedient ({productName}):</b> Kapital & Automation legen zu."
        };
        AddNewsHeadline(msg, p.color);
    }

    public void ReportForeshadow(ScenarioId id)
    {
        ScenarioMeta meta = ScenarioCatalog.Get(id);
        if (meta == null) return;
        string teaser = id switch
        {
            ScenarioId.Overconsumption     => "Erste Pakete & Müll häufen sich auf dem Platz!",
            ScenarioId.Strike              => "Erste Demonstranten mit Schildern sammeln sich am Rand!",
            ScenarioId.Infection           => "Erste Kunden husten – Abstandskreise tauchen auf!",
            ScenarioId.War                 => "Ferne Blitze am Horizont – Spannungen eskalieren!",
            ScenarioId.Robbery             => "Vermummte Gestalten spähen an den Eingängen!",
            ScenarioId.Gentrification      => "Erste Marmor-Fliesen verdrängen den alten Platz!",
            ScenarioId.Overregulation      => "Erste §-Schilder & Prüfvorschriften tauchen auf!",
            ScenarioId.ClimateChange       => "Fabriken rauchen stark – erste Pfützen bilden sich!",
            ScenarioId.DemographicCollapse => "Erste Thekenplätze schließen – der Platz wird leerer.",
            ScenarioId.NeoFeudalism        => "Schwarz-goldene Obelisken wachsen an den Ecken empor!",
            ScenarioId.AiAutomation        => "Cyan-Datenleitungen vernetzen die Fabriken!",
            _                              => meta.subtitle
        };
        AddNewsHeadline($"<b>VORBOTE · {meta.title}:</b> {teaser}", meta.accentColor);
    }

    public void ShowAnnouncement(ScenarioId id)
    {
        ScenarioMeta meta = ScenarioCatalog.Get(id);
        if (meta == null) return;

        AddNewsHeadline($"<b>EILMELDUNG · {meta.title}:</b> {meta.effectSummary}", meta.accentColor);

        if (bannerRoot == null) return;
        string hex = ColorUtility.ToHtmlStringRGB(meta.accentColor);
        bannerBorder.color = meta.accentColor;
        bannerTitle.text = $"<color=#{hex}><b>EILMELDUNG: {meta.title}</b></color>  <size=72%><color=#AEB6C6>— {meta.subtitle}</color></size>";
        bannerBody.text = $"{meta.causeSummary}\n<color=#E6EAF2>{meta.effectSummary}</color>";
        bannerRoot.SetActive(true);
        bannerRoot.transform.SetAsLastSibling();
        bannerTimer = 5.5f;
    }

    public void AddNewsHeadline(string headline, Color accent)
    {
        entries.Insert(0, new NewsEntry { text = headline, accent = accent });
        if (entries.Count > MaxHeadlines)
            entries.RemoveRange(MaxHeadlines, entries.Count - MaxHeadlines);
        RefreshNewspaper();
    }

    void Update()
    {
        if (manager != null && manager.ActiveStage == ScenarioStage.Foreshadow)
            RefreshHud();

        if (bannerRoot != null && bannerRoot.activeSelf)
        {
            bannerTimer -= Time.unscaledDeltaTime;
            if (bannerTimer <= 0f) bannerRoot.SetActive(false);
        }
    }

    void RefreshHud()
    {
        if (paperEdition != null && ball != null)
            paperEdition.text = $"Bürger {ball.HappyCitizens}  ·  Politik {ball.HappyPoliticians}  ·  Wirtschaft {ball.HappyEntrepreneurs}";

        if (hudRoot == null || manager == null) return;

        if (manager.ActiveScenario == ScenarioId.None || manager.ActiveStage == ScenarioStage.Inactive)
        {
            hudRoot.SetActive(false);
            if (paperStatus != null)
                paperStatus.text = "<b>LAGE:</b> Ruhiger Marktbetrieb";
            return;
        }

        ScenarioMeta meta = ScenarioCatalog.Get(manager.ActiveScenario);
        if (meta == null) { hudRoot.SetActive(false); return; }

        hudRoot.SetActive(true);
        string hex = ColorUtility.ToHtmlStringRGB(meta.accentColor);

        if (manager.ActiveStage == ScenarioStage.Foreshadow)
        {
            int pct = Mathf.RoundToInt(manager.ActivePressure * 100f);
            hudBorder.color = Color.Lerp(new Color(0.35f, 0.38f, 0.45f), meta.accentColor, 0.65f);
            hudLabel.text = $"<color=#A4AEBE>ANBAHNEND:</color> <color=#{hex}><b>{meta.title}</b></color>  <color=#D6DCE6>{pct}%</color>";
            if (paperStatus != null)
                paperStatus.text = $"<b>TREND:</b> {meta.title} ({pct}%)";
        }
        else
        {
            hudBorder.color = meta.accentColor;
            hudLabel.text = $"<color=#{hex}><b>{meta.title}</b></color>  <color=#B4BCCB>·  {meta.subtitle}</color>";
            if (paperStatus != null)
                paperStatus.text = $"<b>AKTIV:</b> {meta.title} — {meta.subtitle}";
        }
    }

    void RefreshNewspaper()
    {
        for (int i = 0; i < newsRows.Count; i++)
        {
            NewsRow row = newsRows[i];
            if (i < entries.Count)
            {
                row.root.SetActive(true);
                row.accentBar.color = entries[i].accent;
                row.text.text = entries[i].text;
                row.text.color = i == 0 ? InkDark : InkMuted;
            }
            else
            {
                row.root.SetActive(false);
            }
        }
    }

    void BuildUi()
    {
        Canvas canvas = FindAnyObjectByType<Canvas>();
        if (canvas == null) return;

        // ---- 1. Kompaktes HUD-Badge oben Mitte ----
        hudRoot = new GameObject("ScenarioHudBadge", typeof(RectTransform), typeof(Image));
        hudRoot.transform.SetParent(canvas.transform, false);
        RectTransform hudRt = hudRoot.GetComponent<RectTransform>();
        hudRt.anchorMin = hudRt.anchorMax = hudRt.pivot = new Vector2(0.5f, 1f);
        hudRt.anchoredPosition = new Vector2(0f, -14f);
        hudRt.sizeDelta = new Vector2(410f, 34f);
        hudBorder = hudRoot.GetComponent<Image>();
        hudBorder.raycastTarget = false;

        GameObject hudBody = new GameObject("Body", typeof(RectTransform), typeof(Image));
        hudBody.transform.SetParent(hudRoot.transform, false);
        RectTransform hbRt = hudBody.GetComponent<RectTransform>();
        hbRt.anchorMin = Vector2.zero;
        hbRt.anchorMax = Vector2.one;
        hbRt.offsetMin = new Vector2(1.5f, 1.5f);
        hbRt.offsetMax = new Vector2(-1.5f, -1.5f);
        Image hbImg = hudBody.GetComponent<Image>();
        hbImg.color = BgDark;
        hbImg.raycastTarget = false;

        hudLabel = CreateText("Label", hudBody.transform, Vector2.zero, new Vector2(390f, 28f), 15f, TextLight, TextAlignmentOptions.Center);
        hudRoot.SetActive(false);

        // ---- 2. Kurzer Ausbruchs-Banner unter dem Badge ----
        bannerRoot = new GameObject("ScenarioBanner", typeof(RectTransform), typeof(Image));
        bannerRoot.transform.SetParent(canvas.transform, false);
        RectTransform bRt = bannerRoot.GetComponent<RectTransform>();
        bRt.anchorMin = bRt.anchorMax = bRt.pivot = new Vector2(0.5f, 1f);
        bRt.anchoredPosition = new Vector2(0f, -58f);
        bRt.sizeDelta = new Vector2(540f, 84f);
        bannerBorder = bannerRoot.GetComponent<Image>();
        bannerBorder.raycastTarget = false;

        GameObject bBody = new GameObject("Body", typeof(RectTransform), typeof(Image));
        bBody.transform.SetParent(bannerRoot.transform, false);
        RectTransform bbRt = bBody.GetComponent<RectTransform>();
        bbRt.anchorMin = Vector2.zero;
        bbRt.anchorMax = Vector2.one;
        bbRt.offsetMin = new Vector2(2f, 2f);
        bbRt.offsetMax = new Vector2(-2f, -2f);
        Image bbImg = bBody.GetComponent<Image>();
        bbImg.color = new Color(0.05f, 0.06f, 0.09f, 0.94f);
        bbImg.raycastTarget = false;

        bannerTitle = CreateText("Title", bBody.transform, new Vector2(0f, 19f), new Vector2(516f, 26f), 17f, TextLight, TextAlignmentOptions.Center);
        bannerBody = CreateText("Body", bBody.transform, new Vector2(0f, -14f), new Vector2(516f, 40f), 13.5f, TextMuted, TextAlignmentOptions.Center);
        bannerRoot.SetActive(false);

        // ---- 3. Zeitungsfenster rechts ("AGORA TAGESBLATT") ----
        BuildNewspaperPanel(canvas.transform);
    }

    void BuildNewspaperPanel(Transform canvasTransform)
    {
        const float w = 300f;
        const float h = 408f;

        paperRoot = new GameObject("AgoraNewspaper", typeof(RectTransform), typeof(Image));
        paperRoot.transform.SetParent(canvasTransform, false);
        RectTransform pRt = paperRoot.GetComponent<RectTransform>();
        pRt.anchorMin = pRt.anchorMax = pRt.pivot = new Vector2(1f, 1f);
        pRt.anchoredPosition = new Vector2(-14f, -14f);
        pRt.sizeDelta = new Vector2(w, h);
        Image borderImg = paperRoot.GetComponent<Image>();
        borderImg.color = PaperBorder;
        borderImg.raycastTarget = false;

        GameObject sheet = new GameObject("Sheet", typeof(RectTransform), typeof(Image));
        sheet.transform.SetParent(paperRoot.transform, false);
        RectTransform sRt = sheet.GetComponent<RectTransform>();
        sRt.anchorMin = Vector2.zero;
        sRt.anchorMax = Vector2.one;
        sRt.offsetMin = new Vector2(2f, 2f);
        sRt.offsetMax = new Vector2(-2f, -2f);
        Image sImg = sheet.GetComponent<Image>();
        sImg.color = PaperBg;
        sImg.raycastTarget = false;

        // Zeitungskopf
        TextMeshProUGUI masthead = CreateTopText("Masthead", sheet.transform, new Vector2(0f, -10f), new Vector2(w - 20f, 26f),
            17f, InkDark, TextAlignmentOptions.Center);
        masthead.fontStyle = FontStyles.Bold;
        masthead.characterSpacing = 3f;
        masthead.text = "AGORA TAGESBLATT";

        paperEdition = CreateTopText("Edition", sheet.transform, new Vector2(0f, -34f), new Vector2(w - 20f, 16f),
            11f, InkMuted, TextAlignmentOptions.Center);
        paperEdition.text = "Bürger 0  ·  Politik 0  ·  Wirtschaft 0";

        // Doppel-Trennlinie im Zeitungsstil
        CreateRule(sheet.transform, -54f, w - 24f, 2f);
        CreateRule(sheet.transform, -58f, w - 24f, 1f);

        // Aktuelle Lagezeile
        paperStatus = CreateTopText("Status", sheet.transform, new Vector2(0f, -64f), new Vector2(w - 24f, 20f),
            12f, InkDark, TextAlignmentOptions.Left);
        paperStatus.text = "<b>LAGE:</b> Ruhiger Marktbetrieb";

        CreateRule(sheet.transform, -86f, w - 24f, 1f);

        // 6 Schlagzeilen-Zeilen untereinander
        newsRows.Clear();
        const float startY = -94f;
        const float rowH = 49f;
        for (int i = 0; i < MaxHeadlines; i++)
        {
            GameObject rowGo = new GameObject($"NewsRow_{i}", typeof(RectTransform));
            rowGo.transform.SetParent(sheet.transform, false);
            RectTransform rRt = rowGo.GetComponent<RectTransform>();
            rRt.anchorMin = rRt.anchorMax = rRt.pivot = new Vector2(0.5f, 1f);
            rRt.anchoredPosition = new Vector2(0f, startY - i * rowH);
            rRt.sizeDelta = new Vector2(w - 24f, rowH - 4f);

            GameObject barGo = new GameObject("Accent", typeof(RectTransform), typeof(Image));
            barGo.transform.SetParent(rowGo.transform, false);
            RectTransform barRt = barGo.GetComponent<RectTransform>();
            barRt.anchorMin = new Vector2(0f, 0.1f);
            barRt.anchorMax = new Vector2(0f, 0.9f);
            barRt.pivot = new Vector2(0f, 0.5f);
            barRt.anchoredPosition = Vector2.zero;
            barRt.sizeDelta = new Vector2(4f, 0f);
            Image barImg = barGo.GetComponent<Image>();
            barImg.raycastTarget = false;

            GameObject txtGo = new GameObject("Headline", typeof(RectTransform));
            txtGo.transform.SetParent(rowGo.transform, false);
            RectTransform tRt = txtGo.GetComponent<RectTransform>();
            tRt.anchorMin = Vector2.zero;
            tRt.anchorMax = Vector2.one;
            tRt.offsetMin = new Vector2(10f, 0f);
            tRt.offsetMax = new Vector2(0f, 0f);
            TextMeshProUGUI tmp = txtGo.AddComponent<TextMeshProUGUI>();
            tmp.alignment = TextAlignmentOptions.TopLeft;
            tmp.fontSize = 11.8f;
            tmp.color = InkDark;
            tmp.richText = true;
            tmp.raycastTarget = false;
            tmp.textWrappingMode = TextWrappingModes.Normal;

            rowGo.SetActive(false);
            newsRows.Add(new NewsRow { root = rowGo, accentBar = barImg, text = tmp });
        }
    }

    static void CreateRule(Transform parent, float y, float width, float height)
    {
        GameObject rule = new GameObject("Rule", typeof(RectTransform), typeof(Image));
        rule.transform.SetParent(parent, false);
        RectTransform rt = rule.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, y);
        rt.sizeDelta = new Vector2(width, height);
        Image img = rule.GetComponent<Image>();
        img.color = PaperRule;
        img.raycastTarget = false;
    }

    static TextMeshProUGUI CreateTopText(string name, Transform parent, Vector2 pos, Vector2 size, float fontSize, Color color, TextAlignmentOptions align)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.alignment = align;
        tmp.fontSize = fontSize;
        tmp.color = color;
        tmp.richText = true;
        tmp.raycastTarget = false;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        return tmp;
    }

    static TextMeshProUGUI CreateText(string name, Transform parent, Vector2 pos, Vector2 size, float fontSize, Color color, TextAlignmentOptions align)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.alignment = align;
        tmp.fontSize = fontSize;
        tmp.color = color;
        tmp.richText = true;
        tmp.raycastTarget = false;
        tmp.textWrappingMode = TextWrappingModes.Normal;
        return tmp;
    }
}
