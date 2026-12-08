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
        Politician, // Blau: Steuer gesenkt (Verkauf bringt mehr ein, Kauf etwas günstiger)
        Citizen,    // Rot: Maschinen produzieren schneller, schneller kombinieren
        Banker      // Grün: Waren können billiger eingekauft werden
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
            bonusShort = "Steuer runter (+Erlös)"
        },
        new CustomerProfile
        {
            type = CustomerType.Citizen,
            name = "Bürger",
            color = new Color(0.92f, 0.25f, 0.25f),
            bonusShort = "+Tempo (Maschinen & Kombi)"
        },
        new CustomerProfile
        {
            type = CustomerType.Banker,
            name = "Bänker",
            color = new Color(0.20f, 0.78f, 0.35f),
            bonusShort = "Einkauf billiger"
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
        StrongerPopulationBuffs, // Boni von Politikern, Bürgern & Bänkern stärker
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
            title = $"{part.name}-Maschine",
            description = $"Schaltet die {part.name}-Fabrik\nsofort auf dem Feld frei",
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
            title = "Turbo-Zahnräder",
            description = "Fabriken & Kombinierer\narbeiten +25% schneller",
            cost = 10,
            color = new Color(0.92f, 0.30f, 0.28f)
        },
        new BoostCard
        {
            kind = BoostKind.SaleRevenue,
            title = "Steueroase",
            description = "Alle Verkäufe bringen\n+20% mehr Geld",
            cost = 12,
            color = new Color(0.24f, 0.55f, 0.95f)
        },
        new BoostCard
        {
            kind = BoostKind.BuyDiscount,
            title = "Großhandel",
            description = "Einkäufe am Markt & Fabriken\nsind 15% günstiger",
            cost = 10,
            color = new Color(0.22f, 0.78f, 0.38f)
        },
        new BoostCard
        {
            kind = BoostKind.InventorySlot,
            title = "Rucksack +1",
            description = "Du kannst +1 Ware mehr\ngleichzeitig tragen",
            cost = 14,
            color = new Color(0.85f, 0.58f, 0.18f)
        },
        new BoostCard
        {
            kind = BoostKind.BallSpeed,
            title = "Turbokugel",
            description = "Dein Ball rollt\n+20% schneller",
            cost = 10,
            color = new Color(0.20f, 0.78f, 0.88f)
        },
        new BoostCard
        {
            kind = BoostKind.CustomerPatience,
            title = "Geduldsfaden",
            description = "Kunden warten\n+25% länger an der Theke",
            cost = 10,
            color = new Color(0.68f, 0.42f, 0.92f)
        },
        new BoostCard
        {
            kind = BoostKind.ExtraTip,
            title = "Goldenes Trinkgeld",
            description = "Zufriedene Kunden geben\n+3 G extra Trinkgeld",
            cost = 12,
            color = new Color(0.95f, 0.78f, 0.20f)
        },
        new BoostCard
        {
            kind = BoostKind.RestoreReputation,
            title = "Ruf-Erholung",
            description = "Stellt sofort\n+1 Ruf wieder her",
            cost = 15,
            color = new Color(0.92f, 0.38f, 0.58f)
        },
        new BoostCard
        {
            kind = BoostKind.FactoryStorage,
            title = "Maschinen-Slots +1",
            description = "Alle Fabriken lagern +1 Ware mehr",
            cost = 11,
            color = new Color(0.55f, 0.72f, 0.30f)
        },
        new BoostCard
        {
            kind = BoostKind.FewerWallSpawns,
            title = "Weniger Kästen",
            description = "40% weniger neue Kästen pro Kunde",
            cost = 11,
            color = new Color(0.52f, 0.58f, 0.68f)
        },
        new BoostCard
        {
            kind = BoostKind.StrongerPopulationBuffs,
            title = "Volksgunst",
            description = "Alle Käufer-Buffs sind +50% stärker",
            cost = 14,
            color = new Color(0.88f, 0.45f, 0.92f)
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
