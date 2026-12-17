using System.Collections.Generic;
using UnityEngine;

// 8. KLIMAWANDEL
// Vorbote (Stufe 1): Fabriken stoßen dunkle Rauchwölkchen aus; erste Pfützen am Rand.
// Ausbruch (Stufe 2): Überflutungs-Pfützen bremsen den Ball, glühende Hitze-Felder erscheinen,
// und in periodischen Hitzewellen überhitzt eine Produktionsmaschine vorübergehend.
public class ClimateChangeScenario : ScenarioBehavior
{
    public override ScenarioId Id => ScenarioId.ClimateChange;

    private class SmokePuff
    {
        public Transform tr;
        public float age;
        public float life;
    }

    private readonly List<Vector3> puddleCenters = new List<Vector3>();
    private readonly List<SmokePuff> smokePuffs = new List<SmokePuff>();
    private float smokeTimer;
    private float heatwaveTimer = 5f;
    private int overheatedProducer = -1;
    private float overheatDuration;
    private bool ballInPuddle;
    private int foreshadowPuddles;

    public override void OnPressureChanged(float pressure, ScenarioStage currentStage)
    {
        int desired = Mathf.RoundToInt(Mathf.Lerp(1f, 3f, Mathf.InverseLerp(0.35f, 1f, pressure)));
        while (foreshadowPuddles < desired && ctx.level != null)
        {
            List<Vector2Int> cells = new List<Vector2Int>();
            if (ctx.level.TryFindFreeCells(1, cells))
            {
                Vector3 pos = ctx.level.BoardCellToLocal(cells[0].x, cells[0].y, 0f);
                Track(ProceduralPropFactory.CreatePuddle(ctx.propRoot, pos, 1.05f));
                puddleCenters.Add(pos);
            }
            foreshadowPuddles++;
        }
    }

    public override void OnActivate()
    {
        if (ctx.level == null) return;

        // Zusätzliche Flut-Pfützen + Hitze-Felder auf dem Brett
        List<Vector2Int> free = new List<Vector2Int>();
        if (ctx.level.TryFindFreeCells(6, free))
        {
            for (int i = 0; i < free.Count; i++)
            {
                Vector3 pos = ctx.level.BoardCellToLocal(free[i].x, free[i].y, 0f);
                if (i < 3)
                {
                    Track(ProceduralPropFactory.CreatePuddle(ctx.propRoot, pos, 1.35f));
                    puddleCenters.Add(pos);
                }
                else
                {
                    Track(ProceduralPropFactory.CreateHeatPatch(ctx.propRoot, pos, 1.25f));
                }
            }
        }
        heatwaveTimer = 4.5f;
    }

    public override void OnUpdate(float dt)
    {
        // Rauchwölkchen aus den Produktionsmaschinen (sichtbar schon in Stufe 1!)
        smokeTimer -= dt;
        if (smokeTimer <= 0f && ctx.level != null && ctx.level.ProducerCount > 0)
        {
            smokeTimer = stage == ScenarioStage.Active ? 0.45f : 0.9f;
            int idx = Random.Range(0, ctx.level.ProducerCount);
            Vector3 p = ctx.level.GetProducerCenterLocal(idx) + new Vector3(Random.Range(-0.4f, 0.4f), 0.7f, Random.Range(-0.4f, 0.4f));
            bool isHot = idx == overheatedProducer;
            GameObject puff = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            puff.name = "SmokePuff";
            Object.Destroy(puff.GetComponent<Collider>());
            puff.transform.SetParent(ctx.propRoot, false);
            puff.transform.localPosition = p;
            puff.transform.localScale = Vector3.one * (isHot ? 0.38f : 0.28f);
            Color c = isHot ? new Color(1f, 0.35f, 0.12f, 0.65f) : new Color(0.24f, 0.24f, 0.26f, 0.55f);
            puff.GetComponent<Renderer>().material = ProceduralPropFactory.MakeTransparent(c, isHot ? 0.6f : 0f);
            Track(puff);
            smokePuffs.Add(new SmokePuff { tr = puff.transform, age = 0f, life = 1.6f });
        }

        for (int i = smokePuffs.Count - 1; i >= 0; i--)
        {
            SmokePuff s = smokePuffs[i];
            if (s.tr == null) { smokePuffs.RemoveAt(i); continue; }
            s.age += dt;
            if (s.age >= s.life)
            {
                Object.Destroy(s.tr.gameObject);
                smokePuffs.RemoveAt(i);
                continue;
            }
            s.tr.localPosition += new Vector3(0.15f * dt, 1.25f * dt, 0f);
            float k = 1f - s.age / s.life;
            s.tr.localScale = Vector3.one * (0.28f + (1f - k) * 0.4f) * k;
        }

        ballInPuddle = false;
        if (stage != ScenarioStage.Active || ctx.level == null) return;

        // Prüfen, ob der Ball durch eine Flut-Pfütze rollt
        Vector3 ballLocal = ctx.level.BallLocalPos;
        foreach (Vector3 c in puddleCenters)
        {
            Vector3 d = ballLocal - c;
            d.y = 0f;
            if (d.sqrMagnitude < 1.35f * 1.35f) { ballInPuddle = true; break; }
        }

        // Hitzewellen lassen abwechselnd eine Maschine kurz überhitzen
        if (overheatedProducer >= 0)
        {
            overheatDuration -= dt;
            if (overheatDuration <= 0f)
            {
                ctx.level.SetProducerBlocked(overheatedProducer, false);
                overheatedProducer = -1;
                heatwaveTimer = 7.5f;
            }
        }
        else if (ctx.level.ProducerCount > 0)
        {
            heatwaveTimer -= dt;
            if (heatwaveTimer <= 0f)
            {
                overheatedProducer = Random.Range(0, ctx.level.ProducerCount);
                ctx.level.SetProducerBlocked(overheatedProducer, true, "ÜBERHITZT!");
                overheatDuration = 5.5f;
                if (ctx.visuals != null) ctx.visuals.PulseAccentLight(new Color(1f, 0.35f, 0.1f), 0.55f);
            }
        }
    }

    public override void FillModifiers(ScenarioModifiers mods)
    {
        if (stage != ScenarioStage.Active) return;
        mods.buyPriceMultiplier *= 1.30f;
        if (ballInPuddle) mods.ballSpeedMultiplier *= 0.55f;
    }

    public override void OnDeactivate()
    {
        if (ctx.level != null && overheatedProducer >= 0)
            ctx.level.SetProducerBlocked(overheatedProducer, false);
        overheatedProducer = -1;
        puddleCenters.Clear();
        smokePuffs.Clear();
        foreshadowPuddles = 0;
        ballInPuddle = false;
    }
}
