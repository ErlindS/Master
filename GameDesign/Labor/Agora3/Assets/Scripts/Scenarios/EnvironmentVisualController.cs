using UnityEngine;

// Steuert sanfte Übergänge der visuellen Umwelt (Licht, Nebel, Kamera,
// Boden, Tisch und Mauern) sowie Szenario-Akzente (Blaulicht, Kriegsblitze).
public class EnvironmentVisualController : MonoBehaviour
{
    public float transitionSpeed = 1.6f;

    private Light mainLight;
    private Camera mainCam;
    private Renderer groundRenderer;
    private Renderer tableRenderer;
    private Material groundMatInstance;
    private Material tableMatInstance;
    private Color baseGroundColor = Color.white;
    private Color baseTableColor = Color.white;
    private Color baseWallColor = Color.white;

    private EnvironmentTheme currentTheme;
    private EnvironmentTheme targetTheme;
    private bool initialized;

    // Optionaler Licht-Akzent (z. B. Blaulicht bei Raubüberfällen oder Blitz bei Krieg)
    private Color flashColor;
    private float flashStrength;

    public Color CurrentWallTint => currentTheme.wallTint;

    public void Init(Transform ground)
    {
        if (initialized) return;
        initialized = true;

        Light[] lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
        foreach (Light l in lights)
        {
            if (l.type == LightType.Directional) { mainLight = l; break; }
        }
        mainCam = Camera.main;

        if (ground != null)
        {
            groundRenderer = ground.GetComponent<Renderer>();
            if (groundRenderer != null && groundRenderer.sharedMaterial != null)
            {
                groundMatInstance = new Material(groundRenderer.sharedMaterial);
                baseGroundColor = ReadColor(groundMatInstance, Color.white);
                groundRenderer.material = groundMatInstance;
            }
        }

        GameObject table = GameObject.Find("TableTop");
        if (table != null)
        {
            tableRenderer = table.GetComponent<Renderer>();
            if (tableRenderer != null && tableRenderer.sharedMaterial != null)
            {
                tableMatInstance = new Material(tableRenderer.sharedMaterial);
                baseTableColor = ReadColor(tableMatInstance, Color.white);
                tableRenderer.material = tableMatInstance;
            }
        }

        LevelManager lvl = GetComponent<LevelManager>();
        if (lvl != null && lvl.wallMaterial != null)
            baseWallColor = ReadColor(lvl.wallMaterial, Color.gray);

        currentTheme = EnvironmentTheme.Neutral;
        if (mainLight != null)
        {
            currentTheme.lightColor = mainLight.color;
            currentTheme.lightIntensity = mainLight.intensity;
        }
        if (mainCam != null) currentTheme.cameraBgColor = mainCam.backgroundColor;
        currentTheme.ambientColor = RenderSettings.ambientLight;
        targetTheme = currentTheme;
    }

    public void SetTargetTheme(EnvironmentTheme theme)
    {
        targetTheme = theme;
    }

    public void SetNeutral()
    {
        targetTheme = EnvironmentTheme.Neutral;
    }

    public void PulseAccentLight(Color color, float strength)
    {
        flashColor = color;
        flashStrength = Mathf.Clamp01(strength);
    }

    void Update()
    {
        if (!initialized) return;

        float t = Mathf.Clamp01(Time.deltaTime * transitionSpeed);
        currentTheme = EnvironmentTheme.Lerp(currentTheme, targetTheme, t);

        if (flashStrength > 0.001f)
            flashStrength = Mathf.MoveTowards(flashStrength, 0f, Time.deltaTime * 2.5f);

        ApplyCurrent();
    }

    void ApplyCurrent()
    {
        if (mainLight != null)
        {
            mainLight.color = Color.Lerp(currentTheme.lightColor, flashColor, flashStrength * 0.65f);
            mainLight.intensity = currentTheme.lightIntensity + flashStrength * 0.4f;
        }

        RenderSettings.ambientLight = Color.Lerp(currentTheme.ambientColor, flashColor * 0.6f, flashStrength * 0.4f);
        RenderSettings.fog = currentTheme.fogDensity > 0.0005f;
        if (RenderSettings.fog)
        {
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = currentTheme.fogColor;
            RenderSettings.fogDensity = currentTheme.fogDensity;
        }

        if (mainCam != null)
            mainCam.backgroundColor = Color.Lerp(currentTheme.cameraBgColor, flashColor * 0.4f, flashStrength * 0.35f);

        if (groundMatInstance != null)
            WriteColor(groundMatInstance, baseGroundColor * currentTheme.groundTint);

        if (tableMatInstance != null)
            WriteColor(tableMatInstance, baseTableColor * currentTheme.tableTint);
    }

    public void TintWallRenderer(Renderer r)
    {
        if (r == null) return;
        Color target = baseWallColor * currentTheme.wallTint;
        Material m = r.material;
        WriteColor(m, target);
    }

    static Color ReadColor(Material m, Color fallback)
    {
        if (m.HasProperty("_BaseColor")) return m.GetColor("_BaseColor");
        if (m.HasProperty("_Color")) return m.color;
        return fallback;
    }

    static void WriteColor(Material m, Color c)
    {
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Color")) m.color = c;
    }
}
