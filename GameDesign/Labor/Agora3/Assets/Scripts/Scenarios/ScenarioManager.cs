using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Zentrale Steuerung für alle 11 Szenarien.
// Wertet die Kunden-Punkte (Bürger / Politiker / Unternehmer) aus,
// baut beobachtbare Vorboten (Stufe 1) live in der 3D-Welt auf
// und löst bei 100 % Druck das jeweilige Szenario (Stufe 2) aus.
public class ScenarioManager : MonoBehaviour
{
    public const float ForeshadowThreshold = 0.35f;

    public ScenarioId ActiveScenario { get; private set; } = ScenarioId.None;
    public ScenarioStage ActiveStage { get; private set; } = ScenarioStage.Inactive;
    public float ActivePressure { get; private set; }
    public ScenarioModifiers CurrentModifiers { get; } = new ScenarioModifiers();

    public event Action<ScenarioId, ScenarioStage> ScenarioChanged;

    private LevelManager level;
    private BallGameLogic ball;
    private EnvironmentVisualController visuals;
    private ScenarioUI ui;
    private Transform propRoot;

    private readonly Dictionary<ScenarioId, ScenarioBehavior> behaviors = new Dictionary<ScenarioId, ScenarioBehavior>();
    private readonly Dictionary<ScenarioId, float> pressures = new Dictionary<ScenarioId, float>();
    private readonly Dictionary<ScenarioId, int> cooldownRounds = new Dictionary<ScenarioId, int>();

    private int activeRoundsRemaining;
    private bool initialized;

    public void Init(LevelManager levelManager, BallGameLogic ballLogic)
    {
        if (initialized) return;
        initialized = true;

        level = levelManager;
        ball = ballLogic;

        visuals = GetComponent<EnvironmentVisualController>();
        if (visuals == null) visuals = gameObject.AddComponent<EnvironmentVisualController>();
        visuals.Init(level != null ? level.ground : null);

        GameObject rootGo = new GameObject("ScenarioProps");
        rootGo.transform.SetParent(transform, false);
        propRoot = rootGo.transform;

        ScenarioContext ctx = new ScenarioContext
        {
            level = level,
            ball = ball,
            manager = this,
            visuals = visuals,
            propRoot = propRoot
        };

        RegisterBehavior(new OverconsumptionScenario(), ctx);
        RegisterBehavior(new StrikeScenario(), ctx);
        RegisterBehavior(new InfectionScenario(), ctx);
        RegisterBehavior(new WarScenario(), ctx);
        RegisterBehavior(new RobberyScenario(), ctx);
        RegisterBehavior(new GentrificationScenario(), ctx);
        RegisterBehavior(new OverregulationScenario(), ctx);
        RegisterBehavior(new ClimateChangeScenario(), ctx);
        RegisterBehavior(new DemographicCollapseScenario(), ctx);
        RegisterBehavior(new NeoFeudalismScenario(), ctx);
        RegisterBehavior(new AiAutomationScenario(), ctx);

        ui = FindAnyObjectByType<ScenarioUI>();
        if (ui == null) ui = gameObject.AddComponent<ScenarioUI>();
        ui.Init(this, ball);

        CurrentModifiers.Reset();
    }

    void RegisterBehavior(ScenarioBehavior behavior, ScenarioContext ctx)
    {
        behavior.Init(ctx);
        behaviors[behavior.Id] = behavior;
        pressures[behavior.Id] = 0f;
        cooldownRounds[behavior.Id] = 0;
    }

    void Update()
    {
        if (!initialized || ball == null) return;

        HandleDebugHotkeys();

        if (ball.IsPaused || ball.IsGameOver) return;

        // Modifikatoren jeden Frame neu sammeln (inkl. dynamischer Zonen wie Pfütze/Schranke/Quarantäne)
        CurrentModifiers.Reset();
        if (ActiveScenario != ScenarioId.None && behaviors.TryGetValue(ActiveScenario, out ScenarioBehavior active))
        {
            active.OnUpdate(Time.deltaTime);
            active.FillModifiers(CurrentModifiers);
        }

        UpdateThemeTarget();
    }

    void UpdateThemeTarget()
    {
        if (visuals == null) return;
        if (ActiveScenario == ScenarioId.None || ActiveStage == ScenarioStage.Inactive)
        {
            visuals.SetNeutral();
            return;
        }

        ScenarioMeta meta = ScenarioCatalog.Get(ActiveScenario);
        if (meta == null) { visuals.SetNeutral(); return; }

        if (ActiveStage == ScenarioStage.Active)
        {
            visuals.SetTargetTheme(meta.activeTheme);
        }
        else
        {
            float blend = Mathf.InverseLerp(ForeshadowThreshold, 1f, ActivePressure) * 0.45f;
            visuals.SetTargetTheme(EnvironmentTheme.Lerp(EnvironmentTheme.Neutral, meta.activeTheme, blend));
        }
    }

    // ================= Spiel-Ereignisse -> Punkte-Druck =================

    public void NotifyRoundStarted(int round)
    {
        if (!initialized) return;

        // Cooldowns herunterzählen
        List<ScenarioId> keys = new List<ScenarioId>(cooldownRounds.Keys);
        foreach (ScenarioId id in keys)
            if (cooldownRounds[id] > 0) cooldownRounds[id]--;

        // Aktives Szenario nach seiner Dauer wieder abklingen lassen, damit Abwechslung entsteht
        if (ActiveStage == ScenarioStage.Active)
        {
            activeRoundsRemaining--;
            if (activeRoundsRemaining <= 0)
            {
                ScenarioId finished = ActiveScenario;
                DeactivateCurrent();
                pressures[finished] = 0f;
                cooldownRounds[finished] = 2;
                EvaluateLeadingScenario();
            }
            else if (behaviors.TryGetValue(ActiveScenario, out ScenarioBehavior b))
            {
                b.OnRoundStarted(round);
            }
        }
        else
        {
            // Demografischer Kollaps baut sich in späteren Runden auf, wenn Bürger fehlen
            if (round >= 3 && ball != null)
            {
                int total = Mathf.Max(1, ball.HappyCitizens + ball.HappyPoliticians + ball.HappyEntrepreneurs);
                float citizenShare = ball.HappyCitizens / (float)total;
                if (citizenShare < 0.22f)
                    AddPressure(ScenarioId.DemographicCollapse, 0.35f);
            }
            EvaluateLeadingScenario();
        }
    }

    public void NotifyCustomerServed(EnemyMovement customer, Vector3 worldPos)
    {
        if (!initialized || ball == null || customer == null) return;

        int cit = ball.HappyCitizens;
        int pol = ball.HappyPoliticians;
        int ent = ball.HappyEntrepreneurs;
        int total = Mathf.Max(1, cit + pol + ent);
        int round = level != null ? level.CurrentRound : 1;

        // 1. Punkte-Einfluss je nach bedientem Kundentyp (bewusst ruhig, damit Vorboten sichtbar wachsen)
        switch (customer.BuyerType)
        {
            case TradeCatalog.CustomerType.Citizen:
                AddPressure(ScenarioId.Overconsumption, 0.07f);
                AddPressure(ScenarioId.ClimateChange, 0.03f);
                if (cit - Mathf.Min(pol, ent) >= 3)
                    AddPressure(ScenarioId.Strike, 0.07f);
                // Bürger bedienen wirkt Demografischem Kollaps & Gentrifizierung entgegen
                AddPressure(ScenarioId.DemographicCollapse, -0.08f);
                AddPressure(ScenarioId.Gentrification, -0.04f);
                break;

            case TradeCatalog.CustomerType.Politician:
                AddPressure(ScenarioId.Overregulation, 0.075f);
                if (level != null && level.ActiveCustomerCount >= 3)
                    AddPressure(ScenarioId.Infection, 0.07f);
                if (pol >= 6 && total >= 14)
                    AddPressure(ScenarioId.War, 0.07f);
                if (ent >= 4 && cit < pol)
                    AddPressure(ScenarioId.Gentrification, 0.06f);
                if (round >= 3 && ent >= 5 && pol >= 5)
                    AddPressure(ScenarioId.NeoFeudalism, 0.075f);
                break;

            case TradeCatalog.CustomerType.Entrepreneur:
                AddPressure(ScenarioId.AiAutomation, 0.075f);
                AddPressure(ScenarioId.ClimateChange, 0.035f);
                if (ent - cit >= 3 || ball.Coins >= 30)
                    AddPressure(ScenarioId.Robbery, 0.07f);
                if (pol >= 4 && cit < ent)
                    AddPressure(ScenarioId.Gentrification, 0.065f);
                if (round >= 3 && pol >= 5 && ent >= 5)
                    AddPressure(ScenarioId.NeoFeudalism, 0.075f);
                break;
        }

        // Aktives oder sich anbahnendes Szenario über den Verkauf informieren (z. B. Paket wegwerfen!)
        if (ActiveScenario != ScenarioId.None && behaviors.TryGetValue(ActiveScenario, out ScenarioBehavior active))
            active.OnCustomerServed(customer, worldPos);

        // Zeitungs-Eintrag zur Kundenwirkung
        if (ui != null) ui.ReportCustomerServed(customer.BuyerType, customer.Wish != null ? customer.Wish.name : "Ware");

        // Erst ab Runde 2 oder nach mindestens 6 bedienten Kunden kippt die Welt
        if (round >= 2 || ball.Served >= 6)
            EvaluateLeadingScenario();
    }

    public void NotifyCustomerAngry(EnemyMovement customer)
    {
        if (!initialized) return;
        if (customer != null && customer.BuyerType == TradeCatalog.CustomerType.Citizen)
        {
            AddPressure(ScenarioId.Strike, 0.12f);
            AddPressure(ScenarioId.Robbery, 0.08f);
        }
        if (ui != null && customer != null)
            ui.AddNewsHeadline($"Verärgerter {TradeCatalog.ProfileOf(customer.BuyerType).name} verlässt den Platz (-1 Ruf).", new Color(0.92f, 0.36f, 0.36f));
        EvaluateLeadingScenario();
    }

    public void NotifyPartBought(TradeCatalog.Part part, Vector3 worldPos)
    {
        if (!initialized) return;
        AddPressure(ScenarioId.Overconsumption, 0.02f);
        AddPressure(ScenarioId.ClimateChange, 0.012f);

        if (ActiveScenario != ScenarioId.None && behaviors.TryGetValue(ActiveScenario, out ScenarioBehavior active))
            active.OnPartBought(part, worldPos);
    }

    public void NotifyCustomerSpawned(EnemyMovement customer)
    {
        if (!initialized || customer == null) return;
        if (ActiveScenario != ScenarioId.None && behaviors.TryGetValue(ActiveScenario, out ScenarioBehavior active))
            active.OnCustomerSpawned(customer);
    }

    void AddPressure(ScenarioId id, float delta)
    {
        if (id == ScenarioId.None) return;
        if (cooldownRounds.TryGetValue(id, out int cd) && cd > 0 && delta > 0f) return;
        float cur = pressures.TryGetValue(id, out float v) ? v : 0f;
        pressures[id] = Mathf.Clamp01(cur + delta);
    }

    void EvaluateLeadingScenario()
    {
        // Läuft bereits ein voll aktives Szenario, bleibt es aktiv bis zum Rundenende
        if (ActiveStage == ScenarioStage.Active) return;

        ScenarioId best = ScenarioId.None;
        float bestPressure = 0f;

        foreach (KeyValuePair<ScenarioId, float> kv in pressures)
        {
            if (cooldownRounds.TryGetValue(kv.Key, out int cd) && cd > 0) continue;
            if (kv.Value > bestPressure)
            {
                bestPressure = kv.Value;
                best = kv.Key;
            }
        }

        if (best == ScenarioId.None || bestPressure < ForeshadowThreshold)
        {
            if (ActiveScenario != ScenarioId.None) DeactivateCurrent();
            return;
        }

        ScenarioStage desiredStage = bestPressure >= 0.999f ? ScenarioStage.Active : ScenarioStage.Foreshadow;

        if (best != ActiveScenario)
        {
            DeactivateCurrent();
            ActiveScenario = best;
        }

        ScenarioStage previousStage = ActiveStage;
        ActiveStage = desiredStage;
        ActivePressure = bestPressure;

        if (behaviors.TryGetValue(ActiveScenario, out ScenarioBehavior b))
        {
            b.SetStage(ActiveStage, ActivePressure);
            if (ActiveStage == ScenarioStage.Foreshadow && previousStage == ScenarioStage.Inactive)
            {
                if (ui != null) ui.ReportForeshadow(ActiveScenario);
            }
            else if (ActiveStage == ScenarioStage.Active && previousStage != ScenarioStage.Active)
            {
                activeRoundsRemaining = 2;
                b.OnRoundStarted(level != null ? level.CurrentRound : 1);
                if (ui != null) ui.ShowAnnouncement(ActiveScenario);
            }
        }

        ScenarioChanged?.Invoke(ActiveScenario, ActiveStage);
    }

    public void DeactivateCurrent()
    {
        if (ActiveScenario != ScenarioId.None && behaviors.TryGetValue(ActiveScenario, out ScenarioBehavior b))
            b.SetStage(ScenarioStage.Inactive, 0f);

        ActiveScenario = ScenarioId.None;
        ActiveStage = ScenarioStage.Inactive;
        ActivePressure = 0f;
        CurrentModifiers.Reset();
        if (visuals != null) visuals.SetNeutral();
        ScenarioChanged?.Invoke(ScenarioId.None, ScenarioStage.Inactive);
    }

    // ================= Debug-Steuerung (F1–F11: Vorbote -> Ausbruch, F12: Reset) =================

    public void ForceScenario(ScenarioId id, ScenarioStage stage)
    {
        if (id == ScenarioId.None || stage == ScenarioStage.Inactive)
        {
            DeactivateCurrent();
            return;
        }

        if (ActiveScenario != id) DeactivateCurrent();

        ActiveScenario = id;
        ActiveStage = stage;
        ActivePressure = stage == ScenarioStage.Active ? 1f : 0.72f;
        pressures[id] = ActivePressure;
        cooldownRounds[id] = 0;

        if (behaviors.TryGetValue(id, out ScenarioBehavior b))
        {
            b.SetStage(stage, ActivePressure);
            if (stage == ScenarioStage.Active)
            {
                activeRoundsRemaining = 2;
                b.OnRoundStarted(level != null ? level.CurrentRound : 1);
                if (ui != null) ui.ShowAnnouncement(id);
            }
        }
        ScenarioChanged?.Invoke(ActiveScenario, ActiveStage);
    }

    void HandleDebugHotkeys()
    {
        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        if (kb.f12Key.wasPressedThisFrame) { DeactivateCurrent(); return; }

        ScenarioId pressed = ScenarioId.None;
        if (kb.f1Key.wasPressedThisFrame)       pressed = ScenarioId.Overconsumption;
        else if (kb.f2Key.wasPressedThisFrame)  pressed = ScenarioId.Strike;
        else if (kb.f3Key.wasPressedThisFrame)  pressed = ScenarioId.Infection;
        else if (kb.f4Key.wasPressedThisFrame)  pressed = ScenarioId.War;
        else if (kb.f5Key.wasPressedThisFrame)  pressed = ScenarioId.Robbery;
        else if (kb.f6Key.wasPressedThisFrame)  pressed = ScenarioId.Gentrification;
        else if (kb.f7Key.wasPressedThisFrame)  pressed = ScenarioId.Overregulation;
        else if (kb.f8Key.wasPressedThisFrame)  pressed = ScenarioId.ClimateChange;
        else if (kb.f9Key.wasPressedThisFrame)  pressed = ScenarioId.DemographicCollapse;
        else if (kb.f10Key.wasPressedThisFrame) pressed = ScenarioId.NeoFeudalism;
        else if (kb.f11Key.wasPressedThisFrame) pressed = ScenarioId.AiAutomation;

        if (pressed == ScenarioId.None) return;

        // 1. Druck = Vorbote (Stufe 1), 2. Druck = Ausbruch (Stufe 2)
        if (ActiveScenario == pressed && ActiveStage == ScenarioStage.Foreshadow)
            ForceScenario(pressed, ScenarioStage.Active);
        else
            ForceScenario(pressed, ScenarioStage.Foreshadow);
    }
}
