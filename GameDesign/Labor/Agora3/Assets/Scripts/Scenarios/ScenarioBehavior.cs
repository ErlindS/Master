using System.Collections.Generic;
using UnityEngine;

public class ScenarioContext
{
    public LevelManager level;
    public BallGameLogic ball;
    public ScenarioManager manager;
    public EnvironmentVisualController visuals;
    public Transform propRoot;
}

// Basisklasse für alle 11 individuellen Szenarien.
// Jedes Szenario besitzt eigene beobachtbare Vorboten (Stufe 1)
// und eine eigene 3D-Umwelt + Mechanik im Ausbruch (Stufe 2).
public abstract class ScenarioBehavior
{
    public abstract ScenarioId Id { get; }

    protected ScenarioContext ctx;
    protected ScenarioStage stage = ScenarioStage.Inactive;
    protected float pressure01;
    protected readonly List<GameObject> trackedProps = new List<GameObject>();

    public void Init(ScenarioContext context)
    {
        ctx = context;
    }

    public void SetStage(ScenarioStage newStage, float pressure)
    {
        pressure01 = Mathf.Clamp01(pressure);
        if (newStage == stage)
        {
            if (stage != ScenarioStage.Inactive)
                OnPressureChanged(pressure01, stage);
            return;
        }

        ScenarioStage prev = stage;
        stage = newStage;

        if (newStage == ScenarioStage.Inactive)
        {
            OnDeactivate();
            CleanupTrackedProps();
            return;
        }

        if (newStage == ScenarioStage.Foreshadow)
        {
            if (prev == ScenarioStage.Active)
            {
                OnDeactivate();
                CleanupTrackedProps();
            }
            OnPressureChanged(pressure01, stage);
            return;
        }

        if (newStage == ScenarioStage.Active)
        {
            OnPressureChanged(1f, ScenarioStage.Foreshadow);
            OnActivate();
        }
    }

    public virtual void OnPressureChanged(float pressure, ScenarioStage currentStage) { }
    public virtual void OnActivate() { }
    public virtual void OnUpdate(float dt) { }
    public virtual void OnCustomerServed(EnemyMovement customer, Vector3 worldPos) { }
    public virtual void OnCustomerSpawned(EnemyMovement customer) { }
    public virtual void OnPartBought(TradeCatalog.Part part, Vector3 worldPos) { }
    public virtual void OnRoundStarted(int round) { }
    public virtual void FillModifiers(ScenarioModifiers mods) { }
    public virtual void OnDeactivate() { }

    protected GameObject Track(GameObject go)
    {
        if (go != null) trackedProps.Add(go);
        return go;
    }

    protected void CleanupTrackedProps()
    {
        for (int i = trackedProps.Count - 1; i >= 0; i--)
        {
            if (trackedProps[i] != null) Object.Destroy(trackedProps[i]);
        }
        trackedProps.Clear();
    }
}
