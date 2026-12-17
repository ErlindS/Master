using System.Collections.Generic;
using UnityEngine;
using TMPro;

// Erzeugt leichte, prozedurale 3D-Props für die 11 Szenarien
// im minimalistischen Geometric-Look von Agora3.
public static class ProceduralPropFactory
{
    private static Material sharedBaseLit;
    private static readonly Dictionary<string, Texture2D> splitCircleCache = new Dictionary<string, Texture2D>();

    static Material BaseLit()
    {
        if (sharedBaseLit == null)
        {
            GameObject tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            sharedBaseLit = tmp.GetComponent<Renderer>().sharedMaterial;
            Object.Destroy(tmp);
        }
        return sharedBaseLit;
    }

    public static Material MakeMaterial(Color color, float emission = 0f, float metallic = 0f, float smoothness = 0.35f)
    {
        Material m = new Material(BaseLit());
        m.color = color;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
        if (emission > 0f && m.HasProperty("_EmissionColor"))
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", color * emission);
        }
        return m;
    }

    public static Material MakeUnlit(Color color)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Unlit/Color");
        Material m = shader != null ? new Material(shader) : new Material(BaseLit());
        m.color = color;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
        return m;
    }

    public static Material MakeTransparent(Color color, float emission = 0f)
    {
        Material m = MakeMaterial(color, emission, 0f, 0.7f);
        if (m.HasProperty("_Surface"))
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = 3000;
        }
        return m;
    }

    static GameObject Primitive(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        Object.Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().material = mat;
        return go;
    }

    public static TextMeshPro CreateWorldText(string name, Transform parent, Vector3 localPos, string text, float fontSize, Color color)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        TextMeshPro tmp = go.AddComponent<TextMeshPro>();
        tmp.rectTransform.sizeDelta = new Vector2(4f, 1.5f);
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.fontSize = fontSize;
        tmp.color = color;
        tmp.richText = true;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.text = text;
        go.AddComponent<FaceCamera>();
        return tmp;
    }

    // 1. Überkonsum: Einzelnes Paket mit Klebeband
    public static GameObject CreateParcel(Transform parent, Vector3 localPos, Color boxColor, float scale = 1f)
    {
        GameObject root = new GameObject("TrashParcel");
        root.transform.SetParent(parent, false);
        root.transform.localPosition = localPos;
        root.transform.localRotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

        Vector3 s = new Vector3(Random.Range(0.28f, 0.45f), Random.Range(0.18f, 0.34f), Random.Range(0.26f, 0.42f)) * scale;
        Primitive(PrimitiveType.Cube, "Box", root.transform, Vector3.up * (s.y * 0.5f), s, MakeMaterial(boxColor, 0.1f));
        Primitive(PrimitiveType.Cube, "Tape", root.transform, Vector3.up * (s.y + 0.008f),
            new Vector3(s.x * 1.02f, 0.015f, s.z * 0.22f), MakeMaterial(new Color(0.95f, 0.88f, 0.65f)));
        return root;
    }

    // 1b. Überkonsum: Gestapelter Müll-/Paketberg
    public static GameObject CreateTrashPile(Transform parent, Vector3 localPos, Color[] palette)
    {
        GameObject root = new GameObject("TrashPile");
        root.transform.SetParent(parent, false);
        root.transform.localPosition = localPos;

        int layers = Random.Range(4, 7);
        for (int i = 0; i < layers; i++)
        {
            Color c = palette[Random.Range(0, palette.Length)];
            float y = i * 0.22f;
            Vector3 offset = new Vector3(Random.Range(-0.22f, 0.22f), y, Random.Range(-0.22f, 0.22f));
            GameObject p = CreateParcel(root.transform, offset, c, Random.Range(0.85f, 1.25f));
            p.transform.localRotation = Quaternion.Euler(Random.Range(-14f, 14f), Random.Range(0f, 360f), Random.Range(-14f, 14f));
        }
        return root;
    }

    // 2. Streik: Demonstrant (rote Kugel + wippendes Protestschild)
    public static GameObject CreateProtester(Transform parent, Vector3 localPos, string slogan, out Transform signPivot)
    {
        GameObject root = new GameObject("Protester");
        root.transform.SetParent(parent, false);
        root.transform.localPosition = localPos;

        Color red = new Color(0.92f, 0.22f, 0.22f);
        Primitive(PrimitiveType.Sphere, "Body", root.transform, Vector3.up * 0.45f, Vector3.one * 0.78f, MakeMaterial(red, 0.2f));

        GameObject pivot = new GameObject("SignPivot");
        pivot.transform.SetParent(root.transform, false);
        pivot.transform.localPosition = new Vector3(0.32f, 0.45f, 0f);
        signPivot = pivot.transform;

        Primitive(PrimitiveType.Cylinder, "Stick", signPivot, Vector3.up * 0.55f, new Vector3(0.05f, 0.55f, 0.05f),
            MakeMaterial(new Color(0.55f, 0.36f, 0.20f)));
        Primitive(PrimitiveType.Cube, "Board", signPivot, Vector3.up * 1.15f, new Vector3(0.95f, 0.52f, 0.06f),
            MakeMaterial(Color.white, 0.15f));
        Primitive(PrimitiveType.Cube, "BoardBorder", signPivot, Vector3.up * 1.15f, new Vector3(1.02f, 0.58f, 0.04f),
            MakeMaterial(red, 0.25f));
        CreateWorldText("Slogan", signPivot, Vector3.up * 1.15f + Vector3.back * 0.05f, $"<b>{slogan}</b>", 2.4f, red);
        return root;
    }

    // 2b. Rot-weiße Absperrung / Streik-Barrikade
    public static GameObject CreateWarningBarricade(Transform parent, Vector3 localPos, float width = 1.6f)
    {
        GameObject root = new GameObject("WarningBarricade");
        root.transform.SetParent(parent, false);
        root.transform.localPosition = localPos;

        Material postMat = MakeMaterial(new Color(0.22f, 0.22f, 0.25f));
        Material redMat = MakeMaterial(new Color(0.95f, 0.20f, 0.20f), 0.25f);
        Material whiteMat = MakeMaterial(Color.white, 0.1f);

        Primitive(PrimitiveType.Cylinder, "PostL", root.transform, new Vector3(-width * 0.45f, 0.35f, 0f), new Vector3(0.1f, 0.35f, 0.1f), postMat);
        Primitive(PrimitiveType.Cylinder, "PostR", root.transform, new Vector3(width * 0.45f, 0.35f, 0f), new Vector3(0.1f, 0.35f, 0.1f), postMat);

        int stripes = 5;
        float segW = width / stripes;
        for (int i = 0; i < stripes; i++)
        {
            float x = -width * 0.5f + segW * (i + 0.5f);
            Primitive(PrimitiveType.Cube, "Stripe", root.transform, new Vector3(x, 0.55f, 0f),
                new Vector3(segW * 0.96f, 0.16f, 0.08f), i % 2 == 0 ? redMat : whiteMat);
        }
        return root;
    }

    // 3. Infektionen: Pulsierender grüner Abstandskreis + Quarantäne-Kabine
    public static GameObject CreateQuarantineRing(Transform parent, float radius)
    {
        GameObject root = new GameObject("QuarantineRing");
        root.transform.SetParent(parent, false);
        root.transform.localPosition = Vector3.up * 0.04f;
        Material mat = MakeTransparent(new Color(0.25f, 0.95f, 0.45f, 0.38f), 0.6f);
        Primitive(PrimitiveType.Cylinder, "Disc", root.transform, Vector3.zero, new Vector3(radius * 2f, 0.015f, radius * 2f), mat);
        return root;
    }

    public static GameObject CreateQuarantineZonePad(Transform parent, Vector3 localPos, float size)
    {
        GameObject root = new GameObject("QuarantineZone");
        root.transform.SetParent(parent, false);
        root.transform.localPosition = localPos;

        Material glass = MakeTransparent(new Color(0.55f, 0.98f, 0.85f, 0.18f), 0.3f);
        Material yellow = MakeMaterial(new Color(0.95f, 0.85f, 0.15f), 0.25f);
        Primitive(PrimitiveType.Cube, "Base", root.transform, Vector3.up * 0.02f, new Vector3(size, 0.03f, size), glass);
        Primitive(PrimitiveType.Cube, "BorderN", root.transform, new Vector3(0f, 0.04f, size * 0.48f), new Vector3(size, 0.04f, 0.08f), yellow);
        Primitive(PrimitiveType.Cube, "BorderS", root.transform, new Vector3(0f, 0.04f, -size * 0.48f), new Vector3(size, 0.04f, 0.08f), yellow);
        Primitive(PrimitiveType.Cube, "BorderE", root.transform, new Vector3(size * 0.48f, 0.04f, 0f), new Vector3(0.08f, 0.04f, size), yellow);
        Primitive(PrimitiveType.Cube, "BorderW", root.transform, new Vector3(-size * 0.48f, 0.04f, 0f), new Vector3(0.08f, 0.04f, size), yellow);
        return root;
    }

    // 4. Krieg: Einschlagkrater + Trümmer + Sandsäcke
    public static GameObject CreateCrater(Transform parent, Vector3 localPos)
    {
        GameObject root = new GameObject("WarCrater");
        root.transform.SetParent(parent, false);
        root.transform.localPosition = localPos;

        Material scorch = MakeMaterial(new Color(0.12f, 0.11f, 0.11f));
        Material rubble = MakeMaterial(new Color(0.36f, 0.34f, 0.33f));
        Primitive(PrimitiveType.Cylinder, "Scorch", root.transform, Vector3.up * 0.02f, new Vector3(1.5f, 0.02f, 1.5f), scorch);

        for (int i = 0; i < 4; i++)
        {
            float angle = i * 90f + Random.Range(-25f, 25f);
            Vector3 off = Quaternion.Euler(0f, angle, 0f) * Vector3.forward * Random.Range(0.25f, 0.55f);
            GameObject chunk = Primitive(PrimitiveType.Cube, "Rubble", root.transform, off + Vector3.up * 0.22f,
                new Vector3(Random.Range(0.25f, 0.42f), Random.Range(0.2f, 0.45f), Random.Range(0.25f, 0.42f)), rubble);
            chunk.transform.localRotation = Quaternion.Euler(Random.Range(-30f, 30f), Random.Range(0f, 360f), Random.Range(-30f, 30f));
        }
        return root;
    }

    public static GameObject CreateTargetReticle(Transform parent, Vector3 localPos)
    {
        GameObject root = new GameObject("TargetReticle");
        root.transform.SetParent(parent, false);
        root.transform.localPosition = localPos;
        Material red = MakeTransparent(new Color(1f, 0.2f, 0.12f, 0.55f), 0.9f);
        Primitive(PrimitiveType.Cylinder, "Ring", root.transform, Vector3.up * 0.03f, new Vector3(1.4f, 0.02f, 1.4f), red);
        CreateWorldText("Warn", root.transform, Vector3.up * 0.8f, "<b>!</b>", 5f, new Color(1f, 0.25f, 0.15f));
        return root;
    }

    // 5. Raubüberfälle: Vermummter Plünderer
    public static GameObject CreateRaiderVisual(Transform parent, Vector3 localPos, out GameObject lootVisual)
    {
        GameObject root = new GameObject("Raider");
        root.transform.SetParent(parent, false);
        root.transform.localPosition = localPos;

        Material dark = MakeMaterial(new Color(0.11f, 0.12f, 0.15f), 0.05f);
        Material mask = MakeMaterial(new Color(0.92f, 0.92f, 0.95f), 0.2f);
        Material eye = MakeMaterial(new Color(1f, 0.25f, 0.25f), 0.8f);

        Primitive(PrimitiveType.Sphere, "Body", root.transform, Vector3.up * 0.42f, Vector3.one * 0.78f, dark);
        Primitive(PrimitiveType.Cube, "MaskBand", root.transform, new Vector3(0f, 0.48f, 0.26f), new Vector3(0.55f, 0.18f, 0.30f), mask);
        Primitive(PrimitiveType.Cube, "EyeL", root.transform, new Vector3(-0.12f, 0.50f, 0.42f), new Vector3(0.10f, 0.07f, 0.05f), eye);
        Primitive(PrimitiveType.Cube, "EyeR", root.transform, new Vector3(0.12f, 0.50f, 0.42f), new Vector3(0.10f, 0.07f, 0.05f), eye);

        lootVisual = Primitive(PrimitiveType.Cube, "StolenLoot", root.transform, Vector3.up * 1.15f, Vector3.one * 0.38f,
            MakeMaterial(new Color(1f, 0.82f, 0.22f), 0.5f));
        lootVisual.SetActive(false);
        return root;
    }

    // 6. Gentrifizierung: Marmor-Kachel, VIP-Samtkordel & goldene Krone
    public static GameObject CreateMarbleTile(Transform parent, Vector3 localPos)
    {
        GameObject root = new GameObject("MarbleTile");
        root.transform.SetParent(parent, false);
        root.transform.localPosition = localPos;
        Primitive(PrimitiveType.Cube, "Marble", root.transform, Vector3.up * 0.015f, new Vector3(0.96f, 0.02f, 0.96f),
            MakeMaterial(new Color(0.96f, 0.95f, 0.92f), 0.08f, 0.15f, 0.85f));
        Primitive(PrimitiveType.Cube, "GoldRim", root.transform, Vector3.up * 0.012f, new Vector3(1.00f, 0.015f, 1.00f),
            MakeMaterial(new Color(0.92f, 0.75f, 0.25f), 0.25f, 0.8f, 0.7f));
        return root;
    }

    public static GameObject CreateVipRope(Transform parent, Vector3 localPos, float width)
    {
        GameObject root = new GameObject("VipRope");
        root.transform.SetParent(parent, false);
        root.transform.localPosition = localPos;
        Material gold = MakeMaterial(new Color(0.95f, 0.78f, 0.26f), 0.3f, 0.85f, 0.75f);
        Material velvet = MakeMaterial(new Color(0.76f, 0.12f, 0.18f), 0.15f);

        Primitive(PrimitiveType.Cylinder, "PostL", root.transform, new Vector3(-width * 0.5f, 0.42f, 0f), new Vector3(0.11f, 0.42f, 0.11f), gold);
        Primitive(PrimitiveType.Sphere, "CapL", root.transform, new Vector3(-width * 0.5f, 0.88f, 0f), Vector3.one * 0.17f, gold);
        Primitive(PrimitiveType.Cylinder, "PostR", root.transform, new Vector3(width * 0.5f, 0.42f, 0f), new Vector3(0.11f, 0.42f, 0.11f), gold);
        Primitive(PrimitiveType.Sphere, "CapR", root.transform, new Vector3(width * 0.5f, 0.88f, 0f), Vector3.one * 0.17f, gold);
        Primitive(PrimitiveType.Cube, "Rope", root.transform, new Vector3(0f, 0.62f, 0f), new Vector3(width, 0.08f, 0.08f), velvet);
        return root;
    }

    public static GameObject CreateCrown(Transform parent, float heightOffset = 0.85f)
    {
        GameObject root = new GameObject("GoldCrown");
        root.transform.SetParent(parent, false);
        root.transform.localPosition = Vector3.up * heightOffset;
        Material gold = MakeMaterial(new Color(1.00f, 0.82f, 0.22f), 0.4f, 0.85f, 0.75f);
        Primitive(PrimitiveType.Cylinder, "Base", root.transform, Vector3.zero, new Vector3(0.42f, 0.09f, 0.42f), gold);
        for (int i = 0; i < 4; i++)
        {
            Vector3 p = Quaternion.Euler(0f, i * 90f, 0f) * Vector3.forward * 0.17f;
            Primitive(PrimitiveType.Cube, "Spike", root.transform, p + Vector3.up * 0.12f, new Vector3(0.08f, 0.16f, 0.08f), gold);
        }
        return root;
    }

    // 7. Überregulierung: Animierte Bürokratie-Schranke
    public static GameObject CreateBarrierGate(Transform parent, Vector3 localPos, bool horizontal, out Transform armPivot, out TextMeshPro statusLabel)
    {
        GameObject root = new GameObject("BureaucracyGate");
        root.transform.SetParent(parent, false);
        root.transform.localPosition = localPos;
        if (!horizontal) root.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);

        Material postMat = MakeMaterial(new Color(0.26f, 0.36f, 0.55f), 0.1f);
        Material redMat = MakeMaterial(new Color(0.92f, 0.24f, 0.24f), 0.2f);
        Material whiteMat = MakeMaterial(Color.white, 0.1f);

        Primitive(PrimitiveType.Cube, "Box", root.transform, new Vector3(-0.75f, 0.42f, 0f), new Vector3(0.32f, 0.84f, 0.32f), postMat);
        Primitive(PrimitiveType.Cube, "Rest", root.transform, new Vector3(0.75f, 0.35f, 0f), new Vector3(0.16f, 0.70f, 0.16f), postMat);

        GameObject pivot = new GameObject("ArmPivot");
        pivot.transform.SetParent(root.transform, false);
        pivot.transform.localPosition = new Vector3(-0.62f, 0.65f, 0f);
        armPivot = pivot.transform;

        for (int i = 0; i < 5; i++)
        {
            Primitive(PrimitiveType.Cube, "ArmSeg", armPivot, new Vector3(0.15f + i * 0.28f, 0f, 0f),
                new Vector3(0.27f, 0.10f, 0.10f), i % 2 == 0 ? redMat : whiteMat);
        }

        statusLabel = CreateWorldText("GateStatus", root.transform, new Vector3(0f, 1.35f, 0f), "<b>§</b>", 3.4f, new Color(0.55f, 0.82f, 1f));
        return root;
    }

    // 8. Klimawandel: Überflutungs-Pfütze & Hitze-Feld
    public static GameObject CreatePuddle(Transform parent, Vector3 localPos, float radius)
    {
        GameObject root = new GameObject("FloodPuddle");
        root.transform.SetParent(parent, false);
        root.transform.localPosition = localPos;
        Material water = MakeTransparent(new Color(0.16f, 0.56f, 0.92f, 0.62f), 0.25f);
        Primitive(PrimitiveType.Cylinder, "Water", root.transform, Vector3.up * 0.025f, new Vector3(radius * 2f, 0.02f, radius * 2f), water);
        return root;
    }

    public static GameObject CreateHeatPatch(Transform parent, Vector3 localPos, float radius)
    {
        GameObject root = new GameObject("HeatPatch");
        root.transform.SetParent(parent, false);
        root.transform.localPosition = localPos;
        Material heat = MakeTransparent(new Color(1.00f, 0.36f, 0.10f, 0.45f), 0.7f);
        Primitive(PrimitiveType.Cylinder, "Glow", root.transform, Vector3.up * 0.025f, new Vector3(radius * 2f, 0.02f, radius * 2f), heat);
        return root;
    }

    // 9. Demografischer Kollaps: Geschlossen-Schild
    public static GameObject CreateClosedSign(Transform parent, Vector3 localPos)
    {
        GameObject root = new GameObject("ClosedSign");
        root.transform.SetParent(parent, false);
        root.transform.localPosition = localPos;
        Material dark = MakeMaterial(new Color(0.20f, 0.21f, 0.24f));
        Material cross = MakeMaterial(new Color(0.65f, 0.30f, 0.30f), 0.2f);
        Primitive(PrimitiveType.Cube, "Pad", root.transform, Vector3.up * 0.03f, new Vector3(0.95f, 0.04f, 0.95f), dark);
        GameObject x1 = Primitive(PrimitiveType.Cube, "X1", root.transform, Vector3.up * 0.06f, new Vector3(0.85f, 0.03f, 0.12f), cross);
        x1.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
        GameObject x2 = Primitive(PrimitiveType.Cube, "X2", root.transform, Vector3.up * 0.06f, new Vector3(0.85f, 0.03f, 0.12f), cross);
        x2.transform.localRotation = Quaternion.Euler(0f, -45f, 0f);
        CreateWorldText("ClosedText", root.transform, Vector3.up * 0.85f, "<color=#99A0AA>GESCHLOSSEN</color>", 2.2f, Color.gray);
        return root;
    }

    // 10. Neo-Feudalismus: Obelisk & Maut-Strahl
    public static GameObject CreateObelisk(Transform parent, Vector3 localPos)
    {
        GameObject root = new GameObject("FeudalObelisk");
        root.transform.SetParent(parent, false);
        root.transform.localPosition = localPos;
        Material obsidian = MakeMaterial(new Color(0.10f, 0.09f, 0.12f), 0.05f, 0.5f, 0.8f);
        Material gold = MakeMaterial(new Color(0.96f, 0.76f, 0.22f), 0.45f, 0.9f, 0.8f);
        Primitive(PrimitiveType.Cube, "Pillar", root.transform, Vector3.up * 1.4f, new Vector3(0.65f, 2.8f, 0.65f), obsidian);
        Primitive(PrimitiveType.Cube, "GoldBand", root.transform, Vector3.up * 2.2f, new Vector3(0.72f, 0.22f, 0.72f), gold);
        Primitive(PrimitiveType.Sphere, "Orb", root.transform, Vector3.up * 3.1f, Vector3.one * 0.42f, gold);
        return root;
    }

    public static GameObject CreateTollBeam(Transform parent, Vector3 localPos, float length, bool horizontal)
    {
        GameObject root = new GameObject("TollBeam");
        root.transform.SetParent(parent, false);
        root.transform.localPosition = localPos;
        if (!horizontal) root.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);

        Material beam = MakeTransparent(new Color(1.00f, 0.72f, 0.16f, 0.55f), 0.9f);
        Material post = MakeMaterial(new Color(0.16f, 0.14f, 0.12f), 0.1f);
        Primitive(PrimitiveType.Cube, "Line", root.transform, Vector3.up * 0.18f, new Vector3(length, 0.08f, 0.12f), beam);
        Primitive(PrimitiveType.Cube, "FloorStrip", root.transform, Vector3.up * 0.02f, new Vector3(length, 0.02f, 0.28f), beam);
        Primitive(PrimitiveType.Cylinder, "P1", root.transform, new Vector3(-length * 0.5f, 0.45f, 0f), new Vector3(0.22f, 0.45f, 0.22f), post);
        Primitive(PrimitiveType.Cylinder, "P2", root.transform, new Vector3(length * 0.5f, 0.45f, 0f), new Vector3(0.22f, 0.45f, 0.22f), post);
        CreateWorldText("TollLabel", root.transform, Vector3.up * 1.15f, "<color=#FFD94A><b>MAUT 1 G</b></color>", 2.8f, Color.yellow);
        return root;
    }

    // 11. KI-Automation: Schwebende Drohne & Datenleitung
    public static GameObject CreateAiDrone(Transform parent, Vector3 localPos)
    {
        GameObject root = new GameObject("AiDrone");
        root.transform.SetParent(parent, false);
        root.transform.localPosition = localPos;
        Material hull = MakeMaterial(new Color(0.12f, 0.16f, 0.22f), 0.1f, 0.6f, 0.8f);
        Material cyan = MakeMaterial(new Color(0.15f, 0.92f, 1.00f), 0.95f);
        Material cone = MakeTransparent(new Color(0.15f, 0.92f, 1.00f, 0.22f), 0.7f);

        Primitive(PrimitiveType.Sphere, "Core", root.transform, Vector3.zero, new Vector3(0.55f, 0.26f, 0.55f), hull);
        Primitive(PrimitiveType.Cylinder, "Halo", root.transform, Vector3.zero, new Vector3(0.75f, 0.04f, 0.75f), cyan);
        Primitive(PrimitiveType.Cylinder, "ScanBeam", root.transform, Vector3.down * 1.15f, new Vector3(0.95f, 1.1f, 0.95f), cone);
        return root;
    }

    public static GameObject CreateDataLine(Transform parent, Vector3 startLocal, Vector3 endLocal)
    {
        Vector3 delta = endLocal - startLocal;
        float len = delta.magnitude;
        GameObject root = new GameObject("DataLine");
        root.transform.SetParent(parent, false);
        root.transform.localPosition = (startLocal + endLocal) * 0.5f + Vector3.up * 0.022f;
        if (len > 0.01f) root.transform.localRotation = Quaternion.LookRotation(delta.normalized, Vector3.up);
        Material cyan = MakeMaterial(new Color(0.10f, 0.88f, 1.00f), 0.85f);
        Primitive(PrimitiveType.Cube, "Conduit", root.transform, Vector3.zero, new Vector3(0.10f, 0.02f, len), cyan);
        return root;
    }

    // ================= Kombinierte Produkte: Mehrteiliger Farbkreis =================

    // Erzeugt eine kreisrunde Textur, deren Segmente (Hälften bei 2 Teilen, Drittel bei 3 Teilen)
    // exakt die Farben der kombinierten Grundteile zeigen – mit klarem dunklem Rand.
    public static Texture2D GetSplitCircleTexture(TradeCatalog.Product product)
    {
        if (product == null || product.parts == null || product.parts.Length == 0) return null;
        if (splitCircleCache.TryGetValue(product.name, out Texture2D cached) && cached != null)
            return cached;

        const int size = 96;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };

        Color[] partColors = new Color[product.parts.Length];
        for (int i = 0; i < product.parts.Length; i++)
            partColors[i] = TradeCatalog.ColorOf(product.parts[i]);

        float half = (size - 1) * 0.5f;
        float outerR = half - 1.5f;
        float innerR = outerR - 4.5f;
        Color rimColor = new Color(0.10f, 0.11f, 0.14f, 1f);
        Color clear = new Color(0f, 0f, 0f, 0f);
        Color[] pixels = new Color[size * size];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x - half;
                float dy = y - half;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);

                if (dist > outerR)
                {
                    pixels[y * size + x] = clear;
                    continue;
                }
                if (dist > innerR)
                {
                    pixels[y * size + x] = rimColor;
                    continue;
                }

                // Winkel ab 12 Uhr im Uhrzeigersinn (0..1)
                float angle = Mathf.Atan2(dx, dy); // -PI..PI, 0 = oben
                if (angle < 0f) angle += Mathf.PI * 2f;
                float frac = angle / (Mathf.PI * 2f);

                // Bei 2 Teilen: linke Hälfte / rechte Hälfte mit sauberer Trennlinie
                int sliceCount = partColors.Length;
                int sliceIdx = Mathf.Clamp(Mathf.FloorToInt(frac * sliceCount), 0, sliceCount - 1);

                // Feine Trennlinie zwischen Segmenten
                float sliceLocal = (frac * sliceCount) - sliceIdx;
                float seamDist = Mathf.Min(sliceLocal, 1f - sliceLocal) * (2f * Mathf.PI * dist / sliceCount);
                if (sliceCount > 1 && seamDist < 1.8f)
                    pixels[y * size + x] = rimColor;
                else
                    pixels[y * size + x] = partColors[sliceIdx];
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();
        splitCircleCache[product.name] = tex;
        return tex;
    }

    public static Material MakeUnlitTexturedTransparent(Texture2D tex)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Unlit/Transparent");
        Material m = shader != null ? new Material(shader) : new Material(BaseLit());
        m.mainTexture = tex;
        if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
        m.color = Color.white;
        if (m.HasProperty("_Surface"))
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = 3050;
        }
        return m;
    }

    public static GameObject CreateSplitCircleBadge(string name, Transform parent, Vector3 localPos, float diameter, TradeCatalog.Product product, bool faceCamera)
    {
        GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        q.name = name;
        Object.Destroy(q.GetComponent<Collider>());
        q.transform.SetParent(parent, false);
        q.transform.localPosition = localPos;
        q.transform.localScale = new Vector3(diameter, diameter, 1f);
        Renderer r = q.GetComponent<Renderer>();
        r.material = MakeUnlitTexturedTransparent(GetSplitCircleTexture(product));
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        if (faceCamera) q.AddComponent<FaceCamera>();
        return q;
    }
}
