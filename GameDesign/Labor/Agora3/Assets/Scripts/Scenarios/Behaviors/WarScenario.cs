using System.Collections.Generic;
using UnityEngine;

// 4. KRIEG (Ukraine / Palästina)
// Vorbote (Stufe 1): Ferne orange Lichtblitze am Horizont & Rauch am Spielfeldrand.
// Ausbruch (Stufe 2): 1 Marktstand zerstört (Trümmer), periodische Zielkreise -> Einschlag mit
// Kamera-Wackeln -> dunkle Krater & Trümmerhaufen blockieren Wege; Einkaufspreise +50%.
public class WarScenario : ScenarioBehavior
{
    public override ScenarioId Id => ScenarioId.War;

    private readonly List<Vector2Int> craterCells = new List<Vector2Int>();
    private int destroyedStall = -1;
    private float flashTimer = 2f;
    private float strikeTimer = 4f;

    private GameObject activeReticle;
    private Vector2Int pendingCell;
    private float reticleCountdown;

    public override void OnPressureChanged(float pressure, ScenarioStage currentStage)
    {
        // Vorbote zeigt sich über periodische Horizont-Blitze in OnUpdate
    }

    public override void OnActivate()
    {
        if (ctx.level == null) return;

        // Einen Marktstand zerstören / versperren
        if (ctx.level.MarketStallCount > 0)
        {
            destroyedStall = Random.Range(0, ctx.level.MarketStallCount);
            ctx.level.SetMarketStallBlocked(destroyedStall, true, "ZERSTÖRT");
            Vector3 stallPos = ctx.level.GetMarketStallCenterLocal(destroyedStall);
            Track(ProceduralPropFactory.CreateCrater(ctx.propRoot, stallPos));
        }

        strikeTimer = 3.5f;
    }

    public override void OnUpdate(float dt)
    {
        // Ferne Blitze schon in Stufe 1!
        flashTimer -= dt;
        if (flashTimer <= 0f)
        {
            flashTimer = stage == ScenarioStage.Active ? Random.Range(3.5f, 6.5f) : Random.Range(4.5f, 8f);
            if (ctx.visuals != null)
                ctx.visuals.PulseAccentLight(new Color(1f, 0.45f, 0.12f), stage == ScenarioStage.Active ? 0.55f : 0.30f);
        }

        if (stage != ScenarioStage.Active || ctx.level == null) return;

        // Laufende Zielmarkierung vor dem Einschlag
        if (activeReticle != null)
        {
            reticleCountdown -= dt;
            float pulse = 0.85f + 0.3f * Mathf.Abs(Mathf.Sin(Time.time * 12f));
            activeReticle.transform.localScale = new Vector3(pulse, 1f, pulse);

            if (reticleCountdown <= 0f)
            {
                Object.Destroy(activeReticle);
                activeReticle = null;
                ExecuteImpact(pendingCell);
            }
            return;
        }

        // Neuen Einschlag ankündigen (max. 4 Krater gleichzeitig)
        if (craterCells.Count < 4)
        {
            strikeTimer -= dt;
            if (strikeTimer <= 0f)
            {
                strikeTimer = 13.0f;
                List<Vector2Int> free = new List<Vector2Int>();
                if (ctx.level.TryFindFreeCells(1, free))
                {
                    pendingCell = free[0];
                    Vector3 pos = ctx.level.BoardCellToLocal(pendingCell.x, pendingCell.y, 0f);
                    activeReticle = Track(ProceduralPropFactory.CreateTargetReticle(ctx.propRoot, pos));
                    reticleCountdown = 3.2f;
                }
            }
        }
    }

    void ExecuteImpact(Vector2Int cell)
    {
        if (ctx.level == null) return;
        if (ctx.visuals != null) ctx.visuals.PulseAccentLight(new Color(1f, 0.55f, 0.15f), 0.9f);
        ctx.level.TriggerCameraShake();

        Vector3 localPos = ctx.level.BoardCellToLocal(cell.x, cell.y, 0f);
        if (ctx.level.TryReserveScenarioObstacle(cell.x, cell.y))
        {
            craterCells.Add(cell);
            Track(ProceduralPropFactory.CreateCrater(ctx.propRoot, localPos));
        }
    }

    public override void FillModifiers(ScenarioModifiers mods)
    {
        if (stage != ScenarioStage.Active) return;
        mods.buyPriceMultiplier *= 1.50f;
    }

    public override void OnDeactivate()
    {
        if (ctx.level != null)
        {
            if (destroyedStall >= 0) ctx.level.SetMarketStallBlocked(destroyedStall, false);
            foreach (Vector2Int cell in craterCells) ctx.level.ReleaseScenarioObstacle(cell.x, cell.y);
        }
        destroyedStall = -1;
        craterCells.Clear();
        activeReticle = null;
    }
}
