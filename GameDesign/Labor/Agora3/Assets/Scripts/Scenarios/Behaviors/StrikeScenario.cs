using System.Collections.Generic;
using UnityEngine;

// 2. STREIKS
// Vorbote (Stufe 1): Einzelne rote Bürger mit Protestschildern sammeln sich am Rand/Eingang und wippen wütend.
// Ausbruch (Stufe 2): Demonstranten-Gruppen mit Schildern & rot-weißen Absperrungen blockieren physisch
// Produktionsmaschinen, einen Marktstand und einen Thekenplatz.
public class StrikeScenario : ScenarioBehavior
{
    public override ScenarioId Id => ScenarioId.Strike;

    private static readonly string[] Slogans = { "STREIK!", "STOPP!", "FAIR!", "NEIN!" };

    private readonly List<Transform> signPivots = new List<Transform>();
    private readonly List<GameObject> edgeProtesters = new List<GameObject>();
    private readonly List<int> blockedProducers = new List<int>();
    private int blockedMarketStall = -1;
    private int blockedCounterSlot = -1;

    public override void OnPressureChanged(float pressure, ScenarioStage currentStage)
    {
        int desired = Mathf.RoundToInt(Mathf.Lerp(2f, 6f, Mathf.InverseLerp(0.35f, 1f, pressure)));
        while (edgeProtesters.Count < desired)
        {
            int idx = edgeProtesters.Count;
            float x = -8.5f + idx * 3.1f;
            Vector3 pos = new Vector3(x, 0f, -9.2f);
            GameObject p = Track(ProceduralPropFactory.CreateProtester(
                ctx.propRoot, pos, Slogans[idx % Slogans.Length], out Transform pivot));
            edgeProtesters.Add(p);
            signPivots.Add(pivot);
        }
    }

    public override void OnActivate()
    {
        if (ctx.level == null) return;

        // 1. Eine zufällige (nicht die erste Holz-) Produktionsmaschine bestreiken
        if (ctx.level.ProducerCount > 0)
        {
            int prodIdx = ctx.level.ProducerCount > 1 ? Random.Range(1, ctx.level.ProducerCount) : 0;
            ctx.level.SetProducerBlocked(prodIdx, true, "STREIK!");
            blockedProducers.Add(prodIdx);

            Vector3 center = ctx.level.GetProducerCenterLocal(prodIdx);
            Track(ProceduralPropFactory.CreateWarningBarricade(ctx.propRoot, center + new Vector3(0f, 0f, -1.1f), 2.0f));
            SpawnPicketLine(center + new Vector3(0f, 0f, -1.45f), 3);
        }

        // 2. Einen Marktstand bestreiken
        if (ctx.level.MarketStallCount > 0)
        {
            blockedMarketStall = Random.Range(0, ctx.level.MarketStallCount);
            ctx.level.SetMarketStallBlocked(blockedMarketStall, true, "STREIK!");
            Vector3 stallPos = ctx.level.GetMarketStallCenterLocal(blockedMarketStall);
            Track(ProceduralPropFactory.CreateWarningBarricade(ctx.propRoot, stallPos + new Vector3(-1.1f, 0f, 0f), 1.6f));
            SpawnPicketLine(stallPos + new Vector3(-1.45f, 0f, 0f), 2);
        }

        // 3. Einen Thekenplatz durch Demonstranten blockieren
        if (ctx.level.CounterSlotCount > 2)
        {
            blockedCounterSlot = Random.Range(0, ctx.level.CounterSlotCount);
            ctx.level.SetCounterSlotBlocked(blockedCounterSlot, true);
            Vector3 counterPos = ctx.level.GetCounterCellLocal(blockedCounterSlot);
            GameObject p = Track(ProceduralPropFactory.CreateProtester(
                ctx.propRoot, counterPos, "STREIK!", out Transform pivot));
            signPivots.Add(pivot);
        }
    }

    void SpawnPicketLine(Vector3 center, int count)
    {
        for (int i = 0; i < count; i++)
        {
            float off = (i - (count - 1) * 0.5f) * 0.95f;
            Vector3 pos = center + new Vector3(off, 0f, Random.Range(-0.15f, 0.15f));
            Track(ProceduralPropFactory.CreateProtester(
                ctx.propRoot, pos, Slogans[(i + signPivots.Count) % Slogans.Length], out Transform pivot));
            signPivots.Add(pivot);
        }
    }

    public override void OnUpdate(float dt)
    {
        // Wippende Protestschilder
        for (int i = 0; i < signPivots.Count; i++)
        {
            Transform p = signPivots[i];
            if (p == null) continue;
            float bob = Mathf.Sin(Time.time * 6.5f + i * 1.1f);
            p.localPosition = new Vector3(0.32f, 0.45f + bob * 0.14f, 0f);
            p.localRotation = Quaternion.Euler(0f, 0f, bob * 10f);
        }
    }

    public override void FillModifiers(ScenarioModifiers mods)
    {
        if (stage != ScenarioStage.Active) return;
        mods.buyPriceMultiplier *= 1.25f;
    }

    public override void OnDeactivate()
    {
        if (ctx.level != null)
        {
            foreach (int idx in blockedProducers) ctx.level.SetProducerBlocked(idx, false);
            if (blockedMarketStall >= 0) ctx.level.SetMarketStallBlocked(blockedMarketStall, false);
            if (blockedCounterSlot >= 0) ctx.level.SetCounterSlotBlocked(blockedCounterSlot, false);
        }
        blockedProducers.Clear();
        blockedMarketStall = -1;
        blockedCounterSlot = -1;
        signPivots.Clear();
        edgeProtesters.Clear();
    }
}
