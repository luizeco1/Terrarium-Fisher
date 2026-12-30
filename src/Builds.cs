// The builds you can follow, how far you are with one, and what to do next. The tab that shows them is in BuildsTab.cs.
using System;
using System.Collections.Generic;
using System.Linq;

// What the running game says about you and your world.
public class Belongings
{
    public string Character = "", World = ""; public int Life; public bool Hardmode, Crimson, Expert; // Expert: or Master, where bosses leave Treasure Bags
    public Dictionary<int, int> Items = new Dictionary<int, int>();  // carried, worn or in a personal chest
    public HashSet<string> Beaten = new HashSet<string>();          // the game's own names, such as downedBoss1
    public int Of(Item i) { int n; return Items.TryGetValue(i.Id, out n) ? n : 0; }
}

// A stretch of the game with its own gear, up to a boss.
public class Step
{
    public string Name, Gear, Set = ""; public int Life; public bool All; public string[] Beaten = new string[0];
    public List<Boss> Bosses = new List<Boss>(); public List<string> Tips = new List<string>();
    public List<KeyValuePair<string, List<Item>>> Needs = new List<KeyValuePair<string, List<Item>>>();
    public Dictionary<string, List<Item>> Own = new Dictionary<string, List<Item>>();
    public override string ToString() { return Name; }
}

// One thing a step asks for. Any of the choices will do; Aim is the one to go for now.
public class Goal
{
    public string Label, Group; public List<Item> Choices; public Item Aim, Have; public bool Extra; // Extra: good to have, but nothing waits for it
    public bool Done { get { return Have != null; } }
    public double Near; public List<Need> Missing = new List<Need>(); // how much of what Aim is made of is there, and what isn't
    public bool Ready { get { return !Done && Missing.Count == 0 && Near >= 1; } }
}

public class Builds
{
    public readonly List<Step> Steps = new List<Step>();
    readonly Wiki wiki; readonly Guide guide; readonly HashSet<int> corrupt = new HashSet<int>(), crimson = new HashSet<int>();
    readonly Dictionary<int, HashSet<int>> partsOf = new Dictionary<int, HashSet<int>>();

    public Builds(Wiki wiki, Guide guide)
    {
        this.wiki = wiki; this.guide = guide; Step s = null;
        foreach (string line in Wiki.Lines("builds.txt"))
        {
            int cut = line.IndexOf(' '); string key = line.Substring(0, cut), v = line.Substring(cut + 1).Trim();
            switch (key)
            {
                case "=": Steps.Add(s = new Step { Name = v }); break;
                case "gear": s.Gear = v; break;
                case "boss": s.Bosses = v.Split(';').Select(n => guide.Bosses.First(b => b.Name == n.Trim())).ToList(); break;
                case "beaten": s.All = v.StartsWith("all "); s.Beaten = v.Split(' ').Skip(1).ToArray(); break;
                case "life": s.Life = int.Parse(v); break;
                case "need": cut = v.IndexOf(':'); s.Needs.Add(new KeyValuePair<string, List<Item>>(v.Substring(0, cut), Named(v.Substring(cut + 1)))); break;
                case "set": s.Set = v; break;
                case "tip": s.Tips.Add(v); break;
                case "corruption": corrupt.UnionWith(Named(v).Select(i => i.Id)); break;
                case "crimson": crimson.UnionWith(Named(v).Select(i => i.Id)); break;
                default: s.Own[key] = Named(v); break;
            }
        }
    }

    List<Item> Named(string names)
    {
        return names.Split(';').Select(n => { Item i = wiki.Find(n.Trim()); if (i == null) throw new Exception("builds.txt: there is no item called " + n.Trim()); return i; }).ToList();
    }

    // ---- where you are

    static bool Over(Step s, Belongings b)
    {
        if (s.Beaten.Length == 0) return false; Func<string, bool> beat = n => n == "hardMode" ? b.Hardmode : b.Beaten.Contains(n);
        return s.All ? s.Beaten.All(beat) : s.Beaten.Any(beat);
    }

    // The step after the last boss that was beaten, so skipping an optional one doesn't hold you back. from: how far you moved on by yourself.
    public int At(Belongings b, int from, string role, HashSet<int> seen)
    {
        int at = b == null ? 0 : Steps.FindLastIndex(s => Over(s, b)) + 1;
        if (at == 0 && b != null && b.Life >= Steps[0].Life && Goals(Steps[0], role, b, seen).All(g => g.Done)) at = 1;
        return Math.Min(Steps.Count - 1, Math.Max(at, from));
    }

    // ---- what it asks for

    List<Item> List(Step s, string what)
    {
        List<Item> own; return s.Own.TryGetValue(what, out own) ? own : s.Bosses.Count == 0 ? new List<Item>() : guide.Gear(s.Bosses[0], what);
    }
    List<ArmorSet> Sets(Step s, string role)
    {
        return s.Set != "" ? Guide.Sets(wiki, s.Set) : guide.Armor(s.Bosses[0], role + ".armor");
    }

    // Things that get used up count while you have them. The rest, once seen, stays yours: it may be in a chest or standing in your house.
    static bool UsedUp(Item i) { return i.Get("ammo") > 0 || i.Is("cons") && i.Get("tile") == 0; }
    static bool Owned(Item i, Belongings b, HashSet<int> seen) { return b != null && b.Of(i) > 0 || !UsedUp(i) && seen.Contains(i.Id); }
    public static bool Keeps(Item i) { return !UsedUp(i); }

    // Everything that goes into an item, so whoever has Lightning Boots isn't sent for Hermes Boots.
    HashSet<int> PartsOf(Item i)
    {
        HashSet<int> all; if (partsOf.TryGetValue(i.Id, out all)) return all;
        partsOf[i.Id] = all = new HashSet<int>(); Recipe r = wiki.Main(i); if (r == null) return all;
        foreach (Need n in wiki.Versions(r).SelectMany(v => v.Needs)) foreach (int id in n.Others.Concat(new[] { n.Item.Id })) if (wiki.Items.ContainsKey(id) && all.Add(id)) all.UnionWith(PartsOf(wiki.Items[id]));
        return all;
    }

    Item Has(IEnumerable<Item> choices, Belongings b, HashSet<int> seen, bool parts)
    {
        List<Item> all = choices.ToList(); Item i = all.FirstOrDefault(x => Owned(x, b, seen)); if (i != null || !parts) return i;
        HashSet<int> want = new HashSet<int>(all.Where(x => !UsedUp(x)).Select(x => x.Id)); IEnumerable<int> mine = b == null ? seen : seen.Concat(b.Items.Keys);
        return mine.Distinct().Where(wiki.Items.ContainsKey).Select(id => wiki.Items[id]).FirstOrDefault(x => (x.Is("acc") || x.Weapon || x.Armor) && PartsOf(x).Overlaps(want));
    }

    bool OnlyInBags(Item i) { List<Source> all = wiki.Sources(i); return all.Count > 0 && all.All(s => s.Kind == "bag" && s.Who.Contains("Treasure Bag")) && wiki.Place(i) == null && wiki.Recipes(i).Count == 0; }

    // role: "melee", "ranged", "magic" or "summoner".
    public List<Goal> Goals(Step s, string role, Belongings b, HashSet<int> seen)
    {
        List<Goal> all = new List<Goal>(); List<Step> later = Steps.Skip(Steps.IndexOf(s) + 1).ToList(); bool early = Steps.IndexOf(s) <= Steps.FindIndex(x => x.Beaten.Contains("hardMode"));
        Func<Item, bool> here = i => b == null || (b.Expert || !OnlyInBags(i)) && (!early || !(b.Crimson ? corrupt : crimson).Contains(i.Id));
        Action<string, string, List<Item>, IEnumerable<Item>, bool> add = (label, group, choices, better, extra) =>
        {
            if (choices.Any(here)) choices = choices.Where(here).ToList(); if (choices.Count == 0) return;
            Goal g = new Goal { Label = label, Group = group, Choices = choices, Extra = extra, Have = Has(choices, b, seen, !extra) ?? Has(better, b, seen, false) };
            foreach (Item i in choices)
            {
                List<Need> missing; double near = Near(i, b, out missing);
                if (g.Aim == null || near > g.Near + 1e-9) { g.Aim = i; g.Near = near; g.Missing = missing; }
            }
            all.Add(g);
        };
        foreach (KeyValuePair<string, List<Item>> n in s.Needs) add(n.Key, "Tools", n.Value, new Item[0], false);
        add("Weapon", "Weapon", List(s, role + ".weapons"), later.SelectMany(x => List(x, role + ".weapons")), false);
        add("Ammo", "Weapon", List(s, role + ".ammo"), new Item[0], true);

        List<ArmorSet> sets = Sets(s, role).Where(x => x.Pieces.All(here)).ToList(), above = later.SelectMany(x => Sets(x, role)).ToList();
        if (sets.Count > 0)
        {
            // the set you have most of, or are closest to
            List<Need> skip; ArmorSet set = sets.OrderByDescending(x => x.Pieces.Count(i => Owned(i, b, seen))).ThenByDescending(x => x.Pieces.Sum(i => Near(i, b, out skip))).First();
            foreach (string part in new[] { "head", "body", "legs" }) foreach (Item i in set.Pieces.Where(x => x.Is(part))) add(i.Is("head") ? "Head" : i.Is("body") ? "Body" : "Legs", "Armor", new List<Item> { i }, sets.Concat(above).SelectMany(x => x.Pieces).Where(x => x.Is(part)), false);
        }
        List<Item> worn = List(s, role + ".accessories").Where(here).Take(2).ToList(); worn.AddRange(List(s, "all.accessories").Where(i => here(i) && !worn.Contains(i)).Take(5 - worn.Count).ToList()); // there's room for five
        foreach (Item i in worn) add("Accessory", "Accessories", new List<Item> { i }, new Item[0], false);
        foreach (Item i in List(s, "all.buffs").Concat(List(s, role + ".buffs")).Distinct()) add("Potion", "Potions", new List<Item> { i }, new Item[0], true);
        if (b != null) Share(all, b);
        return all;
    }

    // The same bars can't become a helmet and a breastplate, so whatever can be made first takes its materials off the pile.
    void Share(List<Goal> all, Belongings b)
    {
        Dictionary<int, int> pile = new Dictionary<int, int>(b.Items);
        foreach (bool extra in new[] { false, true })
        {
            List<Goal> open = all.Where(x => x.Extra == extra && !x.Done).ToList();
            foreach (Goal g in open.Where(x => x.Ready).ToList()) { Dictionary<int, int> left = new Dictionary<int, int>(pile); g.Near = Near(g.Aim, left, out g.Missing); if (g.Ready) pile = left; }
            foreach (Goal g in open.Where(x => !x.Ready)) g.Near = Near(g.Aim, new Dictionary<int, int>(pile), out g.Missing); // from what the others leave
        }
    }

    // ---- how close something is

    // The share of its materials that's there, from 0 to 1. Things without a recipe are either there or not.
    public double Near(Item i, Belongings b, out List<Need> missing)
    {
        missing = new List<Need>(); return b == null ? 0 : Near(i, new Dictionary<int, int>(b.Items), out missing);
    }

    // Takes what it would use out of stock.
    double Near(Item i, Dictionary<int, int> stock, out List<Need> missing)
    {
        missing = new List<Need>(); if (wiki.Main(i) == null) return 0;
        stock.Remove(i.Id); Dictionary<int, int> lack = new Dictionary<int, int>();
        double near = Take(wiki.Main(i), 1, stock, lack, new HashSet<int> { i.Id });
        missing = lack.Select(p => new Need { Item = wiki.Items[p.Key], Count = p.Value }).OrderByDescending(n => n.Count).ToList(); return missing.Count == 0 ? 1 : Math.Min(near, .99);
    }

    double Take(Recipe r, int times, Dictionary<int, int> stock, Dictionary<int, int> lack, HashSet<int> above)
    {
        double sum = 0;
        foreach (Need n in r.Needs)
        {
            int want = n.Count * times, left = want;
            foreach (int id in new[] { n.Item.Id }.Concat(n.Others).Distinct()) { int have; if (left == 0 || !stock.TryGetValue(id, out have)) continue; int used = Math.Min(have, left); stock[id] = have - used; left -= used; }
            double part = want == 0 ? 1 : (double)(want - left) / want;
            if (left > 0)
            {
                Recipe below = above.Count > 12 ? null : wiki.Main(n.Item);
                if (below == null || !above.Add(n.Item.Id)) { int old; lack.TryGetValue(n.Item.Id, out old); lack[n.Item.Id] = old + left; }
                else { part += (1 - part) * Take(below, (left + below.Count - 1) / below.Count, stock, lack, above); above.Remove(n.Item.Id); }
            }
            sum += part;
        }
        return r.Needs.Count == 0 ? 1 : sum / r.Needs.Count;
    }

    // ---- what to do next

    static readonly string[] Order = { "Tools", "Weapon", "Armor", "Accessories", "Potions" };

    // What can be made now, then what's closest, then what takes a trip. Extras only come up when they can be made or everything else is there.
    public List<Goal> Next(List<Goal> goals, bool hardmode)
    {
        List<Goal> open = goals.Where(g => !g.Done && (hardmode || wiki.Hardmode(g.Aim) != true)).ToList(); bool rest = open.All(g => g.Extra);
        return open.Where(g => g.Ready || !g.Extra || rest).OrderBy(g => g.Ready ? g.Extra ? 1 : 0 : 2).ThenByDescending(g => g.Ready ? 0 : Math.Round(g.Near, 2)).ThenBy(g => Array.IndexOf(Order, g.Group)).ToList();
    }

    // One tip in words. {Item} becomes a link.
    public string Say(Goal g)
    {
        Recipe r = wiki.Main(g.Aim); string name = "{" + g.Aim.Name + "}";
        if (g.Ready) return "Make " + name + " " + wiki.At(r) + ". You have everything it needs.";
        if (g.Missing.Count == 0) return "Get " + name + ". " + Where(g.Aim);
        string need = string.Join(", ", g.Missing.Take(3).Select(n => n.Count + " {" + n.Item.Name + "}")) + (g.Missing.Count > 3 ? " and " + (g.Missing.Count - 3) + " more" : "");
        return "For " + name + " you still need " + need + ". " + Where(g.Missing[0].Item);
    }

    public string Place(Item i) { Recipe r = wiki.Main(i); return r == null ? "by hand" : wiki.At(r); }

    // The best way to get something, in a sentence.
    public string Where(Item i)
    {
        string place = wiki.Place(i); if (place != null) return "{" + i.Name + "}: " + place;
        Source s = wiki.Sources(i).OrderBy(x => x.Kind == "shop" ? 0 : x.Kind == "drop" ? 1 : x.Kind == "fish" ? 2 : 3).ThenByDescending(x => x.Chance).FirstOrDefault();
        if (s != null) switch (s.Kind)
        {
            case "shop": return "The " + s.Who + " sells {" + i.Name + "}" + (s.Detail == "" ? "." : ": " + s.Detail + ".");
            case "drop": return (s.Who == "Any enemy" ? "Any enemy" : s.Who) + " drops {" + i.Name + "} (" + Wiki.Percent(s.Chance).ToLower() + ")" + (s.Npc == null || string.IsNullOrEmpty(s.Npc.Where) ? "." : ". Found here: " + s.Npc.Where + ".");
            case "fish": return "Fish for {" + i.Name + "}" + (s.Detail == "" ? "." : ": " + s.Detail + ".");
            case "quest": return "The " + s.Who + " gives {" + i.Name + "} for his quests.";
            case "bag": return "{" + i.Name + "} comes from " + s.Who + ".";
            default: return "Throw {" + s.Who + "} into Shimmer to get {" + i.Name + "}.";
        }
        Recipe r = wiki.Main(i) ?? wiki.Recipes(i).FirstOrDefault(); return r != null ? "Make {" + i.Name + "} " + wiki.At(r) + "." : "Its page in the wiki says more.";
    }
}
