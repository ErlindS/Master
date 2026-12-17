using System.Collections.Generic;
using UnityEngine;

// 3. INFEKTIONEN (Corona)
// Vorbote (Stufe 1): Einzelne Kunden zeigen einen fahlen Grünschimmer & erste grüne Abstandskreise.
// Ausbruch (Stufe 2): Gelb-schwarze Quarantäne-Zonen auf dem Brett, ~60% der Kunden tragen pulsierende
// grüne Abstandskreise – Kontakt verlangsamt den Ball temporär; gedrosselter Kundenstrom (Lockdown).
public class InfectionScenario : ScenarioBehavior
{
    public override ScenarioId Id => ScenarioId.Infection;

    private readonly List<Vector3> quarantineZones = new List<Vector3>();
    private float slowRemaining;
    private int foreshadowInfected;

    public override void OnPressureChanged(float pressure, ScenarioStage currentStage)
    {
        if (ctx.level == null) return;
        int desired = pressure >= 0.65f ? 2 : 1;
        if (foreshadowInfected < desired)
        {
            foreach (EnemyMovement e in ctx.level.ActiveCustomers)
            {
                if (e == null || e.IsInfected) continue;
                InfectCustomer(e);
                foreshadowInfected++;
                if (foreshadowInfected >= desired) break;
            }
        }
    }

    public override void OnActivate()
    {
        if (ctx.level == null) return;

        // 3 Quarantäne-Zonen auf freien Zellen
        List<Vector2Int> free = new List<Vector2Int>();
        if (ctx.level.TryFindFreeCells(3, free))
        {
            foreach (Vector2Int cell in free)
            {
                Vector3 pos = ctx.level.BoardCellToLocal(cell.x, cell.y, 0f);
                Track(ProceduralPropFactory.CreateQuarantineZonePad(ctx.propRoot, pos, 2.2f));
                quarantineZones.Add(pos);
            }
        }

        // Bestehende Kunden teilweise infizieren
        foreach (EnemyMovement e in ctx.level.ActiveCustomers)
        {
            if (e != null && !e.IsInfected && Random.value < 0.6f)
                InfectCustomer(e);
        }
    }

    public override void OnCustomerSpawned(EnemyMovement customer)
    {
        if (customer == null) return;
        float chance = stage == ScenarioStage.Active ? 0.60f : 0.25f;
        if (Random.value < chance) InfectCustomer(customer);
    }

    void InfectCustomer(EnemyMovement customer)
    {
        customer.IsInfected = true;
        customer.SetBodyTint(new Color(0.42f, 0.90f, 0.50f), 0.45f);
        GameObject ring = ProceduralPropFactory.CreateQuarantineRing(customer.transform, 1.35f);
        customer.AttachAccessory(ring);
    }

    public override void OnUpdate(float dt)
    {
        if (slowRemaining > 0f) slowRemaining -= dt;
        if (stage != ScenarioStage.Active || ctx.level == null || ctx.ball == null) return;

        Vector3 ballWorld = ctx.ball.transform.position;
        Vector3 ballLocal = ctx.level.BallLocalPos;

        // Kontakt mit Abstandskreis eines infizierten Kunden
        foreach (EnemyMovement e in ctx.level.ActiveCustomers)
        {
            if (e == null || !e.IsInfected) continue;
            Vector3 d = ballWorld - e.transform.position;
            d.y = 0f;
            if (d.sqrMagnitude < 1.45f * 1.45f)
            {
                if (slowRemaining <= 0.1f)
                    ctx.level.ShowPopup("ABSTAND!", new Color(0.35f, 0.98f, 0.52f), ballWorld + Vector3.up * 1.5f);
                slowRemaining = 1.6f;
                break;
            }
        }

        // Kontakt mit einer Quarantäne-Zone auf dem Boden
        foreach (Vector3 z in quarantineZones)
        {
            Vector3 d = ballLocal - z;
            d.y = 0f;
            if (d.sqrMagnitude < 1.15f * 1.15f)
            {
                slowRemaining = Mathf.Max(slowRemaining, 0.35f);
                break;
            }
        }
    }

    public override void FillModifiers(ScenarioModifiers mods)
    {
        if (stage != ScenarioStage.Active) return;
        mods.spawnIntervalMultiplier *= 1.30f;
        if (slowRemaining > 0f) mods.ballSpeedMultiplier *= 0.50f;
    }

    public override void OnDeactivate()
    {
        quarantineZones.Clear();
        slowRemaining = 0f;
        foreshadowInfected = 0;
    }
}
