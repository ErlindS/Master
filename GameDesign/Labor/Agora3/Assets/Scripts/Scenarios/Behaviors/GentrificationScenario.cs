using System.Collections.Generic;
using UnityEngine;
using TMPro;

// 6. GENTRIFIZIERUNG
// Vorbote (Stufe 1): Weiße Marmor-Kacheln mit Goldrand breiten sich nach und nach auf dem Brett aus.
// Ausbruch (Stufe 2): VIP-Samtkordeln vor der Theke, goldene $$$-Schilder am Markt, VIP-Kunden mit
// goldener Krone, normale Bürger bleiben weg, +60% Einkauf & Erlös, Rundenmiete (-6 G).
public class GentrificationScenario : ScenarioBehavior
{
    public override ScenarioId Id => ScenarioId.Gentrification;

    private int marbleTilesPlaced;
    private readonly List<TextMeshPro> luxurySigns = new List<TextMeshPro>();

    public override void OnPressureChanged(float pressure, ScenarioStage currentStage)
    {
        if (ctx.level == null) return;
        int desired = Mathf.RoundToInt(Mathf.Lerp(4f, 18f, Mathf.InverseLerp(0.35f, 1f, pressure)));
        while (marbleTilesPlaced < desired)
        {
            int r = Random.Range(3, 17);
            int c = Random.Range(3, 17);
            Vector3 pos = ctx.level.BoardCellToLocal(r, c, 0f);
            Track(ProceduralPropFactory.CreateMarbleTile(ctx.propRoot, pos));
            marbleTilesPlaced++;
        }
    }

    public override void OnActivate()
    {
        if (ctx.level == null) return;

        // VIP-Samtkordeln entlang der Thekenreihe
        Track(ProceduralPropFactory.CreateVipRope(ctx.propRoot, new Vector3(-4.5f, 0f, -6.2f), 4.2f));
        Track(ProceduralPropFactory.CreateVipRope(ctx.propRoot, new Vector3(4.5f, 0f, -6.2f), 4.2f));

        // Schwebende goldene $$$-Schilder über den Marktständen
        for (int i = 0; i < ctx.level.MarketStallCount; i++)
        {
            Vector3 stallPos = ctx.level.GetMarketStallCenterLocal(i);
            TextMeshPro sign = ProceduralPropFactory.CreateWorldText(
                $"LuxurySign_{i}", ctx.propRoot, stallPos + Vector3.up * 2.15f,
                "<color=#FFD94A><b>$$$</b></color>", 3.5f, new Color(1f, 0.85f, 0.25f));
            Track(sign.gameObject);
            luxurySigns.Add(sign);
        }

        // Bestehenden Kunden VIP-Kronen aufsetzen
        foreach (EnemyMovement e in ctx.level.ActiveCustomers)
            if (e != null) DecorateVip(e);
    }

    public override void OnRoundStarted(int round)
    {
        if (stage != ScenarioStage.Active || ctx.ball == null || ctx.level == null) return;
        int paid = ctx.ball.DeductFee(6);
        if (paid > 0)
            ctx.level.ShowPopup($"Miete -{paid} G", new Color(1f, 0.80f, 0.25f), ctx.ball.transform.position + Vector3.up * 1.8f);
    }

    public override void OnCustomerSpawned(EnemyMovement customer)
    {
        if (stage == ScenarioStage.Active && customer != null)
            DecorateVip(customer);
    }

    void DecorateVip(EnemyMovement customer)
    {
        GameObject crown = ProceduralPropFactory.CreateCrown(customer.transform, 0.85f);
        customer.AttachAccessory(crown);
    }

    public override void OnUpdate(float dt)
    {
        for (int i = 0; i < luxurySigns.Count; i++)
        {
            if (luxurySigns[i] == null) continue;
            Vector3 p = luxurySigns[i].transform.localPosition;
            luxurySigns[i].transform.localPosition = new Vector3(p.x, 2.15f + Mathf.Sin(Time.time * 2.5f + i) * 0.14f, p.z);
        }
    }

    public override void FillModifiers(ScenarioModifiers mods)
    {
        if (stage != ScenarioStage.Active) return;
        mods.buyPriceMultiplier *= 1.60f;
        mods.saleRewardMultiplier *= 1.60f;
        mods.noCitizenCustomers = true;
        mods.onlyComplexProducts = true;
    }

    public override void OnDeactivate()
    {
        marbleTilesPlaced = 0;
        luxurySigns.Clear();
    }
}
