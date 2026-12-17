using System.Collections.Generic;
using UnityEngine;

// 5. RAUBÜBERFÄLLE (Paris / Gen Z)
// Vorbote (Stufe 1): Dunkle vermummte Gestalten schleichen außerhalb des Bretts an den Eingängen herum.
// Ausbruch (Stufe 2): Schnelle Plünderer stürmen aufs Feld, stehlen bei Kontakt ein Item aus dem
// Inventar oder leeren Fabriklager und fliehen mit sichtbarer Beute; rot-blaues Polizeilicht blitzt.
public class RobberyScenario : ScenarioBehavior
{
    public override ScenarioId Id => ScenarioId.Robbery;

    private class Raider
    {
        public Transform tr;
        public GameObject lootVisual;
        public Vector3 targetLocal;
        public Vector3 exitLocal;
        public bool fleeing;
        public bool targetBall;
        public float speed;
    }

    private readonly List<Transform> lurkers = new List<Transform>();
    private readonly List<Raider> raiders = new List<Raider>();
    private float spawnTimer;
    private float strobeTimer;
    private bool strobeBlue;

    public override void OnPressureChanged(float pressure, ScenarioStage currentStage)
    {
        int desired = Mathf.RoundToInt(Mathf.Lerp(2f, 5f, Mathf.InverseLerp(0.35f, 1f, pressure)));
        while (lurkers.Count < desired)
        {
            int idx = lurkers.Count;
            float x = -7f + idx * 3.5f;
            GameObject go = Track(ProceduralPropFactory.CreateRaiderVisual(
                ctx.propRoot, new Vector3(x, -0.95f, -11.4f), out _));
            lurkers.Add(go.transform);
        }
    }

    public override void OnActivate()
    {
        spawnTimer = 1.5f;
        strobeTimer = 0.4f;
    }

    public override void OnUpdate(float dt)
    {
        // Späher am Rand laufen nervös hin und her
        for (int i = 0; i < lurkers.Count; i++)
        {
            Transform t = lurkers[i];
            if (t == null) continue;
            float baseX = -7f + i * 3.5f;
            t.localPosition = new Vector3(baseX + Mathf.Sin(Time.time * 1.8f + i * 1.3f) * 1.2f, -0.95f, -11.4f);
        }

        if (stage != ScenarioStage.Active || ctx.level == null) return;

        // Rot-blaues Polizeilicht am Rand
        strobeTimer -= dt;
        if (strobeTimer <= 0f)
        {
            strobeTimer = 0.65f;
            strobeBlue = !strobeBlue;
            if (ctx.visuals != null)
                ctx.visuals.PulseAccentLight(strobeBlue ? new Color(0.15f, 0.40f, 1f) : new Color(1f, 0.15f, 0.18f), 0.38f);
        }

        // Plünderer spawnen
        spawnTimer -= dt;
        if (spawnTimer <= 0f && raiders.Count < 2)
        {
            spawnTimer = 10.5f;
            SpawnRaider();
        }

        // Plünderer bewegen
        Vector3 ballLocal = ctx.level.BallLocalPos;
        for (int i = raiders.Count - 1; i >= 0; i--)
        {
            Raider r = raiders[i];
            if (r.tr == null) { raiders.RemoveAt(i); continue; }

            Vector3 goal = r.fleeing ? r.exitLocal : (r.targetBall ? ballLocal : r.targetLocal);
            Vector3 toGoal = goal - r.tr.localPosition;
            toGoal.y = 0f;

            if (toGoal.sqrMagnitude > 0.04f)
            {
                Vector3 dir = toGoal.normalized;
                r.tr.localPosition += dir * r.speed * dt;
                r.tr.localRotation = Quaternion.LookRotation(dir, Vector3.up);
            }

            if (r.fleeing)
            {
                if (toGoal.sqrMagnitude < 0.35f)
                {
                    Object.Destroy(r.tr.gameObject);
                    raiders.RemoveAt(i);
                }
                continue;
            }

            // Kontakt mit dem Ball -> Item stehlen!
            Vector3 toBall = ballLocal - r.tr.localPosition;
            toBall.y = 0f;
            if (toBall.sqrMagnitude < 1.15f * 1.15f)
            {
                if (ctx.ball != null && ctx.ball.TryStealRandomItem(out string stolen))
                {
                    ctx.level.ShowPopup($"GEKLAUT: {stolen}!", new Color(1f, 0.3f, 0.3f), ctx.ball.transform.position + Vector3.up * 1.6f);
                    r.fleeing = true;
                    if (r.lootVisual != null) r.lootVisual.SetActive(true);
                }
                else
                {
                    // Nichts im Inventar -> weiter zur Fabrik
                    r.targetBall = false;
                }
                continue;
            }

            // Ziel Fabrik erreicht -> Ware klauen & fliehen
            if (!r.targetBall && toGoal.sqrMagnitude < 0.7f)
            {
                if (ctx.level.TryTakeFromAnyProducer(out string partName, out Vector3 pPos))
                {
                    ctx.level.ShowPopup($"Plünderer stiehlt {partName}!", new Color(1f, 0.35f, 0.3f), ctx.propRoot.position + pPos + Vector3.up * 1.5f);
                    if (r.lootVisual != null) r.lootVisual.SetActive(true);
                }
                r.fleeing = true;
            }
        }
    }

    void SpawnRaider()
    {
        Vector3 entry = ctx.level.EntryCount > 0
            ? ctx.level.GetEntryCellLocal(Random.Range(0, ctx.level.EntryCount))
            : new Vector3(-8f, 0f, -8f);

        GameObject go = Track(ProceduralPropFactory.CreateRaiderVisual(ctx.propRoot, entry, out GameObject loot));
        bool chaseBall = ctx.ball != null && ctx.ball.Inventory.Count > 0 && Random.value < 0.6f;
        Vector3 prodTarget = ctx.level.ProducerCount > 0
            ? ctx.level.GetProducerCenterLocal(Random.Range(0, ctx.level.ProducerCount))
            : Vector3.zero;

        raiders.Add(new Raider
        {
            tr = go.transform,
            lootVisual = loot,
            targetLocal = prodTarget,
            exitLocal = entry,
            fleeing = false,
            targetBall = chaseBall,
            speed = 4.6f
        });
    }

    public override void OnDeactivate()
    {
        lurkers.Clear();
        raiders.Clear();
    }
}
