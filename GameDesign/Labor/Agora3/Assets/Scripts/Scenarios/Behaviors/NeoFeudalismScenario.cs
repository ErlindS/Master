using UnityEngine;

// 10. NEO-FEUDALISMUS
// Vorbote (Stufe 1): Hohe schwarz-goldene Obelisken wachsen an den 4 Ecken des Bretts empor.
// Ausbruch (Stufe 2): Leuchtende gold-rote Maut-Barrieren ziehen sich quer über das Feld –
// jedes Überqueren kostet 1 G; übergroße Oligarchen-Kunden mit Krone dominieren die Theke.
public class NeoFeudalismScenario : ScenarioBehavior
{
    public override ScenarioId Id => ScenarioId.NeoFeudalism;

    private static readonly Vector3[] CornerPositions =
    {
        new Vector3(-9.2f, 0f,  9.2f),
        new Vector3( 9.2f, 0f,  9.2f),
        new Vector3(-9.2f, 0f, -9.2f),
        new Vector3( 9.2f, 0f, -9.2f)
    };

    private int obelisksBuilt;
    private float tollZ = -2.0f;
    private float tollX = 2.5f;
    private bool prevAboveZ;
    private bool prevRightX;
    private bool trackingInit;
    private float tollCooldown;

    public override void OnPressureChanged(float pressure, ScenarioStage currentStage)
    {
        int desired = Mathf.RoundToInt(Mathf.Lerp(1f, 4f, Mathf.InverseLerp(0.35f, 1f, pressure)));
        while (obelisksBuilt < desired && obelisksBuilt < CornerPositions.Length)
        {
            Track(ProceduralPropFactory.CreateObelisk(ctx.propRoot, CornerPositions[obelisksBuilt]));
            obelisksBuilt++;
        }
    }

    public override void OnActivate()
    {
        while (obelisksBuilt < CornerPositions.Length)
        {
            Track(ProceduralPropFactory.CreateObelisk(ctx.propRoot, CornerPositions[obelisksBuilt]));
            obelisksBuilt++;
        }

        // Zwei leuchtende Maut-Linien quer über das Spielfeld
        Track(ProceduralPropFactory.CreateTollBeam(ctx.propRoot, new Vector3(0f, 0f, tollZ), 17.5f, true));
        Track(ProceduralPropFactory.CreateTollBeam(ctx.propRoot, new Vector3(tollX, 0f, 2f), 11.5f, false));
        trackingInit = false;
        tollCooldown = 0f;

        if (ctx.level != null)
        {
            foreach (EnemyMovement e in ctx.level.ActiveCustomers)
                if (e != null) StyleAsOligarch(e);
        }
    }

    public override void OnCustomerSpawned(EnemyMovement customer)
    {
        if (stage == ScenarioStage.Active && customer != null)
            StyleAsOligarch(customer);
    }

    void StyleAsOligarch(EnemyMovement customer)
    {
        customer.transform.localScale *= 1.25f;
        GameObject crown = ProceduralPropFactory.CreateCrown(customer.transform, 0.9f);
        customer.AttachAccessory(crown);
    }

    public override void OnUpdate(float dt)
    {
        if (stage != ScenarioStage.Active || ctx.level == null || ctx.ball == null) return;
        if (tollCooldown > 0f) tollCooldown -= dt;

        Vector3 ballLocal = ctx.level.BallLocalPos;
        bool aboveZ = ballLocal.z > tollZ;
        bool rightX = ballLocal.x > tollX;

        if (!trackingInit)
        {
            prevAboveZ = aboveZ;
            prevRightX = rightX;
            trackingInit = true;
            return;
        }

        bool crossedZ = aboveZ != prevAboveZ;
        bool crossedX = rightX != prevRightX && ballLocal.z > -4f && ballLocal.z < 8f;
        prevAboveZ = aboveZ;
        prevRightX = rightX;

        if ((crossedZ || crossedX) && tollCooldown <= 0f)
        {
            tollCooldown = 1.6f;
            int paid = ctx.ball.DeductFee(1);
            if (paid > 0)
                ctx.level.ShowPopup("-1 G MAUT", new Color(1f, 0.78f, 0.18f), ctx.ball.transform.position + Vector3.up * 1.6f);
        }
    }

    public override void FillModifiers(ScenarioModifiers mods)
    {
        if (stage != ScenarioStage.Active) return;
        mods.saleRewardMultiplier *= 1.45f;
        mods.patienceMultiplier *= 0.85f;
        mods.noCitizenCustomers = true;
    }

    public override void OnDeactivate()
    {
        obelisksBuilt = 0;
        trackingInit = false;
    }
}
