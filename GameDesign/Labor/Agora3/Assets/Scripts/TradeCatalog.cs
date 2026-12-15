using System.Collections.Generic;
using UnityEngine;

// Alle handelbaren Dinge an einem Ort:
//   Teile    – gibt es am Markt zu kaufen oder Produktionsmaschinen stellen sie her
//   Produkte – werden an der Kombinier-Station (M) aus Teilen zusammengebaut und an Kunden verkauft
//   Käufer   – unterschiedliche Käufertypen geben beim Zufriedenstellen unterschiedliche Boni
public static class TradeCatalog
{
    public enum CustomerType
    {
        Politician,  // Blau: bedienen bringt Skillpunkte im blauen Ast
        Citizen,     // Rot: bedienen bringt Skillpunkte im roten Ast
        Entrepreneur // Grün: bedienen bringt Skillpunkte im grünen Ast
    }

    public class CustomerProfile
    {
        public CustomerType type;
        public string name;
        public Color color;
        public string bonusShort;
    }

    public static readonly List<CustomerProfile> CustomerProfiles = new List<CustomerProfile>
    {
        new CustomerProfile
        {
            type = CustomerType.Politician,
            name = "Politiker",
            color = new Color(0.20f, 0.50f, 0.95f),
            bonusShort = "+1 blauer Skillpunkt"
        },
        new CustomerProfile
        {
            type = CustomerType.Citizen,
            name = "Bürger",
            color = new Color(0.92f, 0.25f, 0.25f),
            bonusShort = "+1 roter Skillpunkt"
        },
        new CustomerProfile
        {
            type = CustomerType.Entrepreneur,
            name = "Unternehmer",
            color = new Color(0.20f, 0.78f, 0.35f),
            bonusShort = "+1 grüner Skillpunkt"
        }
    };

    public enum BoostKind
    {
        ProductionSpeed,  // +25% Tempo für Fabriken & Kombinierer
        SaleRevenue,      // +20% Verkaufserlös
        BuyDiscount,      // -15% Einkaufskosten
        InventorySlot,    // +1 Inventarplatz
        BallSpeed,        // +20% Rollgeschwindigkeit
        CustomerPatience, // +25% Kundengeduld
        ExtraTip,                // +3 G extra Trinkgeld
        RestoreReputation,       // +1 Ruf
        FactoryStorage,          // +1 Lagerplatz pro Fabrik
        FewerWallSpawns,         // Weniger neue Kästen pro Kunde
        ExtraSkillPoint,  // +1 Skillpunkt in jedem Ast des Skilltrees
        UnlockMachine            // Schaltet eine noch gesperrte Produktionsmaschine frei
    }

    public class BoostCard
    {
        public BoostKind kind;
        public string title;
        public string description;
        public int cost;
        public Color color;
        public int machinePartIndex = -1;
    }

    public static BoostCard CreateMachineCard(int partIndex, int cost)
    {
        Part part = Parts[partIndex];
        return new BoostCard
        {
            kind = BoostKind.UnlockMachine,
            title = $"{part.name}-Fabrik",
            description = "Freischalten",
            cost = cost,
            color = part.color,
            machinePartIndex = partIndex
        };
    }

    public static readonly List<BoostCard> BoostCards = new List<BoostCard>
    {
        new BoostCard
        {
            kind = BoostKind.ProductionSpeed,
            title = "Produktion",
            description = "+25% Tempo",
            cost = 10
        },
        new BoostCard
        {
            kind = BoostKind.SaleRevenue,
            title = "Verkauf",
            description = "+20% Erlös",
            cost = 12
        },
        new BoostCard
        {
            kind = BoostKind.BuyDiscount,
            title = "Einkauf",
            description = "-15% Kosten",
            cost = 10
        },
        new BoostCard
        {
            kind = BoostKind.InventorySlot,
            title = "Rucksack",
            description = "+1 Inventar",
            cost = 14
        },
        new BoostCard
        {
            kind = BoostKind.BallSpeed,
            title = "Balltempo",
            description = "+20% Tempo",
            cost = 10
        },
        new BoostCard
        {
            kind = BoostKind.CustomerPatience,
            title = "Geduld",
            description = "+25% Wartezeit",
            cost = 10
        },
        new BoostCard
        {
            kind = BoostKind.ExtraTip,
            title = "Trinkgeld",
            description = "+3 G / Verkauf",
            cost = 12
        },
        new BoostCard
        {
            kind = BoostKind.RestoreReputation,
            title = "Ruf",
            description = "+1 Ruf",
            cost = 15
        },
        new BoostCard
        {
            kind = BoostKind.FactoryStorage,
            title = "Fabriklager",
            description = "+1 Platz",
            cost = 11
        },
        new BoostCard
        {
            kind = BoostKind.FewerWallSpawns,
            title = "Weniger Kästen",
            description = "-40% neue Kästen",
            cost = 11
        },
        new BoostCard
        {
            kind = BoostKind.ExtraSkillPoint,
            title = "Fortbildung",
            description = "+1 Skillpunkt je Ast",
            cost = 14
        }
    };

    public static CustomerProfile ProfileOf(CustomerType type) =>
        CustomerProfiles.Find(p => p.type == type) ?? CustomerProfiles[0];

    public static string ColoredCustomer(CustomerType type)
    {
        CustomerProfile p = ProfileOf(type);
        return $"<color=#{ColorUtility.ToHtmlStringRGB(p.color)}>{p.name}</color>";
    }

    public class Part
    {
        public string name;
        public Color color;
        public int price;       // Basispreis am Markt
        public int machineCost; // Kaufpreis für die Produktionsmaschine (0 = von Anfang an aktiv)
    }

    public class Product
    {
        public string name;
        public Color color;
        public string[] parts;  // Rezept (Teile dürfen mehrfach vorkommen)
        public int unlockAfter; // erst gewünscht, nachdem so viele Kunden bedient wurden
    }

    public static readonly List<Part> Parts = new List<Part>
    {
        new Part { name = "Holz",  color = new Color(0.62f, 0.42f, 0.24f), price = 2, machineCost = 0 },
        new Part { name = "Eisen", color = new Color(0.36f, 0.50f, 0.66f), price = 3, machineCost = 8 },
        new Part { name = "Stoff", color = new Color(0.66f, 0.30f, 0.66f), price = 2, machineCost = 6 },
        new Part { name = "Glas",  color = new Color(0.35f, 0.85f, 0.90f), price = 3, machineCost = 8 },
    };

    public static readonly List<Product> Products = new List<Product>
    {
        new Product { name = "Hammer",  color = new Color(0.95f, 0.75f, 0.20f), parts = new[] { "Holz", "Eisen" },          unlockAfter = 0 },
        new Product { name = "Fahne",   color = new Color(0.95f, 0.45f, 0.30f), parts = new[] { "Holz", "Stoff" },          unlockAfter = 0 },
        new Product { name = "Laterne", color = new Color(1.00f, 0.95f, 0.55f), parts = new[] { "Eisen", "Glas" },          unlockAfter = 2 },
        new Product { name = "Fenster", color = new Color(0.70f, 0.95f, 1.00f), parts = new[] { "Holz", "Glas" },           unlockAfter = 3 },
        new Product { name = "Kutsche", color = new Color(0.85f, 0.25f, 0.25f), parts = new[] { "Holz", "Holz", "Eisen" },  unlockAfter = 5 },
        new Product { name = "Zelt",    color = new Color(0.45f, 0.75f, 0.35f), parts = new[] { "Stoff", "Stoff", "Holz" }, unlockAfter = 6 },
        new Product { name = "Spiegel", color = new Color(0.90f, 0.90f, 0.95f), parts = new[] { "Glas", "Glas", "Eisen" },  unlockAfter = 8 },
    };

    public static Part FindPart(string name) => Parts.Find(p => p.name == name);
    public static Product FindProduct(string name) => Products.Find(p => p.name == name);
    public static bool IsPart(string name) => FindPart(name) != null;

    public static Color ColorOf(string item)
    {
        Part part = FindPart(item);
        if (part != null) return part.color;
        Product product = FindProduct(item);
        return product != null ? product.color : Color.white;
    }

    // Was das Produkt im Laden wert ist (Summe der Teilpreise)
    public static int PartCost(Product product)
    {
        int sum = 0;
        foreach (string p in product.parts) sum += FindPart(p).price;
        return sum;
    }

    // Farbiger Name für TextMeshPro-Rich-Text
    public static string Colored(string item) =>
        $"<color=#{ColorUtility.ToHtmlStringRGB(ColorOf(item))}>{item}</color>";

    // "Holz + Eisen" (farbig)
    public static string RecipeText(Product product)
    {
        List<string> names = new List<string>();
        foreach (string p in product.parts) names.Add(Colored(p));
        return string.Join(" + ", names);
    }
}
