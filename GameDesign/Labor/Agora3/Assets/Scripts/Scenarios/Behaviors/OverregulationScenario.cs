using System.Collections.Generic;
using UnityEngine;
using TMPro;

// 7. ÜBERREGULIERUNG
// Vorbote (Stufe 1): Erste §-Schilder tauchen am Kombinierer und an Wegen auf.
// Ausbruch (Stufe 2): Animierte rot-weiße Bürokratie-Schranken auf Hauptwegen verlangen kurze
// Prüfung (Ball wird gebremst, während der Schlagbaum sich hebt); längere Bauzeit + 1 G Gebühr.
public class OverregulationScenario : ScenarioBehavior
{
    public override ScenarioId Id => ScenarioId.Overregulation;

    private class Gate
    {
        public Vector3 localPos;
        public Transform armPivot;
        public TextMeshPro label;
        public float openProgress; // 0 = zu, 1 = offen
    }

    private readonly List<Gate> gates = new List<Gate>();
    private readonly List<Transform> floatingParagraphs = new List<Transform>();
    private bool ballAtClosedGate;

    public override void OnPressureChanged(float pressure, ScenarioStage currentStage)
    {
        int desired = Mathf.RoundToInt(Mathf.Lerp(1f, 4f, Mathf.InverseLerp(0.35f, 1f, pressure)));
        while (floatingParagraphs.Count < desired && ctx.level != null)
        {
            int i = floatingParagraphs.Count;
            float angle = i * 90f;
            Vector3 off = Quaternion.Euler(0f, angle, 0f) * Vector3.forward * 1.9f;
            TextMeshPro tmp = ProceduralPropFactory.CreateWorldText(
                $"Paragraph_{i}", ctx.propRoot, ctx.level.MachineCenterLocal + off + Vector3.up * 1.6f,
                "<b>§</b>", 4.5f, new Color(0.45f, 0.78f, 1f));
            Track(tmp.gameObject);
            floatingParagraphs.Add(tmp.transform);
        }
    }

    public override void OnActivate()
    {
        if (ctx.level == null) return;

        // 3 Bürokratie-Schranken auf strategischen freien Zellen aufbauen
        Vector2Int[] preferred =
        {
            new Vector2Int(6, 7),
            new Vector2Int(10, 10),
            new Vector2Int(14, 7)
        };

        for (int i = 0; i < preferred.Length; i++)
        {
            Vector2Int cell = preferred[i];
            Vector3 localPos = ctx.level.BoardCellToLocal(cell.x, cell.y, 0f);
            bool horiz = i % 2 == 0;
            Track(ProceduralPropFactory.CreateBarrierGate(ctx.propRoot, localPos, horiz, out Transform arm, out TextMeshPro lbl));
            gates.Add(new Gate
            {
                localPos = localPos,
                armPivot = arm,
                label = lbl,
                openProgress = 0f
            });
        }
    }

    public override void OnUpdate(float dt)
    {
        // Schwebende §-Symbole kreisen um den Kombinierer
        if (ctx.level != null)
        {
            Vector3 center = ctx.level.MachineCenterLocal;
            for (int i = 0; i < floatingParagraphs.Count; i++)
            {
                Transform t = floatingParagraphs[i];
                if (t == null) continue;
                float a = Time.time * 45f + i * (360f / Mathf.Max(1, floatingParagraphs.Count));
                Vector3 off = Quaternion.Euler(0f, a, 0f) * Vector3.forward * 2.0f;
                t.localPosition = center + off + Vector3.up * (1.6f + Mathf.Sin(Time.time * 3f + i) * 0.2f);
            }
        }

        ballAtClosedGate = false;
        if (stage != ScenarioStage.Active || ctx.level == null) return;

        Vector3 ballLocal = ctx.level.BallLocalPos;
        foreach (Gate g in gates)
        {
            Vector3 diff = ballLocal - g.localPos;
            diff.y = 0f;
            bool near = diff.sqrMagnitude < 2.25f; // Radius 1.5

            if (near)
            {
                g.openProgress = Mathf.MoveTowards(g.openProgress, 1f, dt * 0.95f);
                if (g.openProgress < 0.85f) ballAtClosedGate = true;
            }
            else
            {
                g.openProgress = Mathf.MoveTowards(g.openProgress, 0f, dt * 0.7f);
            }

            if (g.armPivot != null)
                g.armPivot.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(0f, 75f, g.openProgress));

            if (g.label != null)
            {
                if (near && g.openProgress < 0.85f)
                    g.label.text = $"<color=#FFD94A>PRÜFUNG {Mathf.RoundToInt(g.openProgress * 100f)}%</color>";
                else if (g.openProgress >= 0.85f)
                    g.label.text = "<color=#55EE77>FREI</color>";
                else
                    g.label.text = "<b>§</b>";
            }
        }
    }

    public override void FillModifiers(ScenarioModifiers mods)
    {
        if (stage != ScenarioStage.Active) return;
        mods.assembleTimeMultiplier *= 1.45f;
        mods.extraBuyFee += 1;
        if (ballAtClosedGate) mods.ballSpeedMultiplier *= 0.28f;
    }

    public override void OnDeactivate()
    {
        gates.Clear();
        floatingParagraphs.Clear();
        ballAtClosedGate = false;
    }
}
