using System.Collections.Generic;
using UnityEngine;

public enum ScenarioId
{
    None = 0,
    Overconsumption = 1,     // Überkonsum (Shein)
    Strike = 2,              // Streiks
    Infection = 3,           // Infektionen (Corona)
    War = 4,                 // Krieg (Ukraine, Palästina)
    Robbery = 5,             // Raubüberfälle (Paris, Gen Z)
    Gentrification = 6,      // Gentrifizierung
    Overregulation = 7,      // Überregulierung
    ClimateChange = 8,       // Klimawandel
    DemographicCollapse = 9, // Demografischer Kollaps
    NeoFeudalism = 10,       // Neo-Feudalismus
    AiAutomation = 11        // KI-Automation
}

public enum ScenarioStage
{
    Inactive = 0,
    Foreshadow = 1, // Beobachtbare Vorboten in der 3D-Welt (40%..99%)
    Active = 2      // Voller Ausbruch (100%)
}

public class ScenarioModifiers
{
    public float buyPriceMultiplier = 1f;
    public float saleRewardMultiplier = 1f;
    public float tipMultiplier = 1f;
    public float patienceMultiplier = 1f;
    public float spawnIntervalMultiplier = 1f;
    public int maxConcurrentCustomersDelta = 0;
    public float producerSpeedMultiplier = 1f;
    public float assembleTimeMultiplier = 1f;
    public float ballSpeedMultiplier = 1f;
    public float customerWalkSpeedMultiplier = 1f;
    public float wallSpawnChanceMultiplier = 1f;
    public int roundUpkeepCost = 0;
    public int extraBuyFee = 0;
    public bool onlyComplexProducts = false;
    public bool noCitizenCustomers = false;

    public void Reset()
    {
        buyPriceMultiplier = 1f;
        saleRewardMultiplier = 1f;
        tipMultiplier = 1f;
        patienceMultiplier = 1f;
        spawnIntervalMultiplier = 1f;
        maxConcurrentCustomersDelta = 0;
        producerSpeedMultiplier = 1f;
        assembleTimeMultiplier = 1f;
        ballSpeedMultiplier = 1f;
        customerWalkSpeedMultiplier = 1f;
        wallSpawnChanceMultiplier = 1f;
        roundUpkeepCost = 0;
        extraBuyFee = 0;
        onlyComplexProducts = false;
        noCitizenCustomers = false;
    }
}

public struct EnvironmentTheme
{
    public Color lightColor;
    public float lightIntensity;
    public Color ambientColor;
    public Color cameraBgColor;
    public Color groundTint;
    public Color wallTint;
    public Color tableTint;
    public bool useFog;
    public Color fogColor;
    public float fogDensity;

    public static EnvironmentTheme Neutral => new EnvironmentTheme
    {
        lightColor = new Color(1.00f, 0.96f, 0.90f),
        lightIntensity = 1.05f,
        ambientColor = new Color(0.45f, 0.47f, 0.52f),
        cameraBgColor = new Color(0.18f, 0.20f, 0.24f),
        groundTint = Color.white,
        wallTint = Color.white,
        tableTint = Color.white,
        useFog = false,
        fogColor = new Color(0.18f, 0.20f, 0.24f),
        fogDensity = 0f
    };

    public static EnvironmentTheme Lerp(EnvironmentTheme a, EnvironmentTheme b, float t)
    {
        return new EnvironmentTheme
        {
            lightColor = Color.Lerp(a.lightColor, b.lightColor, t),
            lightIntensity = Mathf.Lerp(a.lightIntensity, b.lightIntensity, t),
            ambientColor = Color.Lerp(a.ambientColor, b.ambientColor, t),
            cameraBgColor = Color.Lerp(a.cameraBgColor, b.cameraBgColor, t),
            groundTint = Color.Lerp(a.groundTint, b.groundTint, t),
            wallTint = Color.Lerp(a.wallTint, b.wallTint, t),
            tableTint = Color.Lerp(a.tableTint, b.tableTint, t),
            useFog = a.useFog || b.useFog,
            fogColor = Color.Lerp(a.fogColor, b.fogColor, t),
            fogDensity = Mathf.Lerp(a.fogDensity, b.fogDensity, t)
        };
    }
}

public class ScenarioMeta
{
    public ScenarioId id;
    public string title;
    public string subtitle;
    public string causeSummary;
    public string effectSummary;
    public Color accentColor;
    public EnvironmentTheme activeTheme;
}

public static class ScenarioCatalog
{
    private static readonly Dictionary<ScenarioId, ScenarioMeta> map = new Dictionary<ScenarioId, ScenarioMeta>
    {
        [ScenarioId.Overconsumption] = new ScenarioMeta
        {
            id = ScenarioId.Overconsumption,
            title = "ÜBERKONSUM",
            subtitle = "Fast-Fashion & Paketflut",
            causeSummary = "Ausgelöst durch hohe Bürger-Konsumpunkte & überfüllte Welt",
            effectSummary = "Paket- & Müllberge blockieren Wege · +30% Erlös · kürzere Geduld",
            accentColor = new Color(1.00f, 0.38f, 0.65f),
            activeTheme = new EnvironmentTheme
            {
                lightColor = new Color(1.00f, 0.88f, 0.96f),
                lightIntensity = 1.25f,
                ambientColor = new Color(0.55f, 0.42f, 0.52f),
                cameraBgColor = new Color(0.26f, 0.16f, 0.24f),
                groundTint = new Color(1.00f, 0.92f, 0.96f),
                wallTint = new Color(1.00f, 0.72f, 0.85f),
                tableTint = new Color(0.95f, 0.82f, 0.90f),
                useFog = false
            }
        },
        [ScenarioId.Strike] = new ScenarioMeta
        {
            id = ScenarioId.Strike,
            title = "STREIKS",
            subtitle = "Arbeitskampf auf dem Platz",
            causeSummary = "Ausgelöst durch Bürger-Druck & soziales Ungleichgewicht",
            effectSummary = "Demonstranten mit Schildern blockieren Stationen · +25% Einkauf",
            accentColor = new Color(0.95f, 0.26f, 0.22f),
            activeTheme = new EnvironmentTheme
            {
                lightColor = new Color(1.00f, 0.86f, 0.78f),
                lightIntensity = 0.95f,
                ambientColor = new Color(0.48f, 0.36f, 0.34f),
                cameraBgColor = new Color(0.22f, 0.15f, 0.15f),
                groundTint = new Color(0.95f, 0.90f, 0.88f),
                wallTint = new Color(0.88f, 0.72f, 0.70f),
                tableTint = new Color(0.80f, 0.72f, 0.72f),
                useFog = true,
                fogColor = new Color(0.24f, 0.16f, 0.15f),
                fogDensity = 0.012f
            }
        },
        [ScenarioId.Infection] = new ScenarioMeta
        {
            id = ScenarioId.Infection,
            title = "INFEKTIONEN",
            subtitle = "Abstand & Quarantäne",
            causeSummary = "Ausgelöst durch hohe Kundendichte & politische Maßnahmen",
            effectSummary = "Abstandskreise verlangsamen bei Kontakt · Quarantäne-Zonen",
            accentColor = new Color(0.32f, 0.92f, 0.56f),
            activeTheme = new EnvironmentTheme
            {
                lightColor = new Color(0.82f, 1.00f, 0.92f),
                lightIntensity = 1.10f,
                ambientColor = new Color(0.34f, 0.50f, 0.44f),
                cameraBgColor = new Color(0.11f, 0.20f, 0.18f),
                groundTint = new Color(0.88f, 0.98f, 0.93f),
                wallTint = new Color(0.74f, 0.92f, 0.84f),
                tableTint = new Color(0.70f, 0.86f, 0.80f),
                useFog = true,
                fogColor = new Color(0.14f, 0.26f, 0.22f),
                fogDensity = 0.014f
            }
        },
        [ScenarioId.War] = new ScenarioMeta
        {
            id = ScenarioId.War,
            title = "KRIEG",
            subtitle = "Trümmer & Versorgungsengpass",
            causeSummary = "Ausgelöst durch extreme politische Eskalation",
            effectSummary = "Einschlag-Trümmer blockieren Wege · 1 Marktstand zerstört · +50% Einkauf",
            accentColor = new Color(0.95f, 0.48f, 0.16f),
            activeTheme = new EnvironmentTheme
            {
                lightColor = new Color(1.00f, 0.66f, 0.42f),
                lightIntensity = 0.80f,
                ambientColor = new Color(0.38f, 0.26f, 0.20f),
                cameraBgColor = new Color(0.15f, 0.10f, 0.08f),
                groundTint = new Color(0.76f, 0.70f, 0.66f),
                wallTint = new Color(0.52f, 0.48f, 0.46f),
                tableTint = new Color(0.55f, 0.48f, 0.44f),
                useFog = true,
                fogColor = new Color(0.24f, 0.15f, 0.10f),
                fogDensity = 0.022f
            }
        },
        [ScenarioId.Robbery] = new ScenarioMeta
        {
            id = ScenarioId.Robbery,
            title = "RAUBÜBERFÄLLE",
            subtitle = "Plünderer auf dem Platz",
            causeSummary = "Ausgelöst durch Reichtum bei vernachlässigten Bürgern",
            effectSummary = "Plünderer stehlen Inventar & Fabriklager · Blaulicht-Alarm",
            accentColor = new Color(0.38f, 0.56f, 1.00f),
            activeTheme = new EnvironmentTheme
            {
                lightColor = new Color(0.70f, 0.76f, 0.96f),
                lightIntensity = 0.72f,
                ambientColor = new Color(0.24f, 0.26f, 0.38f),
                cameraBgColor = new Color(0.07f, 0.08f, 0.14f),
                groundTint = new Color(0.74f, 0.76f, 0.84f),
                wallTint = new Color(0.56f, 0.58f, 0.68f),
                tableTint = new Color(0.50f, 0.52f, 0.62f),
                useFog = true,
                fogColor = new Color(0.09f, 0.10f, 0.18f),
                fogDensity = 0.018f
            }
        },
        [ScenarioId.Gentrification] = new ScenarioMeta
        {
            id = ScenarioId.Gentrification,
            title = "GENTRIFIZIERUNG",
            subtitle = "Luxus-Meile & Verdrängung",
            causeSummary = "Ausgelöst durch Unternehmer- & Politik-Fokus ohne Bürger",
            effectSummary = "+60% Einkauf & Erlös · VIP-Kunden · Rundenmiete (-6 G)",
            accentColor = new Color(0.95f, 0.78f, 0.30f),
            activeTheme = new EnvironmentTheme
            {
                lightColor = new Color(1.00f, 0.96f, 0.84f),
                lightIntensity = 1.22f,
                ambientColor = new Color(0.56f, 0.52f, 0.44f),
                cameraBgColor = new Color(0.22f, 0.20f, 0.16f),
                groundTint = new Color(1.05f, 1.02f, 0.94f),
                wallTint = new Color(1.00f, 0.92f, 0.72f),
                tableTint = new Color(0.95f, 0.90f, 0.78f),
                useFog = false
            }
        },
        [ScenarioId.Overregulation] = new ScenarioMeta
        {
            id = ScenarioId.Overregulation,
            title = "ÜBERREGULIERUNG",
            subtitle = "Schranken & Bürokratie",
            causeSummary = "Ausgelöst durch starke Politiker-Dominanz",
            effectSummary = "Schranken erfordern kurze Prüfung · +45% Bauzeit · +1 G Gebühr",
            accentColor = new Color(0.32f, 0.66f, 0.98f),
            activeTheme = new EnvironmentTheme
            {
                lightColor = new Color(0.86f, 0.93f, 1.00f),
                lightIntensity = 1.08f,
                ambientColor = new Color(0.38f, 0.44f, 0.54f),
                cameraBgColor = new Color(0.13f, 0.16f, 0.22f),
                groundTint = new Color(0.88f, 0.92f, 0.98f),
                wallTint = new Color(0.74f, 0.80f, 0.90f),
                tableTint = new Color(0.78f, 0.84f, 0.92f),
                useFog = false
            }
        },
        [ScenarioId.ClimateChange] = new ScenarioMeta
        {
            id = ScenarioId.ClimateChange,
            title = "KLIMAWANDEL",
            subtitle = "Hitze & Starkregen",
            causeSummary = "Ausgelöst durch dauerhaft hohe Industrie- & Konsumlast",
            effectSummary = "Flut-Pfützen bremsen · Maschinen überhitzen · +30% Rohstoffpreise",
            accentColor = new Color(0.98f, 0.62f, 0.18f),
            activeTheme = new EnvironmentTheme
            {
                lightColor = new Color(1.00f, 0.76f, 0.46f),
                lightIntensity = 1.24f,
                ambientColor = new Color(0.54f, 0.38f, 0.24f),
                cameraBgColor = new Color(0.26f, 0.16f, 0.09f),
                groundTint = new Color(1.00f, 0.86f, 0.68f),
                wallTint = new Color(0.92f, 0.74f, 0.56f),
                tableTint = new Color(0.86f, 0.70f, 0.52f),
                useFog = true,
                fogColor = new Color(0.34f, 0.22f, 0.12f),
                fogDensity = 0.018f
            }
        },
        [ScenarioId.DemographicCollapse] = new ScenarioMeta
        {
            id = ScenarioId.DemographicCollapse,
            title = "DEMOGRAFISCHER KOLLAPS",
            subtitle = "Leere Plätze & Fachkräftemangel",
            causeSummary = "Ausgelöst durch dauerhaften Mangel an Bürger-Punkten",
            effectSummary = "Halbierte Theke · -35% Maschinentempo · langsamere Kunden (+40% Geduld)",
            accentColor = new Color(0.66f, 0.70f, 0.76f),
            activeTheme = new EnvironmentTheme
            {
                lightColor = new Color(0.84f, 0.86f, 0.90f),
                lightIntensity = 0.78f,
                ambientColor = new Color(0.34f, 0.36f, 0.40f),
                cameraBgColor = new Color(0.14f, 0.15f, 0.17f),
                groundTint = new Color(0.76f, 0.77f, 0.80f),
                wallTint = new Color(0.68f, 0.70f, 0.72f),
                tableTint = new Color(0.66f, 0.68f, 0.70f),
                useFog = true,
                fogColor = new Color(0.18f, 0.19f, 0.22f),
                fogDensity = 0.016f
            }
        },
        [ScenarioId.NeoFeudalism] = new ScenarioMeta
        {
            id = ScenarioId.NeoFeudalism,
            title = "NEO-FEUDALISMUS",
            subtitle = "Zoll-Grenzen & Oligarchen",
            causeSummary = "Ausgelöst durch extreme Unternehmer- & Politik-Macht",
            effectSummary = "Maut-Barrieren kosten 1 G beim Queren · Oligarchen-Kunden (+45% Erlös)",
            accentColor = new Color(0.86f, 0.64f, 0.20f),
            activeTheme = new EnvironmentTheme
            {
                lightColor = new Color(0.95f, 0.80f, 0.50f),
                lightIntensity = 0.76f,
                ambientColor = new Color(0.24f, 0.20f, 0.18f),
                cameraBgColor = new Color(0.08f, 0.06f, 0.08f),
                groundTint = new Color(0.66f, 0.62f, 0.56f),
                wallTint = new Color(0.50f, 0.42f, 0.30f),
                tableTint = new Color(0.36f, 0.32f, 0.28f),
                useFog = true,
                fogColor = new Color(0.10f, 0.08f, 0.08f),
                fogDensity = 0.020f
            }
        },
        [ScenarioId.AiAutomation] = new ScenarioMeta
        {
            id = ScenarioId.AiAutomation,
            title = "KI-AUTOMATION",
            subtitle = "Drohnen & Cyber-Grid",
            causeSummary = "Ausgelöst durch starke Unternehmer-Dominanz",
            effectSummary = "+60% Maschinentempo · KI-Drohnen greifen Teile ab · komplexe Aufträge",
            accentColor = new Color(0.16f, 0.90f, 1.00f),
            activeTheme = new EnvironmentTheme
            {
                lightColor = new Color(0.72f, 0.96f, 1.00f),
                lightIntensity = 1.02f,
                ambientColor = new Color(0.20f, 0.36f, 0.44f),
                cameraBgColor = new Color(0.05f, 0.10f, 0.14f),
                groundTint = new Color(0.62f, 0.78f, 0.86f),
                wallTint = new Color(0.46f, 0.72f, 0.84f),
                tableTint = new Color(0.38f, 0.56f, 0.66f),
                useFog = true,
                fogColor = new Color(0.06f, 0.14f, 0.18f),
                fogDensity = 0.015f
            }
        }
    };

    public static ScenarioMeta Get(ScenarioId id)
    {
        return map.TryGetValue(id, out ScenarioMeta meta) ? meta : null;
    }

    public static IEnumerable<ScenarioMeta> All => map.Values;
}
