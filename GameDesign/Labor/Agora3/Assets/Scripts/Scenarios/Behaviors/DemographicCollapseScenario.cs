using System.Collections.Generic;
using UnityEngine;

// 9. DEMOGRAFISCHER KOLLAPS
// Vorbote (Stufe 1): Erste Thekenplätze bekommen "GESCHLOSSEN"-Schilder; Welt verblasst langsam.
// Ausbruch (Stufe 2): Hälfte der Thekenplätze ist verwaist/gesperrt, langsame Staubpartikel treiben
// durch die Luft, weniger & deutlich langsamere Kunden, Fabriken arbeiten träger (Fachkräftemangel).
public class DemographicCollapseScenario : ScenarioBehavior
{
    public override ScenarioId Id => ScenarioId.DemographicCollapse;

    private readonly List<int> closedSlots = new List<int>();
    private readonly List<Transform> dustMotes = new List<Transform>();

    public override void OnPressureChanged(float pressure, ScenarioStage currentStage)
    {
        if (ctx.level == null) return;
        if (closedSlots.Count == 0 && ctx.level.CounterSlotCount > 2)
            CloseCounterSlot(0);
    }

    public override void OnActivate()
    {
        if (ctx.level == null) return;

        // Hälfte der Thekenplätze abschalten & mit "GESCHLOSSEN"-Schildern versehen
        int targetClosed = Mathf.Max(1, ctx.level.CounterSlotCount / 2);
        for (int i = 0; i < ctx.level.CounterSlotCount && closedSlots.Count < targetClosed; i += 2)
            CloseCounterSlot(i);

        // Langsam schwebende graue Staubpartikel in der Luft
        Material dustMat = ProceduralPropFactory.MakeTransparent(new Color(0.72f, 0.74f, 0.78f, 0.45f));
        for (int i = 0; i < 18; i++)
        {
            GameObject mote = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            mote.name = "DustMote";
            Object.Destroy(mote.GetComponent<Collider>());
            mote.transform.SetParent(ctx.propRoot, false);
            mote.transform.localPosition = new Vector3(Random.Range(-9f, 9f), Random.Range(0.5f, 3.2f), Random.Range(-9f, 9f));
            mote.transform.localScale = Vector3.one * Random.Range(0.08f, 0.16f);
            mote.GetComponent<Renderer>().material = dustMat;
            Track(mote);
            dustMotes.Add(mote.transform);
        }

        foreach (EnemyMovement e in ctx.level.ActiveCustomers)
            if (e != null) StyleAgingCustomer(e);
    }

    void CloseCounterSlot(int slot)
    {
        if (closedSlots.Contains(slot)) return;
        closedSlots.Add(slot);
        ctx.level.SetCounterSlotBlocked(slot, true);
        Vector3 pos = ctx.level.GetCounterCellLocal(slot);
        Track(ProceduralPropFactory.CreateClosedSign(ctx.propRoot, pos));
    }

    public override void OnCustomerSpawned(EnemyMovement customer)
    {
        if (stage == ScenarioStage.Active && customer != null)
            StyleAgingCustomer(customer);
    }

    void StyleAgingCustomer(EnemyMovement customer)
    {
        customer.SetBodyTint(new Color(0.66f, 0.68f, 0.72f), 0.1f);
        customer.SetWalkSpeedMultiplier(0.55f);
    }

    public override void OnUpdate(float dt)
    {
        for (int i = 0; i < dustMotes.Count; i++)
        {
            Transform m = dustMotes[i];
            if (m == null) continue;
            Vector3 p = m.localPosition;
            p.x += Mathf.Sin(Time.time * 0.4f + i) * 0.18f * dt;
            p.y += Mathf.Cos(Time.time * 0.35f + i * 1.7f) * 0.12f * dt;
            m.localPosition = p;
        }
    }

    public override void FillModifiers(ScenarioModifiers mods)
    {
        if (stage != ScenarioStage.Active) return;
        mods.producerSpeedMultiplier *= 0.65f;
        mods.customerWalkSpeedMultiplier *= 0.55f;
        mods.spawnIntervalMultiplier *= 1.45f;
        mods.maxConcurrentCustomersDelta -= 2;
        mods.patienceMultiplier *= 1.40f;
    }

    public override void OnDeactivate()
    {
        if (ctx.level != null)
        {
            foreach (int slot in closedSlots)
                ctx.level.SetCounterSlotBlocked(slot, false);
        }
        closedSlots.Clear();
        dustMotes.Clear();
    }
}
