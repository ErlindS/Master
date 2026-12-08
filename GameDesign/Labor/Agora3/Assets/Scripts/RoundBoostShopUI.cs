using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;

// Zweiter Screen nach jeder Runde (Slay-the-Spire-Stil):
// Zeigt 9 zufällige Boost-Karten (3x3-Raster), von denen maximal 3 gekauft werden dürfen,
// plus einen Button zum kostenpflichtigen Entfernen von Kästen (Mauern).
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

    private BallGameLogic ball;
    private LevelManager level;
    private Action onContinue;

    private GameObject overlay;
    private TextMeshProUGUI titleText;
    private TextMeshProUGUI statsText;
    private TextMeshProUGUI continueButtonText;
    private Button removeWallButton;
    private Image removeWallButtonImage;
    private TextMeshProUGUI removeWallButtonText;

    private readonly CardSlot[] slots = new CardSlot[CardCount];
    private readonly List<TradeCatalog.BoostCard> currentOffers = new List<TradeCatalog.BoostCard>();
    private readonly bool[] bought = new bool[CardCount];
    private int boughtThisRound;

    private class CardSlot
    {
        public GameObject root;
        public Image borderImage;
        public Image headerImage;
        public TextMeshProUGUI titleLabel;
        public TextMeshProUGUI descLabel;
        public Button buyButton;
        public Image buyButtonImage;
        public TextMeshProUGUI buyButtonLabel;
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

        titleText.text = $"RUNDE {completedRound} GESCHAFFT!";
        continueButtonText.text = $"Nächste Runde (Runde {completedRound + 1})  →";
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
            string picksColor = boughtThisRound >= maxPicksPerRound ? "#FF9955" : "#FFD94A";
            statsText.text =
                $"<b>Geld:</b> <color=#FFD94A>{ball.Coins} G</color>" +
                $"   |   <b>Score:</b> <color=#66FF66>{ball.Served}</color>" +
                $"   |   <b>Highscore:</b> <color=#66CCFF>{ball.Highscore}</color>" +
                $"   |   <b>Ruf:</b> <color=#FF7777>{ball.lives}</color>" +
                $"   |   <b>Karten:</b> <color={picksColor}>{boughtThisRound}/{maxPicksPerRound}</color>";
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
            slot.borderImage.color = bought[i]
                ? new Color(0.30f, 0.85f, 0.40f)
                : (limitReached ? card.color * 0.45f : card.color);
            slot.headerImage.color = card.color * (bought[i] || limitReached ? 0.50f : 0.90f);
            slot.titleLabel.text = card.title;
            slot.descLabel.text = card.description.Replace("\n", " ");

            bool canAfford = !bought[i] && !limitReached && ball != null && ball.Coins >= card.cost;
            slot.buyButton.interactable = canAfford;

            if (bought[i])
            {
                slot.buyButtonImage.color = new Color(0.18f, 0.52f, 0.26f);
                slot.buyButtonLabel.text = "GEKAUFT";
            }
            else if (limitReached)
            {
                slot.buyButtonImage.color = new Color(0.24f, 0.24f, 0.28f);
                slot.buyButtonLabel.text = $"Limit ({maxPicksPerRound}/{maxPicksPerRound})";
            }
            else if (canAfford)
            {
                slot.buyButtonImage.color = new Color(0.85f, 0.62f, 0.12f);
                slot.buyButtonLabel.text = $"Kaufen: {card.cost} G  [{i + 1}]";
            }
            else
            {
                slot.buyButtonImage.color = new Color(0.28f, 0.28f, 0.32f);
                slot.buyButtonLabel.text = $"Kostet {card.cost} G";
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
                removeWallButtonImage.color = new Color(0.25f, 0.26f, 0.30f);
                removeWallButtonText.text = "Keine Kästen auf dem Feld";
            }
            else if (canRemove)
            {
                removeWallButtonImage.color = new Color(0.75f, 0.28f, 0.24f);
                removeWallButtonText.text = $"Kasten entfernen (-{wallRemoveCost} G)  [X]  ({walls})";
            }
            else
            {
                removeWallButtonImage.color = new Color(0.28f, 0.24f, 0.26f);
                removeWallButtonText.text = $"Kasten entfernen ({wallRemoveCost} G) – {walls} übrig";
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
        overlay.GetComponent<Image>().color = new Color(0.05f, 0.06f, 0.10f, 0.90f);

        // Titel
        titleText = CreateText("Title", overlay.transform, new Vector2(0f, 258f), new Vector2(820f, 52f), 36f, FontStyles.Bold, new Color(1f, 0.88f, 0.35f));

        // Statuszeile (Geld, Score, Highscore, Ruf, Karten-Limit)
        statsText = CreateText("Stats", overlay.transform, new Vector2(0f, 218f), new Vector2(960f, 34f), 21f, FontStyles.Normal, Color.white);

        // Untertitel
        CreateText("Hint", overlay.transform, new Vector2(0f, 190f), new Vector2(860f, 26f), 16f, FontStyles.Italic, new Color(0.78f, 0.82f, 0.90f))
            .text = $"Wähle bis zu {maxPicksPerRound} von {CardCount} Karten (Klick oder Tasten 1–9)";

        // 9 Karten im 3x3-Raster
        const float cardW = 250f;
        const float cardH = 114f;
        const float gapX = 16f;
        const float gapY = 12f;
        const float startY = 108f;

        for (int i = 0; i < CardCount; i++)
        {
            int row = i / 3;
            int col = i % 3;
            float x = (col - 1) * (cardW + gapX);
            float y = startY - row * (cardH + gapY);
            slots[i] = BuildCardSlot(i, overlay.transform, new Vector2(x, y), new Vector2(cardW, cardH));
        }

        // Unten links: Kasten entfernen (kostet Geld)
        GameObject rmGo = new GameObject("RemoveWallButton", typeof(RectTransform), typeof(Image), typeof(Button));
        rmGo.transform.SetParent(overlay.transform, false);
        RectTransform rmRt = rmGo.GetComponent<RectTransform>();
        rmRt.anchorMin = rmRt.anchorMax = rmRt.pivot = new Vector2(0.5f, 0.5f);
        rmRt.anchoredPosition = new Vector2(-195f, -242f);
        rmRt.sizeDelta = new Vector2(360f, 48f);
        removeWallButtonImage = rmGo.GetComponent<Image>();
        removeWallButton = rmGo.GetComponent<Button>();
        removeWallButton.onClick.AddListener(TryRemoveWall);
        removeWallButtonText = CreateText("RemoveWallLabel", rmGo.transform, Vector2.zero, new Vector2(350f, 44f), 18f, FontStyles.Bold, Color.white);

        // Unten rechts: Weiter-Button
        GameObject contGo = new GameObject("NextRoundButton", typeof(RectTransform), typeof(Image), typeof(Button));
        contGo.transform.SetParent(overlay.transform, false);
        RectTransform contRt = contGo.GetComponent<RectTransform>();
        contRt.anchorMin = contRt.anchorMax = contRt.pivot = new Vector2(0.5f, 0.5f);
        contRt.anchoredPosition = new Vector2(195f, -242f);
        contRt.sizeDelta = new Vector2(360f, 48f);
        contGo.GetComponent<Image>().color = new Color(0.20f, 0.55f, 0.92f);
        Button contBtn = contGo.GetComponent<Button>();
        contBtn.onClick.AddListener(Close);

        continueButtonText = CreateText("Label", contGo.transform, Vector2.zero, new Vector2(350f, 44f), 20f, FontStyles.Bold, Color.white);
    }

    CardSlot BuildCardSlot(int index, Transform parent, Vector2 pos, Vector2 size)
    {
        CardSlot slot = new CardSlot();

        // Äußerer Rahmen (farbig)
        slot.root = new GameObject($"BoostCard_{index}", typeof(RectTransform), typeof(Image));
        slot.root.transform.SetParent(parent, false);
        RectTransform rootRt = slot.root.GetComponent<RectTransform>();
        rootRt.anchorMin = rootRt.anchorMax = rootRt.pivot = new Vector2(0.5f, 0.5f);
        rootRt.anchoredPosition = pos;
        rootRt.sizeDelta = size;
        slot.borderImage = slot.root.GetComponent<Image>();

        // Dunkler Kartenkörper
        GameObject body = new GameObject("Body", typeof(RectTransform), typeof(Image));
        body.transform.SetParent(slot.root.transform, false);
        RectTransform bodyRt = body.GetComponent<RectTransform>();
        bodyRt.anchorMin = Vector2.zero;
        bodyRt.anchorMax = Vector2.one;
        bodyRt.offsetMin = new Vector2(3f, 3f);
        bodyRt.offsetMax = new Vector2(-3f, -3f);
        body.GetComponent<Image>().color = new Color(0.11f, 0.13f, 0.19f, 1f);

        // Farbiges Kopf-Banner
        GameObject header = new GameObject("Header", typeof(RectTransform), typeof(Image));
        header.transform.SetParent(body.transform, false);
        RectTransform headerRt = header.GetComponent<RectTransform>();
        headerRt.anchorMin = new Vector2(0f, 1f);
        headerRt.anchorMax = new Vector2(1f, 1f);
        headerRt.pivot = new Vector2(0.5f, 1f);
        headerRt.anchoredPosition = Vector2.zero;
        headerRt.sizeDelta = new Vector2(0f, 30f);
        slot.headerImage = header.GetComponent<Image>();

        slot.titleLabel = CreateText("Title", header.transform, Vector2.zero, new Vector2(size.x - 14f, 28f), 16f, FontStyles.Bold, Color.white);

        // Beschreibung
        slot.descLabel = CreateText("Description", body.transform, new Vector2(0f, 3f), new Vector2(size.x - 18f, 38f), 14f, FontStyles.Normal, new Color(0.90f, 0.92f, 0.96f));
        slot.descLabel.textWrappingMode = TextWrappingModes.Normal;

        // Kaufen-Button
        GameObject btnGo = new GameObject("BuyButton", typeof(RectTransform), typeof(Image), typeof(Button));
        btnGo.transform.SetParent(body.transform, false);
        RectTransform btnRt = btnGo.GetComponent<RectTransform>();
        btnRt.anchorMin = new Vector2(0.5f, 0f);
        btnRt.anchorMax = new Vector2(0.5f, 0f);
        btnRt.pivot = new Vector2(0.5f, 0f);
        btnRt.anchoredPosition = new Vector2(0f, 6f);
        btnRt.sizeDelta = new Vector2(size.x - 20f, 30f);

        slot.buyButtonImage = btnGo.GetComponent<Image>();
        slot.buyButton = btnGo.GetComponent<Button>();
        int capturedIndex = index;
        slot.buyButton.onClick.AddListener(() => TryBuySlot(capturedIndex));

        slot.buyButtonLabel = CreateText("BuyLabel", btnGo.transform, Vector2.zero, new Vector2(size.x - 24f, 28f), 15f, FontStyles.Bold, Color.white);

        return slot;
    }

    static TextMeshProUGUI CreateText(string name, Transform parent, Vector2 anchoredPos, Vector2 size, float fontSize, FontStyles style, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;
        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.fontSize = fontSize;
        tmp.fontStyle = style;
        tmp.color = color;
        tmp.richText = true;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        return tmp;
    }
}
