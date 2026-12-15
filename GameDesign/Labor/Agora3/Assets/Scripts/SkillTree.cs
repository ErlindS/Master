using System.Collections.Generic;
using UnityEngine;

// Skilltree mit drei Ästen – einer je Käufergruppe:
//   Rot   – Bürger       (Konsum, Nachfrage, Tempo … und am Ende Müll)
//   Blau  – Politiker     (Steuern, Geduld, Ruf … und am Ende Korruption)
//   Grün  – Unternehmer   (Einkauf, Logistik, Automatisierung … und am Ende Monopol)
//
// Punkte gibt es nach jeder Runde: ein Punkt je bedientem Kunden dieser Gruppe
// (plus ein Fokus-Bonuspunkt, wenn man in einer Runde besonders einseitig bedient hat).
// Es gibt also keine automatischen "3 Kunden = Boost"-Buffs mehr – jeder Vorteil
// wird im Baum bewusst ausgewählt.
public static class SkillTree
{
    public enum SkillId
    {
        // Bürger (rot)
        Nachfrage,
        Massenproduktion,
        Kaufrausch,
        Bevoelkerungswachstum,
        Wegwerfgesellschaft,
        // Politiker (blau)
        Steuersenkung,
        Buerokratieabbau,
        Subvention,
        Lobbyismus,
        Korruption,
        // Unternehmer (grün)
        Einkaufsmacht,
        Logistik,
        Lagerhaltung,
        Automatisierung,
        Monopol
    }

    public class SkillNode
    {
        public SkillId id;
        public TradeCatalog.CustomerType tree;
        public int tier;            // 1..3 (Zeilenpaare im Baum)
        public string title;
        public string effect;       // kurzer Vorteil
        public string drawback;     // Nebenwirkung (nur Stufe 3), leer = keine
        public int cost;            // Skillpunkte
    }

    // Wie viele Punkte im eigenen Baum schon ausgegeben sein müssen, damit die Stufe aufgeht
    public static int RequiredSpent(int tier) => tier switch
    {
        1 => 0,
        2 => 1,
        _ => 4
    };

    // Ab so vielen Kunden einer Gruppe in einer Runde gibt es einen Fokus-Bonuspunkt
    public const int FocusThreshold = 5;
    public const int FocusBonusPoints = 1;

    public static readonly List<SkillNode> Nodes = new List<SkillNode>
    {
        // ---------- Bürger (rot): Nachfrage treibt alles an, erzeugt aber Abfall ----------
        new SkillNode
        {
            id = SkillId.Nachfrage, tree = TradeCatalog.CustomerType.Citizen, tier = 1, cost = 1,
            title = "Nachfrage", effect = "+15% Erlös"
        },
        new SkillNode
        {
            id = SkillId.Massenproduktion, tree = TradeCatalog.CustomerType.Citizen, tier = 1, cost = 1,
            title = "Massenproduktion", effect = "+20% Maschinentempo"
        },
        new SkillNode
        {
            id = SkillId.Kaufrausch, tree = TradeCatalog.CustomerType.Citizen, tier = 2, cost = 2,
            title = "Kaufrausch", effect = "+4 G je Verkauf"
        },
        new SkillNode
        {
            id = SkillId.Bevoelkerungswachstum, tree = TradeCatalog.CustomerType.Citizen, tier = 2, cost = 2,
            title = "Bevölkerung", effect = "+1 Inventarplatz"
        },
        new SkillNode
        {
            id = SkillId.Wegwerfgesellschaft, tree = TradeCatalog.CustomerType.Citizen, tier = 3, cost = 3,
            title = "Wegwerfkultur", effect = "+35% Erlös",
            drawback = "+50% neue Kästen (Müll)"
        },

        // ---------- Politiker (blau): Regeln biegen, bis es kippt ----------
        new SkillNode
        {
            id = SkillId.Steuersenkung, tree = TradeCatalog.CustomerType.Politician, tier = 1, cost = 1,
            title = "Steuersenkung", effect = "-12% Einkauf"
        },
        new SkillNode
        {
            id = SkillId.Buerokratieabbau, tree = TradeCatalog.CustomerType.Politician, tier = 1, cost = 1,
            title = "Bürokratieabbau", effect = "+25% Kundengeduld"
        },
        new SkillNode
        {
            id = SkillId.Subvention, tree = TradeCatalog.CustomerType.Politician, tier = 2, cost = 2,
            title = "Subvention", effect = "+1 Fabriklager"
        },
        new SkillNode
        {
            id = SkillId.Lobbyismus, tree = TradeCatalog.CustomerType.Politician, tier = 2, cost = 2,
            title = "Lobbyismus", effect = "+25% Erlös"
        },
        new SkillNode
        {
            id = SkillId.Korruption, tree = TradeCatalog.CustomerType.Politician, tier = 3, cost = 3,
            title = "Korruption", effect = "+2 Ruf, -40% neue Kästen",
            drawback = "+15% Einkaufspreise (Schmiergeld)"
        },

        // ---------- Unternehmer (grün): Effizienz bis zum Monopol ----------
        new SkillNode
        {
            id = SkillId.Einkaufsmacht, tree = TradeCatalog.CustomerType.Entrepreneur, tier = 1, cost = 1,
            title = "Einkaufsmacht", effect = "-15% Einkauf"
        },
        new SkillNode
        {
            id = SkillId.Logistik, tree = TradeCatalog.CustomerType.Entrepreneur, tier = 1, cost = 1,
            title = "Logistik", effect = "+20% Balltempo"
        },
        new SkillNode
        {
            id = SkillId.Lagerhaltung, tree = TradeCatalog.CustomerType.Entrepreneur, tier = 2, cost = 2,
            title = "Lagerhaltung", effect = "+1 Inventarplatz"
        },
        new SkillNode
        {
            id = SkillId.Automatisierung, tree = TradeCatalog.CustomerType.Entrepreneur, tier = 2, cost = 2,
            title = "Automatisierung", effect = "+30% Maschinentempo"
        },
        new SkillNode
        {
            id = SkillId.Monopol, tree = TradeCatalog.CustomerType.Entrepreneur, tier = 3, cost = 3,
            title = "Monopol", effect = "-30% Einkauf, +20% Erlös",
            drawback = "-20% Kundengeduld"
        }
    };

    public static SkillNode Find(SkillId id) => Nodes.Find(n => n.id == id);

    // Alle Knoten eines Astes, nach Stufe sortiert (Reihenfolge wie oben definiert)
    public static List<SkillNode> NodesOf(TradeCatalog.CustomerType tree) =>
        Nodes.FindAll(n => n.tree == tree);
}
