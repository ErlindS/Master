using System.Collections.Generic;
using UnityEngine;
using TMPro;

// 1. ÜBERKONSUM (Shein)
// Vorbote (Stufe 1): Bei jedem Verkauf/Kauf fliegen bunte Pakete in die Welt und häufen sich sichtbar an.
// Ausbruch (Stufe 2): Die überfüllte Welt kippt – gestapelte Paket-/Müllberge blockieren Wege,
// blinkende SALE/-90%-Schilder erscheinen über dem Markt, ständig landen neue Pakete.
public class OverconsumptionScenario : ScenarioBehavior
{
    public override ScenarioId Id => ScenarioId.Overconsumption;

    private static readonly Color[] Palette =
    {
        new Color(0.98f, 0.30f, 0.62f),
        new Color(0.95f, 0.72f, 0.25f),
        new Color(0.28f, 0.85f, 0.92f),
        new Color(0.76f, 0.52f, 0.30f),
        new Color(0.88f, 0.42f, 0.96f)
    };

    private readonly List<GameObject> looseParcels = new List<GameObject>();
    private readonly List<Vector2Int> obstacleCells = new List<Vector2Int>();
    private readonly List<TextMeshPro> saleSigns = new List<TextMeshPro>();
    private float tossTimer;

    public override void OnPressureChanged(float pressure, ScenarioStage currentStage)
    {
        int desiredLoose = Mathf.RoundToInt(Mathf.Lerp(4f, 22f, Mathf.InverseLerp(0.35f, 1f, pressure)));
        while (looseParcels.Count < desiredLoose)
            SpawnLooseParcelNearEdge();
    }

    public override void OnActivate()
    {
        // Echte Paket-/Müllberge als Hindernisse auf freien Zellen stapeln
        List<Vector2Int> free = new List<Vector2Int>();
        if (ctx.level != null && ctx.level.TryFindFreeCells(6, free))
        {
            int placed = 0;
            foreach (Vector2Int cell in free)
            {
                if (placed >= 4) break;
                if (!ctx.level.TryReserveScenarioObstacle(cell.x, cell.y)) continue;
                obstacleCells.Add(cell);
                Vector3 localPos = ctx.level.BoardCellToLocal(cell.x, cell.y, 0f);
                Track(ProceduralPropFactory.CreateTrashPile(ctx.propRoot, localPos, Palette));
                placed++;
            }
        }

        // Grelle blinkende SALE-Schilder über den Marktständen
        if (ctx.level != null)
        {
            string[] slogans = { "SALE -90%", "FAST!", "NEU! 1 G", "MEGA DEAL" };
            for (int i = 0; i < ctx.level.MarketStallCount; i++)
            {
                Vector3 stallPos = ctx.level.GetMarketStallCenterLocal(i);
                TextMeshPro sign = ProceduralPropFactory.CreateWorldText(
                    $"SaleSign_{i}", ctx.propRoot, stallPos + Vector3.up * 2.15f,
                    $"<b>{slogans[i % slogans.Length]}</b>", 3.2f, Palette[i % Palette.Length]);
                Track(sign.gameObject);
                saleSigns.Add(sign);
            }
        }
        tossTimer = 1.8f;
    }

    public override void OnCustomerServed(EnemyMovement customer, Vector3 worldPos)
    {
        if (stage == ScenarioStage.Inactive) return;
        SpawnLooseParcelAt(worldPos - ctx.propRoot.position + new Vector3(Random.Range(-1.4f, 1.4f), 0f, Random.Range(-1.4f, 1.4f)));
    }

    public override void OnPartBought(TradeCatalog.Part part, Vector3 worldPos)
    {
        if (stage == ScenarioStage.Inactive) return;
        SpawnLooseParcelAt(worldPos - ctx.propRoot.position + new Vector3(Random.Range(-1.2f, 1.2f), 0f, Random.Range(-1.2f, 1.2f)));
    }

    public override void OnUpdate(float dt)
    {
        if (stage != ScenarioStage.Active) return;

        // Blinkende SALE-Schilder
        for (int i = 0; i < saleSigns.Count; i++)
        {
            if (saleSigns[i] == null) continue;
            float pulse = 0.85f + 0.25f * Mathf.Sin(Time.time * 7f + i * 1.4f);
            saleSigns[i].transform.localScale = Vector3.one * pulse;
        }

        // Kontinuierlich neue Pakete in die Welt werfen
        tossTimer -= dt;
        if (tossTimer <= 0f)
        {
            tossTimer = 4.5f;
            if (looseParcels.Count < 42) SpawnLooseParcelNearEdge();
        }
    }

    public override void FillModifiers(ScenarioModifiers mods)
    {
        if (stage != ScenarioStage.Active) return;
        mods.saleRewardMultiplier *= 1.30f;
        mods.patienceMultiplier *= 0.78f;
        mods.maxConcurrentCustomersDelta += 1;
        mods.wallSpawnChanceMultiplier *= 1.60f;
    }

    public override void OnDeactivate()
    {
        if (ctx.level != null)
        {
            foreach (Vector2Int cell in obstacleCells)
                ctx.level.ReleaseScenarioObstacle(cell.x, cell.y);
        }
        obstacleCells.Clear();
        looseParcels.Clear();
        saleSigns.Clear();
    }

    void SpawnLooseParcelNearEdge()
    {
        // Rund um den Rand des Bretts und auf freien Bodenflecken verstreuen
        bool onOuterRim = Random.value < 0.55f;
        Vector3 pos;
        if (onOuterRim)
        {
            int side = Random.Range(0, 4);
            float span = Random.Range(-10.5f, 10.5f);
            float rim = Random.Range(10.6f, 12.6f);
            pos = side switch
            {
                0 => new Vector3(span, -0.95f, rim),
                1 => new Vector3(span, -0.95f, -rim),
                2 => new Vector3(rim, -0.95f, span),
                _ => new Vector3(-rim, -0.95f, span)
            };
        }
        else
        {
            pos = new Vector3(Random.Range(-8.5f, 8.5f), 0f, Random.Range(-8.5f, 8.5f));
        }
        SpawnLooseParcelAt(pos);
    }

    void SpawnLooseParcelAt(Vector3 localPos)
    {
        Color c = Palette[Random.Range(0, Palette.Length)];
        GameObject parcel = Track(ProceduralPropFactory.CreateParcel(ctx.propRoot, localPos, c, Random.Range(0.75f, 1.25f)));
        looseParcels.Add(parcel);
    }
}
