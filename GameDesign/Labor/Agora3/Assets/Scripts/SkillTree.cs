using System.Collections.Generic;
using UnityEngine;

// Runden-Skilltree mit drei Ästen – einer je Käufergruppe:
//   Rot   – Bürger       (Konsum, Nachfrage, Tempo … und am Ende Müll)
//   Blau  – Politiker    (Steuern, Geduld, Ruf … und am Ende Korruption)
//   Grün  – Unternehmer  (Einkauf, Logistik, Automatisierung … und am Ende Monopol)
//
// Punkte gibt es nach jeder Runde: ein Punkt je bedientem Kunden dieser Gruppe
// (plus ein Fokus-Bonuspunkt bei einseitigem Spiel).
//
// Jede Runde zeigt der Baum ANDERE Äste: aus dem Pool jeder Gruppe werden pro
// Runde nur einige Knoten je Stufe angeboten (2 / 2 / 1). Gelerntes bleibt für
// immer, Nicht-Gewähltes kann in einer späteren Runde wieder auftauchen.
public static class SkillTree
{
    public enum SkillId
    {
        // ---- Bürger (rot) ----
        Nachfrage, Massenproduktion, Trend, Mundpropaganda,          // Stufe 1
        Kaufrausch, Bevoelkerungswachstum, Werbekampagne, Nachtschicht, // Stufe 2
        Wegwerfgesellschaft, Billigimport,                           // Stufe 3
        // ---- Politiker (blau) ----
        Steuersenkung, Buerokratieabbau, Amtsbonus, Konjunkturpaket,
        Subvention, Lobbyismus, Infrastruktur, Verwaltungsreform,
        Korruption, Notstandsgesetz,
        // ---- Unternehmer (grün) ----
        Einkaufsmacht, Logistik, Skaleneffekt, JustInTime,
        Lagerhaltung, Automatisierung, Fuhrpark, Rabattvertrag,
        Monopol, Outsourcing
    }

    public class SkillNode
    {
        public SkillId id;
        public TradeCatalog.CustomerType tree;
        public int tier;            // 1..3
        public string title;
        public string effect;       // kurzer Vorteil
        public string drawback;     // Nebenwirkung (nur Stufe 3), leer = keine
        public int cost;            // Skillpunkte
    }

    // Wie viele Punkte im eigenen Ast schon ausgegeben sein müssen, damit die Stufe aufgeht
    public static int RequiredSpent(int tier) => tier switch
    {
        1 => 0,
        2 => 1,
        _ => 4
    };

    // So viele Knoten je Stufe werden pro Runde angeboten
    public static readonly int[] OfferPerTier = { 2, 2, 1 };

    // Ab so vielen Kunden einer Gruppe in einer Runde gibt es einen Fokus-Bonuspunkt
    public const int FocusThreshold = 5;
    public const int FocusBonusPoints = 1;

    public static readonly List<SkillNode> Nodes = new List<SkillNode>
    {
        // ================= Bürger (rot): Nachfrage treibt alles an, erzeugt aber Abfall =================
        new SkillNode { id = SkillId.Nachfrage,        tree = TradeCatalog.CustomerType.Citizen, tier = 1, cost = 1,
                        title = "Nachfrage",        effect = "+15% Erlös" },
        new SkillNode { id = SkillId.Massenproduktion, tree = TradeCatalog.CustomerType.Citizen, tier = 1, cost = 1,
                        title = "Massenproduktion", effect = "+20% Maschinentempo" },
        new SkillNode { id = SkillId.Trend,            tree = TradeCatalog.CustomerType.Citizen, tier = 1, cost = 1,
                        title = "Trend",            effect = "+2 G je Verkauf" },
        new SkillNode { id = SkillId.Mundpropaganda,   tree = TradeCatalog.CustomerType.Citizen, tier = 1, cost = 1,
                        title = "Mundpropaganda",   effect = "+20% Kundengeduld" },

        new SkillNode { id = SkillId.Kaufrausch,            tree = TradeCatalog.CustomerType.Citizen, tier = 2, cost = 2,
                        title = "Kaufrausch",       effect = "+4 G je Verkauf" },
        new SkillNode { id = SkillId.Bevoelkerungswachstum, tree = TradeCatalog.CustomerType.Citizen, tier = 2, cost = 2,
                        title = "Bevölkerung",      effect = "+1 Inventarplatz" },
        new SkillNode { id = SkillId.Werbekampagne,        tree = TradeCatalog.CustomerType.Citizen, tier = 2, cost = 2,
                        title = "Werbekampagne",    effect = "+25% Erlös" },
        new SkillNode { id = SkillId.Nachtschicht,         tree = TradeCatalog.CustomerType.Citizen, tier = 2, cost = 2,
                        title = "Nachtschicht",     effect = "+35% Maschinentempo" },

        new SkillNode { id = SkillId.Wegwerfgesellschaft, tree = TradeCatalog.CustomerType.Citizen, tier = 3, cost = 3,
                        title = "Wegwerfkultur",    effect = "+35% Erlös",
                        drawback = "+50% neue Kästen (Müll)" },
        new SkillNode { id = SkillId.Billigimport,        tree = TradeCatalog.CustomerType.Citizen, tier = 3, cost = 3,
                        title = "Billigimport",     effect = "-25% Einkauf, +2 G je Verkauf",
                        drawback = "+25% neue Kästen (Müll)" },

        // ================= Politiker (blau): Regeln biegen, bis es kippt =================
        new SkillNode { id = SkillId.Steuersenkung,    tree = TradeCatalog.CustomerType.Politician, tier = 1, cost = 1,
                        title = "Steuersenkung",    effect = "-12% Einkauf" },
        new SkillNode { id = SkillId.Buerokratieabbau, tree = TradeCatalog.CustomerType.Politician, tier = 1, cost = 1,
                        title = "Bürokratieabbau",  effect = "+25% Kundengeduld" },
        new SkillNode { id = SkillId.Amtsbonus,        tree = TradeCatalog.CustomerType.Politician, tier = 1, cost = 1,
                        title = "Amtsbonus",        effect = "+1 Ruf" },
        new SkillNode { id = SkillId.Konjunkturpaket,  tree = TradeCatalog.CustomerType.Politician, tier = 1, cost = 1,
                        title = "Konjunkturpaket",  effect = "+10% Erlös, -5% Einkauf" },

        new SkillNode { id = SkillId.Subvention,        tree = TradeCatalog.CustomerType.Politician, tier = 2, cost = 2,
                        title = "Subvention",       effect = "+1 Fabriklager" },
        new SkillNode { id = SkillId.Lobbyismus,        tree = TradeCatalog.CustomerType.Politician, tier = 2, cost = 2,
                        title = "Lobbyismus",       effect = "+25% Erlös" },
        new SkillNode { id = SkillId.Infrastruktur,     tree = TradeCatalog.CustomerType.Politician, tier = 2, cost = 2,
                        title = "Infrastruktur",    effect = "-40% neue Kästen" },
        new SkillNode { id = SkillId.Verwaltungsreform, tree = TradeCatalog.CustomerType.Politician, tier = 2, cost = 2,
                        title = "Verwaltungsreform", effect = "+30% Kundengeduld" },

        new SkillNode { id = SkillId.Korruption,      tree = TradeCatalog.CustomerType.Politician, tier = 3, cost = 3,
                        title = "Korruption",       effect = "+2 Ruf, -40% neue Kästen",
                        drawback = "+15% Einkaufspreise (Schmiergeld)" },
        new SkillNode { id = SkillId.Notstandsgesetz, tree = TradeCatalog.CustomerType.Politician, tier = 3, cost = 3,
                        title = "Notstandsgesetz",  effect = "+50% Erlös",
                        drawback = "-25% Kundengeduld" },

        // ================= Unternehmer (grün): Effizienz bis zum Monopol =================
        new SkillNode { id = SkillId.Einkaufsmacht, tree = TradeCatalog.CustomerType.Entrepreneur, tier = 1, cost = 1,
                        title = "Einkaufsmacht",    effect = "-15% Einkauf" },
        new SkillNode { id = SkillId.Logistik,      tree = TradeCatalog.CustomerType.Entrepreneur, tier = 1, cost = 1,
                        title = "Logistik",         effect = "+20% Balltempo" },
        new SkillNode { id = SkillId.Skaleneffekt,  tree = TradeCatalog.CustomerType.Entrepreneur, tier = 1, cost = 1,
                        title = "Skaleneffekt",     effect = "+15% Erlös" },
        new SkillNode { id = SkillId.JustInTime,    tree = TradeCatalog.CustomerType.Entrepreneur, tier = 1, cost = 1,
                        title = "Just-in-time",     effect = "+1 Fabriklager" },

        new SkillNode { id = SkillId.Lagerhaltung,    tree = TradeCatalog.CustomerType.Entrepreneur, tier = 2, cost = 2,
                        title = "Lagerhaltung",     effect = "+1 Inventarplatz" },
        new SkillNode { id = SkillId.Automatisierung, tree = TradeCatalog.CustomerType.Entrepreneur, tier = 2, cost = 2,
                        title = "Automatisierung",  effect = "+30% Maschinentempo" },
        new SkillNode { id = SkillId.Fuhrpark,        tree = TradeCatalog.CustomerType.Entrepreneur, tier = 2, cost = 2,
                        title = "Fuhrpark",         effect = "+35% Balltempo" },
        new SkillNode { id = SkillId.Rabattvertrag,   tree = TradeCatalog.CustomerType.Entrepreneur, tier = 2, cost = 2,
                        title = "Rabattvertrag",    effect = "-25% Einkauf" },

        new SkillNode { id = SkillId.Monopol,     tree = TradeCatalog.CustomerType.Entrepreneur, tier = 3, cost = 3,
                        title = "Monopol",          effect = "-30% Einkauf, +20% Erlös",
                        drawback = "-20% Kundengeduld" },
        new SkillNode { id = SkillId.Outsourcing, tree = TradeCatalog.CustomerType.Entrepreneur, tier = 3, cost = 3,
                        title = "Outsourcing",      effect = "-35% Einkauf, +25% Maschinentempo",
                        drawback = "-1 Ruf (Skandale)" },
    };

    public static SkillNode Find(SkillId id) => Nodes.Find(n => n.id == id);

    public static List<SkillNode> NodesOf(TradeCatalog.CustomerType tree) =>
        Nodes.FindAll(n => n.tree == tree);

    // So viele Karten stehen pro Ast und Runde untereinander
    public static int OfferRowsPerTree
    {
        get
        {
            int sum = 0;
            foreach (int n in OfferPerTier) sum += n;
            return sum;
        }
    }

    // Das Angebot einer Runde für einen Ast: je Stufe einige zufällige, noch nicht
    // gelernte Knoten. Der Zufall hängt an Runde + Ast, damit dasselbe Overlay beim
    // Neuzeichnen stabil bleibt und sich Runde für Runde trotzdem ändert.
    public static List<SkillNode> BuildRoundOffer(TradeCatalog.CustomerType tree, int round,
        HashSet<SkillId> learned)
    {
        List<SkillNode> offer = new List<SkillNode>();
        Random.State previous = Random.state;
        Random.InitState(round * 7919 + (int)tree * 131 + 17);

        for (int tier = 1; tier <= OfferPerTier.Length; tier++)
        {
            List<SkillNode> pool = Nodes.FindAll(n =>
                n.tree == tree && n.tier == tier && (learned == null || !learned.Contains(n.id)));

            int wanted = Mathf.Min(OfferPerTier[tier - 1], pool.Count);
            for (int i = 0; i < wanted; i++)
            {
                int idx = Random.Range(0, pool.Count);
                offer.Add(pool[idx]);
                pool.RemoveAt(idx);
            }
        }

        Random.state = previous;
        return offer;
    }
}
