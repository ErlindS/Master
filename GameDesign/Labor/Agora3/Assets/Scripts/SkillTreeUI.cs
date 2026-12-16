using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;

// Skilltree-Overlay nach jeder Runde – drei Äste nebeneinander:
//   Rot (Bürger) | Blau (Politiker) | Grün (Unternehmer)
// Punkte verdient man durch bediente Kunden der jeweiligen Gruppe.
// Erst danach öffnet sich der Runden-Shop mit den Aktionskarten.
public class SkillTreeUI : MonoBehaviour
{
    public bool IsOpen { get; private set; }

    private static readonly Color BackdropColor  = new Color(0.05f, 0.06f, 0.08f, 0.94f);
    private static readonly Color DividerColor   = new Color(0.18f, 0.21f, 0.26f, 1f);
    private static readonly Color SurfaceDefault = new Color(0.10f, 0.11f, 0.14f, 1f);
    private static readonly Color SurfaceHover   = new Color(0.14f, 0.16f, 0.20f, 1f);
    private static readonly Color SurfacePressed = new Color(0.08f, 0.09f, 0.12f, 1f);
    private static readonly Color SurfaceDimmed  = new Color(0.08f, 0.09f, 0.11f, 0.88f);
    private static readonly Color SurfaceLearned = new Color(0.09f, 0.15f, 0.11f, 1f);
    private static readonly Color BorderDimmed   = new Color(0.14f, 0.16f, 0.20f, 1f);
    private static readonly Color TextPrimary    = new Color(0.93f, 0.94f, 0.96f, 1f);
    private static readonly Color TextSecondary  = new Color(0.62f, 0.66f, 0.74f, 1f);
    private static readonly Color TextMuted      = new Color(0.42f, 0.46f, 0.54f, 1f);
    private static readonly Color TextDimmed     = new Color(0.34f, 0.37f, 0.44f, 1f);
    private static readonly Color ColorLearned   = new Color(0.25f, 0.66f, 0.40f, 1f);
    private static readonly Color ColorWarning   = new Color(0.85f, 0.34f, 0.34f, 1f);
    private static readonly Color PrimaryBtnNormal  = new Color(0.92f, 0.93f, 0.96f, 1f);
    private static readonly Color PrimaryBtnHover   = new Color(1.00f, 1.00f, 1.00f, 1f);
    private static readonly Color PrimaryBtnPressed = new Color(0.80f, 0.82f, 0.86f, 1f);
    private static readonly Color PrimaryBtnText    = new Color(0.08f, 0.09f, 0.12f, 1f);

    private const string HexMuted   = "#6B7487";
    private const string HexDimmed  = "#545C6B";
    private const string HexWarning = "#D95757";

    private BallGameLogic ball;
    private Action onContinue;

    private GameObject overlay;
    private TextMeshProUGUI titleText;
    private TextMeshProUGUI gainText;
    private TextMeshProUGUI continueButtonText;

    // Feste Kartenplätze (Spalte = Ast, Zeile = Platz), die jede Runde neu belegt werden
    private readonly List<List<NodeSlot>> columnSlots = new List<List<NodeSlot>>();
    private readonly List<TextMeshProUGUI> treeHeaders = new List<TextMeshProUGUI>();
    private readonly List<TextMeshProUGUI> treeFooters = new List<TextMeshProUGUI>();
    private int currentRound = 1;

    private class NodeSlot
    {
        public SkillTree.SkillNode node;   // pro Runde neu belegt (null = Platz bleibt leer)
        public GameObject root;
        public Image borderImage;
        public Button button;
        public TextMeshProUGUI titleLabel;
        public TextMeshProUGUI effectLabel;
        public TextMeshProUGUI costLabel;
    }

    public void Init(BallGameLogic ballLogic)
    {
        ball = ballLogic;
        BuildUi();
        if (overlay != null) overlay.SetActive(false);
    }

    public void Open(int completedRound, Action onDone)
    {
        if (overlay == null) BuildUi();
        if (overlay == null) { onDone?.Invoke(); return; }

        onContinue = onDone;
        IsOpen = true;
        currentRound = completedRound;
        if (ball != null) ball.IsPaused = true;

        FillRoundOffer();

        // Punkte dieser Runde gutschreiben und anzeigen, woher sie kamen
        string gained = BuildGainLine();
        if (ball != null) ball.AwardRoundSkillPoints();

        overlay.SetActive(true);
        overlay.transform.SetAsLastSibling();
        titleText.text = $"SKILLTREE  ·  RUNDE {completedRound}";
        gainText.text = gained;
        continueButtonText.text = "Weiter zu den Karten  →";
        Refresh();
    }

    public void Close()
    {
        IsOpen = false;
        if (overlay != null) overlay.SetActive(false);
        Action cb = onContinue;
        onContinue = null;
        cb?.Invoke();
    }

    string BuildGainLine()
    {
        if (ball == null) return string.Empty;

        List<string> parts = new List<string>();
        foreach (TradeCatalog.CustomerProfile profile in TradeCatalog.CustomerProfiles)
        {
            int served = ball.ServedThisRound(profile.type);
            if (served <= 0) continue;
            int gain = served;
            bool focus = served >= SkillTree.FocusThreshold;
            if (focus) gain += SkillTree.FocusBonusPoints;
            string hex = ColorUtility.ToHtmlStringRGB(profile.color);
            parts.Add($"<color=#{hex}>+{gain} {profile.name}</color>" +
                      (focus ? $" <color={HexMuted}>(Fokus)</color>" : string.Empty));
        }

        if (parts.Count == 0)
            return $"<color={HexWarning}>Keine Kunden bedient – keine neuen Skillpunkte</color>";

        return string.Join($"<color={HexDimmed}>   ·   </color>", parts);
    }

    // Jede Runde zeigt jeder Ast andere Knoten: Angebot würfeln und auf die Plätze legen
    void FillRoundOffer()
    {
        for (int col = 0; col < columnSlots.Count && col < TradeCatalog.CustomerProfiles.Count; col++)
        {
            TradeCatalog.CustomerProfile profile = TradeCatalog.CustomerProfiles[col];
            List<SkillTree.SkillNode> offer = SkillTree.BuildRoundOffer(
                profile.type, currentRound, ball != null ? ball.UnlockedSkills : null);

            List<NodeSlot> slotsOfColumn = columnSlots[col];
            for (int row = 0; row < slotsOfColumn.Count; row++)
                slotsOfColumn[row].node = row < offer.Count ? offer[row] : null;
        }
    }

    void Update()
    {
        if (!IsOpen) return;
        Keyboard kb = Keyboard.current;
        if (kb == null) return;
        if (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame) Close();
    }

    void TryUnlock(NodeSlot slot)
    {
        if (!IsOpen || ball == null || slot == null) return;
        if (!ball.TryUnlockSkill(slot.node)) return;
        Refresh();
    }

    void Refresh()
    {
        if (ball == null) return;

        for (int i = 0; i < treeHeaders.Count && i < TradeCatalog.CustomerProfiles.Count; i++)
        {
            TradeCatalog.CustomerProfile profile = TradeCatalog.CustomerProfiles[i];
            int points = ball.SkillPointsOf(profile.type);
            string hex = ColorUtility.ToHtmlStringRGB(profile.color);
            treeHeaders[i].text =
                $"<color=#{hex}><b>{profile.name.ToUpper()}</b></color>   " +
                $"<color={(points > 0 ? "#" + hex : HexMuted)}><b>{points}</b></color>" +
                $"<color={HexMuted}> SP</color>";
        }

        for (int col = 0; col < columnSlots.Count; col++)
        {
            foreach (NodeSlot slot in columnSlots[col])
            {
                SkillTree.SkillNode node = slot.node;
                if (node == null)
                {
                    slot.root.SetActive(false);
                    continue;
                }
                slot.root.SetActive(true);

                Color treeColor = TradeCatalog.ProfileOf(node.tree).color;
                bool learned = ball.IsSkillUnlocked(node.id);
                bool tierOpen = ball.IsSkillTierOpen(node);
                bool affordable = ball.SkillPointsOf(node.tree) >= node.cost;
                bool canUnlock = !learned && tierOpen && affordable;

                slot.titleLabel.text = node.title;
                slot.effectLabel.text = string.IsNullOrEmpty(node.drawback)
                    ? node.effect
                    : $"{node.effect}  <color={HexWarning}>/ {node.drawback}</color>";
                slot.button.interactable = canUnlock;

                if (learned)
                {
                    slot.borderImage.color = ColorLearned;
                    ApplyButtonColors(slot.button, SurfaceLearned, SurfaceLearned, SurfaceLearned, SurfaceLearned);
                    slot.titleLabel.color = TextPrimary;
                    slot.effectLabel.color = TextSecondary;
                    slot.costLabel.color = ColorLearned;
                    slot.costLabel.text = "Gelernt";
                }
                else if (!tierOpen)
                {
                    slot.borderImage.color = BorderDimmed;
                    ApplyButtonColors(slot.button, SurfaceDimmed, SurfaceDimmed, SurfaceDimmed, SurfaceDimmed);
                    slot.titleLabel.color = TextDimmed;
                    slot.effectLabel.color = TextDimmed;
                    slot.costLabel.color = TextDimmed;
                    slot.costLabel.text = $"ab {SkillTree.RequiredSpent(node.tier)} SP im Ast";
                }
                else if (canUnlock)
                {
                    slot.borderImage.color = treeColor;
                    ApplyButtonColors(slot.button, SurfaceDefault, SurfaceHover, SurfacePressed, SurfaceDimmed);
                    slot.titleLabel.color = TextPrimary;
                    slot.effectLabel.color = TextSecondary;
                    slot.costLabel.color = treeColor;
                    slot.costLabel.text = $"{node.cost} SP";
                }
                else
                {
                    slot.borderImage.color = BorderDimmed;
                    ApplyButtonColors(slot.button, SurfaceDimmed, SurfaceDimmed, SurfaceDimmed, SurfaceDimmed);
                    slot.titleLabel.color = TextSecondary;
                    slot.effectLabel.color = TextMuted;
                    slot.costLabel.color = ColorWarning;
                    slot.costLabel.text = $"{node.cost} SP";
                }
            }
        }

        // Fußzeile je Ast: was in diesem Ast schon dauerhaft gelernt ist
        for (int col = 0; col < treeFooters.Count && col < TradeCatalog.CustomerProfiles.Count; col++)
        {
            TradeCatalog.CustomerProfile profile = TradeCatalog.CustomerProfiles[col];
            List<string> learnedTitles = new List<string>();
            foreach (SkillTree.SkillNode node in SkillTree.NodesOf(profile.type))
                if (ball.IsSkillUnlocked(node.id)) learnedTitles.Add(node.title);

            treeFooters[col].text = learnedTitles.Count == 0
                ? $"<color={HexDimmed}>noch nichts gelernt</color>"
                : $"<color={HexMuted}>Gelernt: {string.Join(", ", learnedTitles)}</color>";
        }
    }

    void BuildUi()
    {
        Canvas canvas = FindAnyObjectByType<Canvas>();
        if (canvas == null) return;

        overlay = new GameObject("SkillTreeOverlay", typeof(RectTransform), typeof(Image));
        overlay.transform.SetParent(canvas.transform, false);
        RectTransform overlayRt = overlay.GetComponent<RectTransform>();
        overlayRt.anchorMin = Vector2.zero;
        overlayRt.anchorMax = Vector2.one;
        overlayRt.offsetMin = Vector2.zero;
        overlayRt.offsetMax = Vector2.zero;
        overlay.GetComponent<Image>().color = BackdropColor;

        const float cardW = 252f;
        const float cardH = 78f;
        const float gapX = 18f;
        const float gapY = 10f;
        const float gridWidth = cardW * 3f + gapX * 2f;

        titleText = CreateText("Title", overlay.transform, new Vector2(0f, 292f), new Vector2(gridWidth, 38f),
            26f, FontStyles.Bold, TextPrimary);
        titleText.characterSpacing = 4f;

        gainText = CreateText("Gain", overlay.transform, new Vector2(0f, 256f), new Vector2(gridWidth, 26f),
            16f, FontStyles.Normal, TextSecondary);

        GameObject divider = new GameObject("Divider", typeof(RectTransform), typeof(Image));
        divider.transform.SetParent(overlay.transform, false);
        RectTransform divRt = divider.GetComponent<RectTransform>();
        divRt.anchorMin = divRt.anchorMax = divRt.pivot = new Vector2(0.5f, 0.5f);
        divRt.anchoredPosition = new Vector2(0f, 234f);
        divRt.sizeDelta = new Vector2(gridWidth, 1f);
        divider.GetComponent<Image>().color = DividerColor;
        divider.GetComponent<Image>().raycastTarget = false;

        // Spaltenköpfe + leere Kartenplätze: je Ast eine Spalte, Stufen von oben nach unten.
        // Belegt werden die Plätze pro Runde neu (FillRoundOffer).
        columnSlots.Clear();
        treeHeaders.Clear();
        treeFooters.Clear();
        const float startY = 170f;
        int rows = SkillTree.OfferRowsPerTree;

        for (int col = 0; col < TradeCatalog.CustomerProfiles.Count; col++)
        {
            TradeCatalog.CustomerProfile profile = TradeCatalog.CustomerProfiles[col];
            float x = (col - 1) * (cardW + gapX);

            TextMeshProUGUI header = CreateText($"Header_{profile.name}", overlay.transform,
                new Vector2(x, 206f), new Vector2(cardW, 26f), 17f, FontStyles.Normal, TextPrimary);
            treeHeaders.Add(header);

            List<NodeSlot> slotsOfColumn = new List<NodeSlot>();
            for (int row = 0; row < rows; row++)
            {
                float y = startY - row * (cardH + gapY);
                slotsOfColumn.Add(BuildNodeSlot(col, row, overlay.transform,
                    new Vector2(x, y), new Vector2(cardW, cardH)));
            }
            columnSlots.Add(slotsOfColumn);

            float footerY = startY - rows * (cardH + gapY) + 8f;
            TextMeshProUGUI footer = CreateText($"Footer_{profile.name}", overlay.transform,
                new Vector2(x, footerY), new Vector2(cardW, 20f), 12f, FontStyles.Normal, TextMuted);
            treeFooters.Add(footer);
        }

        // Fußzeile: Hinweis + Weiter-Button
        CreateText("Hint", overlay.transform, new Vector2(-gridWidth * 0.25f + 10f, -284f),
            new Vector2(gridWidth * 0.5f, 24f), 14f, FontStyles.Normal, TextMuted).text =
            $"1 Punkt je bedientem Kunden  ·  ab {SkillTree.FocusThreshold} gleichen +1 Fokus  ·  Angebot wechselt jede Runde";

        const float btnW = 300f;
        const float btnH = 44f;
        GameObject contGo = new GameObject("ContinueButton", typeof(RectTransform), typeof(Image), typeof(Button));
        contGo.transform.SetParent(overlay.transform, false);
        RectTransform contRt = contGo.GetComponent<RectTransform>();
        contRt.anchorMin = contRt.anchorMax = contRt.pivot = new Vector2(0.5f, 0.5f);
        contRt.anchoredPosition = new Vector2(gridWidth * 0.5f - btnW * 0.5f, -284f);
        contRt.sizeDelta = new Vector2(btnW, btnH);
        Image contImg = contGo.GetComponent<Image>();
        contImg.color = Color.white;
        Button contBtn = contGo.GetComponent<Button>();
        contBtn.targetGraphic = contImg;
        ApplyButtonColors(contBtn, PrimaryBtnNormal, PrimaryBtnHover, PrimaryBtnPressed, SurfaceDimmed);
        contBtn.onClick.AddListener(Close);

        continueButtonText = CreateText("Label", contGo.transform, Vector2.zero, new Vector2(btnW - 24f, 36f),
            17f, FontStyles.Bold, PrimaryBtnText);
    }

    NodeSlot BuildNodeSlot(int column, int row, Transform parent, Vector2 pos, Vector2 size)
    {
        NodeSlot slot = new NodeSlot();

        slot.root = new GameObject($"SkillSlot_{column}_{row}", typeof(RectTransform), typeof(Image));
        slot.root.transform.SetParent(parent, false);
        RectTransform rootRt = slot.root.GetComponent<RectTransform>();
        rootRt.anchorMin = rootRt.anchorMax = rootRt.pivot = new Vector2(0.5f, 0.5f);
        rootRt.anchoredPosition = pos;
        rootRt.sizeDelta = size;
        slot.borderImage = slot.root.GetComponent<Image>();
        slot.borderImage.raycastTarget = false;

        GameObject body = new GameObject("Body", typeof(RectTransform), typeof(Image), typeof(Button));
        body.transform.SetParent(slot.root.transform, false);
        RectTransform bodyRt = body.GetComponent<RectTransform>();
        bodyRt.anchorMin = Vector2.zero;
        bodyRt.anchorMax = Vector2.one;
        bodyRt.offsetMin = new Vector2(1.5f, 1.5f);
        bodyRt.offsetMax = new Vector2(-1.5f, -1.5f);
        Image bodyImg = body.GetComponent<Image>();
        bodyImg.color = Color.white;

        slot.button = body.GetComponent<Button>();
        slot.button.targetGraphic = bodyImg;
        NodeSlot captured = slot;
        slot.button.onClick.AddListener(() => TryUnlock(captured));

        slot.titleLabel = CreateAnchoredText("Title", body.transform,
            new Vector2(0f, 1f), new Vector2(14f, -11f), new Vector2(size.x - 28f, 22f),
            16f, FontStyles.Bold, TextPrimary, TextAlignmentOptions.TopLeft);

        slot.effectLabel = CreateAnchoredText("Effect", body.transform,
            new Vector2(0f, 1f), new Vector2(14f, -34f), new Vector2(size.x - 28f, 22f),
            13f, FontStyles.Normal, TextSecondary, TextAlignmentOptions.TopLeft);

        slot.costLabel = CreateAnchoredText("Cost", body.transform,
            new Vector2(0f, 0f), new Vector2(14f, 9f), new Vector2(size.x - 28f, 20f),
            14f, FontStyles.Bold, TextSecondary, TextAlignmentOptions.BottomLeft);

        return slot;
    }

    static void ApplyButtonColors(Button btn, Color normal, Color highlighted, Color pressed, Color disabled)
    {
        ColorBlock cb = btn.colors;
        cb.normalColor = normal;
        cb.highlightedColor = highlighted;
        cb.selectedColor = normal;
        cb.pressedColor = pressed;
        cb.disabledColor = disabled;
        cb.colorMultiplier = 1f;
        cb.fadeDuration = 0.08f;
        btn.colors = cb;
    }

    static TextMeshProUGUI CreateText(string name, Transform parent, Vector2 anchoredPos, Vector2 size,
        float fontSize, FontStyles style, Color color)
    {
        return CreateAnchoredText(name, parent, new Vector2(0.5f, 0.5f), anchoredPos, size,
            fontSize, style, color, TextAlignmentOptions.Center);
    }

    static TextMeshProUGUI CreateAnchoredText(string name, Transform parent, Vector2 anchorPivot,
        Vector2 anchoredPos, Vector2 size, float fontSize, FontStyles style, Color color,
        TextAlignmentOptions alignment)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = rt.pivot = anchorPivot;
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;
        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.alignment = alignment;
        tmp.fontSize = fontSize;
        tmp.fontStyle = style;
        tmp.color = color;
        tmp.richText = true;
        tmp.raycastTarget = false;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        return tmp;
    }
}
