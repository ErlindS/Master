using System.Collections.Generic;
using UnityEngine;

// 11. KI-AUTOMATION
// Vorbote (Stufe 1): Leuchtende cyanfarbene Datenleitungen verbinden Fabriken mit dem Kombinierer;
// eine erste Scanner-Drohne kreist über der Maschine.
// Ausbruch (Stufe 2): Cyber-Grid, 2 autonome KI-Drohnen fliegen über das Feld und greifen
// Teile ab, Maschinen laufen +60% schneller, Kunden werden zu Bot-/Konzern-Kunden mit komplexen Wünschen.
public class AiAutomationScenario : ScenarioBehavior
{
    public override ScenarioId Id => ScenarioId.AiAutomation;

    private class Drone
    {
        public Transform tr;
        public Vector3 targetLocal;
        public float actionTimer;
    }

    private readonly List<Drone> drones = new List<Drone>();
    private int linesBuilt;

    public override void OnPressureChanged(float pressure, ScenarioStage currentStage)
    {
        if (ctx.level == null) return;
        int desiredLines = Mathf.RoundToInt(Mathf.Lerp(1f, ctx.level.ProducerCount, Mathf.InverseLerp(0.35f, 1f, pressure)));
        while (linesBuilt < desiredLines && linesBuilt < ctx.level.ProducerCount)
        {
            Vector3 from = ctx.level.GetProducerCenterLocal(linesBuilt);
            Vector3 to = ctx.level.MachineCenterLocal;
            Track(ProceduralPropFactory.CreateDataLine(ctx.propRoot, from, to));
            linesBuilt++;
        }

        if (drones.Count == 0 && pressure >= 0.55f)
            SpawnDrone(ctx.level.MachineCenterLocal + Vector3.up * 2.4f);
    }

    public override void OnActivate()
    {
        if (ctx.level == null) return;

        // Zusätzliche Cyber-Grid-Leitungen zu den Marktständen
        for (int i = 0; i < ctx.level.MarketStallCount; i++)
        {
            Track(ProceduralPropFactory.CreateDataLine(
                ctx.propRoot, ctx.level.MachineCenterLocal, ctx.level.GetMarketStallCenterLocal(i)));
        }

        while (drones.Count < 2)
            SpawnDrone(new Vector3(Random.Range(-5f, 5f), 2.4f, Random.Range(-5f, 5f)));

        // Bestehende Kunden optisch in Cyan-Bots verwandeln
        foreach (EnemyMovement e in ctx.level.ActiveCustomers)
            if (e != null) StyleAsBot(e);
    }

    void SpawnDrone(Vector3 startLocal)
    {
        GameObject go = Track(ProceduralPropFactory.CreateAiDrone(ctx.propRoot, startLocal));
        drones.Add(new Drone
        {
            tr = go.transform,
            targetLocal = startLocal,
            actionTimer = Random.Range(3f, 6f)
        });
    }

    public override void OnCustomerSpawned(EnemyMovement customer)
    {
        if (stage == ScenarioStage.Active && customer != null)
            StyleAsBot(customer);
    }

    void StyleAsBot(EnemyMovement customer)
    {
        customer.SetBodyTint(new Color(0.14f, 0.85f, 0.96f), 0.55f);
    }

    public override void OnUpdate(float dt)
    {
        if (ctx.level == null) return;

        for (int i = 0; i < drones.Count; i++)
        {
            Drone d = drones[i];
            if (d.tr == null) continue;

            if (stage == ScenarioStage.Foreshadow)
            {
                float a = Time.time * 0.9f + i * 3.14f;
                Vector3 c = ctx.level.MachineCenterLocal;
                d.tr.localPosition = c + new Vector3(Mathf.Cos(a) * 2.6f, 2.4f + Mathf.Sin(Time.time * 3f) * 0.15f, Mathf.Sin(a) * 2.6f);
                d.tr.Rotate(0f, 90f * dt, 0f, Space.Self);
                continue;
            }

            // Im Ausbruch: Drohnen fliegen zwischen Fabriken und greifen periodisch fertige Teile ab
            Vector3 toTarget = d.targetLocal - d.tr.localPosition;
            if (toTarget.sqrMagnitude > 0.15f)
            {
                d.tr.localPosition += toTarget.normalized * 4.2f * dt;
            }
            d.tr.localPosition = new Vector3(d.tr.localPosition.x, 2.35f + Mathf.Sin(Time.time * 4f + i) * 0.14f, d.tr.localPosition.z);
            d.tr.Rotate(0f, 140f * dt, 0f, Space.Self);

            d.actionTimer -= dt;
            if (d.actionTimer <= 0f)
            {
                d.actionTimer = 11.5f;
                if (ctx.level.TryTakeFromAnyProducer(out string partName, out Vector3 pPos))
                {
                    d.targetLocal = pPos + Vector3.up * 2.35f;
                    ctx.level.ShowPopup($"KI-Drohne scannt {partName}", new Color(0.2f, 0.95f, 1f), ctx.propRoot.position + pPos + Vector3.up * 1.6f);
                }
                else
                {
                    d.targetLocal = new Vector3(Random.Range(-6f, 6f), 2.35f, Random.Range(-6f, 6f));
                }
            }
        }
    }

    public override void FillModifiers(ScenarioModifiers mods)
    {
        if (stage != ScenarioStage.Active) return;
        mods.producerSpeedMultiplier *= 1.60f;
        mods.tipMultiplier *= 0.25f;
        mods.onlyComplexProducts = true;
    }

    public override void OnDeactivate()
    {
        drones.Clear();
        linesBuilt = 0;
    }
}
