using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;

// Minimalistischer Runden-Shop nach jeder Runde (3x3 Boost-Karten + Kasten entfernen).
// Farbsystem mit fester Bedeutung:
//   Neutral (Graustufen) – Struktur, Texte, inaktive Elemente, Weiter-Button
//   Gold                 – Geld & Preise (Guthaben, Kartenkosten, Kasten-Kosten)
//   Grün                 – Gekauft / aktiv
//   Rot                  – Warnung / Mangel (nicht bezahlbar oder kritischer Ruf <= 1)
public class RoundBoostShopUI : MonoBehaviour
{
    public bool IsOpen { get; private set; }

    [Header("Runden-Shop")]
    [Tooltip("Kosten in Geld, um einen Kasten (Mauer) vom Spielfeld zu entfernen")]
    public int wallRemoveCost = 4;
    [Tooltip("Wahrscheinlichkeit (0..1), dass eine noch gesperrte Maschine als Karte erscheint")]
    [Range(0f, 1f)] public float machineCardChance = 0.5f;
    [Tooltip("Maximal so viele Karten dürfen pro Runde gekauft werden")]
    public int maxPicksPerRound = 3;

    private const int CardCount = 9;

    // Neutrale Flächen & Texte
    private static readonly Color BackdropColor      = new Color(0.05f, 0.06f, 0.08f, 0.92f);
    private static readonly Color DividerColor       = new Color(0.18f, 0.21f, 0.26f, 1f);
    private static readonly Color SurfaceDefault     = new Color(0.10f, 0.11f, 0.14f, 1f);
    private static readonly Color SurfaceHover       = new Color(0.14f, 0.16f, 0.20f, 1f);
    private static readonly Color SurfacePressed     = new Color(0.08f, 0.09f, 0.12f, 1f);
    private static readonly Color SurfaceDimmed      = new Color(0.08f, 0.09f, 0.11f, 0.88f);
    private static readonly Color BorderDefault      = new Color(0.21f, 0.24f, 0.30f, 1f);
    private static readonly Color BorderDimmed       = new Color(0.14f, 0.16f, 0.20f, 1f);
    private static readonly Color TextPrimary        = new Color(0.93f, 0.94f, 0.96f, 1f);
    private static readonly Color TextSecondary      = new Color(0.62f, 0.66f, 0.74f, 1f);
    private static readonly Color TextMuted          = new Color(0.42f, 0.46f, 0.54f, 1f);
    private static readonly Color TextDimmed         = new Color(0.34f, 0.37f, 0.44f, 1f);
    private static readonly Color PrimaryBtnNormal   = new Color(0.92f, 0.93f, 0.96f, 1f);
    private static readonly Color PrimaryBtnHover    = new Color(1.00f, 1.00f, 1.00f, 1f);
    private static readonly Color PrimaryBtnPressed  = new Color(0.80f, 0.82f, 0.86f, 1f);
    private static readonly Color PrimaryBtnText     = new Color(0.08f, 0.09f, 0.12f, 1f);

    // Semantische Akzentfarben (genau eine Bedeutung je Farbe)
    private static readonly Color ColorMoney         = new Color(0.91f, 0.76f, 0.35f, 1f); // Gold: Geld & Preise
    private static readonly Color ColorBought        = new Color(0.25f, 0.66f, 0.40f, 1f); // Grün: Gekauft
    private static readonly Color SurfaceBought      = new Color(0.09f, 0.15f, 0.11f, 1f);
    private static readonly Color ColorWarning       = new Color(0.85f, 0.34f, 0.34f, 1f); // Rot: Warnung / zu teuer

    private const string HexMoney     = "#E8C15A";
    private const string HexWarning   = "#D95757";
    private const string HexPrimary   = "#EDF0F5";
    private const string HexMuted     = "#6B7487";
    private const string HexDimmed    = "#545C6B";

    private BallGameLogic ball;
    private LevelManager level;
    private Action onContinue;

    private GameObject overlay;
    private TextMeshProUGUI titleText;
    private TextMeshProUGUI statsText;
    private TextMeshProUGUI continueButtonText;
    private Button removeWallButton;
    private Image removeWallBorderImage;
    private TextMeshProUGUI removeWallButtonText;

    private readonly CardSlot[] slots = new CardSlot[CardCount];
    private readonly List<TradeCatalog.BoostCard> currentOffers = new List<TradeCatalog.BoostCard>();
    private readonly bool[] bought = new bool[CardCount];
    private int boughtThisRound;

    private class CardSlot
    {
        public GameObject root;
        public Image borderImage;
        public Button button;
        public TextMeshProUGUI titleLabel;
        public TextMeshProUGUI keyLabel;
        public TextMeshProUGUI descLabel;
        public TextMeshProUGUI priceLabel;
    }

    public void Init(BallGameLogic ballLogic, LevelManager levelManager)
    {
        ball = ballLogic;
        level = levelManager;
        BuildUi();
        if (overlay != null) overlay.SetActive(false);
    }

    public void Open(int completedRound, Action onNextRound)
    {
        if (overlay == null) BuildUi();
        if (overlay == null) { onNextRound?.Invoke(); return; }

        onContinue = onNextRound;
        IsOpen = true;
        boughtThisRound = 0;
        if (ball != null) ball.IsPaused = true;

        PickOffers();
        overlay.SetActive(true);
        overlay.transform.SetAsLastSibling();

        titleText.text = $"RUNDE {completedRound}";
        continueButtonText.text = $"Runde {completedRound + 1}  →";
        RefreshCards();
    }

    public void Close()
    {
        IsOpen = false;
        if (overlay != null) overlay.SetActive(false);
        if (ball != null) ball.IsPaused = false;
        Action cb = onContinue;
        onContinue = null;
        cb?.Invoke();
    }

    void Update()
    {
        if (!IsOpen) return;
        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        if (kb.digit1Key.wasPressedThisFrame) TryBuySlot(0);
        else if (kb.digit2Key.wasPressedThisFrame) TryBuySlot(1);
        else if (kb.digit3Key.wasPressedThisFrame) TryBuySlot(2);
        else if (kb.digit4Key.wasPressedThisFrame) TryBuySlot(3);
        else if (kb.digit5Key.wasPressedThisFrame) TryBuySlot(4);
        else if (kb.digit6Key.wasPressedThisFrame) TryBuySlot(5);
        else if (kb.digit7Key.wasPressedThisFrame) TryBuySlot(6);
        else if (kb.digit8Key.wasPressedThisFrame) TryBuySlot(7);
        else if (kb.digit9Key.wasPressedThisFrame) TryBuySlot(8);
        else if (kb.xKey.wasPressedThisFrame) TryRemoveWall();
        else if (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame) Close();
    }

    void PickOffers()
    {
        currentOffers.Clear();

        // Manchmal erscheint eine noch gesperrte Produktionsmaschine als kaufbare Karte
        TradeCatalog.BoostCard machineCard = null;
        if (level != null)
        {
            List<int> locked = level.GetLockedProducerPartIndices();
            if (locked.Count > 0 && UnityEngine.Random.value < machineCardChance)
            {
                int partIdx = locked[UnityEngine.Random.Range(0, locked.Count)];
                TradeCatalog.Part part = TradeCatalog.Parts[partIdx];
                int cost = ball != null ? ball.GetBuyPrice(part.machineCost) : part.machineCost;
                machineCard = TradeCatalog.CreateMachineCard(partIdx, cost);
            }
        }

        int normalCount = machineCard != null ? CardCount - 1 : CardCount;
        List<TradeCatalog.BoostCard> pool = new List<TradeCatalog.BoostCard>(TradeCatalog.BoostCards);
        for (int i = 0; i < normalCount && pool.Count > 0; i++)
        {
            int idx = UnityEngine.Random.Range(0, pool.Count);
            currentOffers.Add(pool[idx]);
            pool.RemoveAt(idx);
        }

        if (machineCard != null)
        {
            int insertAt = UnityEngine.Random.Range(0, currentOffers.Count + 1);
            currentOffers.Insert(insertAt, machineCard);
        }

        for (int i = 0; i < CardCount; i++) bought[i] = false;
    }

    void TryBuySlot(int index)
    {
        if (!IsOpen || index < 0 || index >= currentOffers.Count || bought[index]) return;
        if (boughtThisRound >= maxPicksPerRound || ball == null) return;

        TradeCatalog.BoostCard card = currentOffers[index];
        bool success;
        if (card.kind == TradeCatalog.BoostKind.UnlockMachine)
        {
            if (level == null || !ball.TryPay(card.cost)) return;
            success = level.UnlockProducerByPartIndex(card.machinePartIndex);
        }
        else
        {
            success = ball.TryBuyBoost(card);
        }

        if (!success) return;

        bought[index] = true;
        boughtThisRound++;
        RefreshCards();
    }

    void TryRemoveWall()
    {
        if (!IsOpen || ball == null || level == null) return;
        if (level.RandomWallCount <= 0) return;
        if (!ball.TryPay(wallRemoveCost)) return;

        level.RemoveOneRandomWall();
        RefreshCards();
    }

    void RefreshCards()
    {
        if (ball != null && statsText != null)
        {
            string rufColor = ball.lives <= 1 ? HexWarning : HexPrimary;
            string sep = $"<color={HexDimmed}>  ·  </color>";
            statsText.text =
                $"<color={HexMoney}><b>{ball.Coins} G</b></color>" +
                $"{sep}Ruf <color={rufColor}><b>{ball.lives}</b></color>" +
                $"{sep}Score <color={HexPrimary}><b>{ball.Served}</b></color> <color={HexMuted}>({ball.Highscore})</color>" +
                $"{sep}<color={HexPrimary}><b>{boughtThisRound}/{maxPicksPerRound}</b></color> Karten";
        }

        bool limitReached = boughtThisRound >= maxPicksPerRound;

        for (int i = 0; i < CardCount; i++)
        {
            CardSlot slot = slots[i];
            if (slot == null) continue;
            if (i >= currentOffers.Count)
            {
                slot.root.SetActive(false);
                continue;
            }

            slot.root.SetActive(true);
            TradeCatalog.BoostCard card = currentOffers[i];
            bool isBought = bought[i];
            bool hasCoins = ball != null && ball.Coins >= card.cost;
            bool canBuy = !isBought && !limitReached && hasCoins;

            slot.titleLabel.text = card.title;
            slot.descLabel.text = card.description.Replace("\n", " ");
            slot.button.interactable = canBuy;

            if (isBought)
            {
                slot.borderImage.color = ColorBought;
                ApplyButtonColors(slot.button, SurfaceBought, SurfaceBought, SurfaceBought, SurfaceBought);
                slot.titleLabel.color = TextPrimary;
                slot.descLabel.color = TextSecondary;
                slot.keyLabel.color = ColorBought;
                slot.priceLabel.color = ColorBought;
                slot.priceLabel.text = "Gekauft";
            }
            else if (limitReached)
            {
                slot.borderImage.color = BorderDimmed;
                ApplyButtonColors(slot.button, SurfaceDimmed, SurfaceDimmed, SurfaceDimmed, SurfaceDimmed);
                slot.titleLabel.color = TextDimmed;
                slot.descLabel.color = TextDimmed;
                slot.keyLabel.color = TextDimmed;
                slot.priceLabel.color = TextDimmed;
                slot.priceLabel.text = $"{card.cost} G";
            }
            else if (canBuy)
            {
                slot.borderImage.color = BorderDefault;
                ApplyButtonColors(slot.button, SurfaceDefault, SurfaceHover, SurfacePressed, SurfaceDimmed);
                slot.titleLabel.color = TextPrimary;
                slot.descLabel.color = TextSecondary;
                slot.keyLabel.color = TextMuted;
                slot.priceLabel.color = ColorMoney;
                slot.priceLabel.text = $"{card.cost} G";
            }
            else
            {
                slot.borderImage.color = BorderDimmed;
                ApplyButtonColors(slot.button, SurfaceDimmed, SurfaceDimmed, SurfaceDimmed, SurfaceDimmed);
                slot.titleLabel.color = TextSecondary;
                slot.descLabel.color = TextMuted;
                slot.keyLabel.color = TextDimmed;
                slot.priceLabel.color = ColorWarning;
                slot.priceLabel.text = $"{card.cost} G";
            }
        }

        // Kasten-Entfernen-Button aktualisieren
        if (removeWallButton != null)
        {
            int walls = level != null ? level.RandomWallCount : 0;
            bool canRemove = walls > 0 && ball != null && ball.Coins >= wallRemoveCost;
            removeWallButton.interactable = canRemove;

            if (walls <= 0)
            {
                removeWallBorderImage.color = BorderDimmed;
                ApplyButtonColors(removeWallButton, SurfaceDimmed, SurfaceDimmed, SurfaceDimmed, SurfaceDimmed);
                removeWallButtonText.color = TextDimmed;
                removeWallButtonText.text = "Keine Kästen";
            }
            else if (canRemove)
            {
                removeWallBorderImage.color = BorderDefault;
                ApplyButtonColors(removeWallButton, SurfaceDefault, SurfaceHover, SurfacePressed, SurfaceDimmed);
                removeWallButtonText.color = TextPrimary;
                removeWallButtonText.text =
                    $"Kasten entfernen   <color={HexMoney}>{wallRemoveCost} G</color>   <color={HexMuted}>({walls})  X</color>";
            }
            else
            {
                removeWallBorderImage.color = BorderDimmed;
                ApplyButtonColors(removeWallButton, SurfaceDimmed, SurfaceDimmed, SurfaceDimmed, SurfaceDimmed);
                removeWallButtonText.color = TextMuted;
                removeWallButtonText.text =
                    $"Kasten entfernen   <color={HexWarning}>{wallRemoveCost} G</color>   <color={HexDimmed}>({walls})</color>";
            }
        }
    }

    void BuildUi()
    {
        Canvas canvas = FindAnyObjectByType<Canvas>();
        if (canvas == null) return;

        overlay = new GameObject("RoundBoostShopOverlay", typeof(RectTransform), typeof(Image));
        overlay.transform.SetParent(canvas.transform, false);
        RectTransform overlayRt = overlay.GetComponent<RectTransform>();
        overlayRt.anchorMin = Vector2.zero;
        overlayRt.anchorMax = Vector2.one;
        overlayRt.offsetMin = Vector2.zero;
        overlayRt.offsetMax = Vector2.zero;
        overlay.GetComponent<Image>().color = BackdropColor;

        const float cardW = 248f;
        const float cardH = 104f;
        const float gapX = 16f;
        const float gapY = 14f;
        const float gridWidth = cardW * 3f + gapX * 2f; // 776f

        // Titel
        titleText = CreateText("Title", overlay.transform, new Vector2(0f, 232f), new Vector2(gridWidth, 38f),
            26f, FontStyles.Bold, TextPrimary);
        titleText.characterSpacing = 4f;

        // Kompakte Statuszeile
        statsText = CreateText("Stats", overlay.transform, new Vector2(0f, 194f), new Vector2(gridWidth, 26f),
            16f, FontStyles.Normal, TextSecondary);

        // Dezente Trennlinie über dem Raster
        GameObject divider = new GameObject("Divider", typeof(RectTransform), typeof(Image));
        divider.transform.SetParent(overlay.transform, false);
        RectTransform divRt = divider.GetComponent<RectTransform>();
        divRt.anchorMin = divRt.anchorMax = divRt.pivot = new Vector2(0.5f, 0.5f);
        divRt.anchoredPosition = new Vector2(0f, 172f);
        divRt.sizeDelta = new Vector2(gridWidth, 1f);
        divider.GetComponent<Image>().color = DividerColor;
        divider.GetComponent<Image>().raycastTarget = false;

        // 9 Karten im 3x3-Raster
        const float startY = 100f;
        for (int i = 0; i < CardCount; i++)
        {
            int row = i / 3;
            int col = i % 3;
            float x = (col - 1) * (cardW + gapX);
            float y = startY - row * (cardH + gapY);
            slots[i] = BuildCardSlot(i, overlay.transform, new Vector2(x, y), new Vector2(cardW, cardH));
        }

        // Untere Aktionsleiste, bündig mit dem 3x3-Raster
        const float actionW = (gridWidth - gapX) * 0.5f; // 380f
        const float actionH = 44f;
        const float actionY = -232f;
        const float actionOffsetX = (actionW + gapX) * 0.5f; // 198f

        // Links: Sekundäraktion (Kasten entfernen)
        GameObject rmBorder = new GameObject("RemoveWallButton", typeof(RectTransform), typeof(Image));
        rmBorder.transform.SetParent(overlay.transform, false);
        RectTransform rmBorderRt = rmBorder.GetComponent<RectTransform>();
        rmBorderRt.anchorMin = rmBorderRt.anchorMax = rmBorderRt.pivot = new Vector2(0.5f, 0.5f);
        rmBorderRt.anchoredPosition = new Vector2(-actionOffsetX, actionY);
        rmBorderRt.sizeDelta = new Vector2(actionW, actionH);
        removeWallBorderImage = rmBorder.GetComponent<Image>();
        removeWallBorderImage.raycastTarget = false;

        GameObject rmBody = new GameObject("Body", typeof(RectTransform), typeof(Image), typeof(Button));
        rmBody.transform.SetParent(rmBorder.transform, false);
        RectTransform rmBodyRt = rmBody.GetComponent<RectTransform>();
        rmBodyRt.anchorMin = Vector2.zero;
        rmBodyRt.anchorMax = Vector2.one;
        rmBodyRt.offsetMin = new Vector2(1.5f, 1.5f);
        rmBodyRt.offsetMax = new Vector2(-1.5f, -1.5f);
        Image rmBodyImg = rmBody.GetComponent<Image>();
        rmBodyImg.color = Color.white;
        removeWallButton = rmBody.GetComponent<Button>();
        removeWallButton.targetGraphic = rmBodyImg;
        removeWallButton.onClick.AddListener(TryRemoveWall);

        removeWallButtonText = CreateText("Label", rmBody.transform, Vector2.zero, new Vector2(actionW - 24f, 36f),
            15f, FontStyles.Bold, TextPrimary);

        // Rechts: Primäraktion (Nächste Runde)
        GameObject contGo = new GameObject("NextRoundButton", typeof(RectTransform), typeof(Image), typeof(Button));
        contGo.transform.SetParent(overlay.transform, false);
        RectTransform contRt = contGo.GetComponent<RectTransform>();
        contRt.anchorMin = contRt.anchorMax = contRt.pivot = new Vector2(0.5f, 0.5f);
        contRt.anchoredPosition = new Vector2(actionOffsetX, actionY);
        contRt.sizeDelta = new Vector2(actionW, actionH);
        Image contImg = contGo.GetComponent<Image>();
        contImg.color = Color.white;
        Button contBtn = contGo.GetComponent<Button>();
        contBtn.targetGraphic = contImg;
        ApplyButtonColors(contBtn, PrimaryBtnNormal, PrimaryBtnHover, PrimaryBtnPressed, SurfaceDimmed);
        contBtn.onClick.AddListener(Close);

        continueButtonText = CreateText("Label", contGo.transform, Vector2.zero, new Vector2(actionW - 24f, 36f),
            17f, FontStyles.Bold, PrimaryBtnText);
    }

    CardSlot BuildCardSlot(int index, Transform parent, Vector2 pos, Vector2 size)
    {
        CardSlot slot = new CardSlot();

        // Feiner Rahmen (1.5 px)
        slot.root = new GameObject($"BoostCard_{index}", typeof(RectTransform), typeof(Image));
        slot.root.transform.SetParent(parent, false);
        RectTransform rootRt = slot.root.GetComponent<RectTransform>();
        rootRt.anchorMin = rootRt.anchorMax = rootRt.pivot = new Vector2(0.5f, 0.5f);
        rootRt.anchoredPosition = pos;
        rootRt.sizeDelta = size;
        slot.borderImage = slot.root.GetComponent<Image>();
        slot.borderImage.raycastTarget = false;

        // Klickbare Kartenfläche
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
        int capturedIndex = index;
        slot.button.onClick.AddListener(() => TryBuySlot(capturedIndex));

        // Titel oben links
        slot.titleLabel = CreateAnchoredText("Title", body.transform,
            new Vector2(0f, 1f), new Vector2(16f, -14f), new Vector2(size.x - 56f, 24f),
            17f, FontStyles.Bold, TextPrimary, TextAlignmentOptions.TopLeft);

        // Tastennummer oben rechts
        slot.keyLabel = CreateAnchoredText("Key", body.transform,
            new Vector2(1f, 1f), new Vector2(-14f, -15f), new Vector2(28f, 22f),
            13f, FontStyles.Normal, TextMuted, TextAlignmentOptions.TopRight);
        slot.keyLabel.text = (index + 1).ToString();

        // Kurzer Effekt in der Mitte
        slot.descLabel = CreateAnchoredText("Effect", body.transform,
            new Vector2(0f, 1f), new Vector2(16f, -43f), new Vector2(size.x - 32f, 24f),
            14f, FontStyles.Normal, TextSecondary, TextAlignmentOptions.TopLeft);

        // Preis / Status unten links
        slot.priceLabel = CreateAnchoredText("Price", body.transform,
            new Vector2(0f, 0f), new Vector2(16f, 13f), new Vector2(size.x - 32f, 22f),
            15f, FontStyles.Bold, ColorMoney, TextAlignmentOptions.BottomLeft);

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
