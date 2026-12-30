using System;
using System.Collections.Generic;
using System.Linq;

public class Drop { public int Slot, Id; public double Dx, Dy; }

public class Notice { public string Key, Title, Text; public object Of; public bool Loud; }

public class Notices
{
    const double Reach = 150;
    static readonly TimeSpan Streak = TimeSpan.FromMinutes(5);
    readonly Wiki wiki; readonly Builds builds;
    readonly HashSet<int> had = new HashSet<int>(), offered = new HashSet<int>(); readonly HashSet<string> lying = new HashSet<string>();
    readonly Dictionary<int, int> caught = new Dictionary<int, int>(); readonly Dictionary<int, DateTime> when = new Dictionary<int, DateTime>();
    HashSet<int> wanted = new HashSet<int>(); Belongings last; string following; int step; bool ground;

    public Notices(Wiki wiki, Builds builds) { this.wiki = wiki; this.builds = builds; }

    public List<Notice> Look(Belongings b, int at, string role, List<Goal> goals, bool quiet)
    {
        List<Notice> say = new List<Notice>();
        if (b == null) { last = null; ground = false; lying.Clear(); had.Clear(); offered.Clear(); wanted.Clear(); return say; }

        string now = b.Character + "\n" + b.World + "\n" + role;
        if (last == null || now != following) { had.Clear(); offered.Clear(); quiet = true; }
        List<Goal> main = goals.Where(g => !g.Extra).ToList(), can = builds.Next(goals, b.Hardmode).Where(g => g.Ready && !g.Extra && !offered.Contains(g.Aim.Id)).ToList();
        if (!quiet && at > step) say.Add(Moved(at));
        else if (!quiet)
        {
            int done = main.Count(g => g.Done); string rest = done == main.Count ? "Everything for this step is ready" : done + " of " + main.Count + " ready for this step";
            foreach (Item i in main.Where(g => g.Done).Select(g => g.Have).Distinct().Where(i => b.Of(i) > 0 && last.Of(i) == 0 && !had.Contains(i.Id))) say.Add(new Notice { Key = Key(i), Of = i, Title = "You got " + i.Name, Text = rest, Loud = true });
            foreach (Goal g in can) { string place = builds.Place(g.Aim); say.Add(new Notice { Key = Key(g.Aim), Of = g.Aim, Title = "You can make " + g.Aim.Name, Text = char.ToUpper(place[0]) + place.Substring(1), Loud = true }); }
        }
        if (quiet) had.Clear();
        had.UnionWith(main.Where(g => g.Done).Select(g => g.Have.Id)); offered.UnionWith(can.Select(g => g.Aim.Id));
        wanted = new HashSet<int>(main.Where(g => !g.Done).SelectMany(g => g.Choices).Select(i => i.Id));
        last = b; following = now; step = at; return say;
    }

    Notice Moved(int at)
    {
        Step next = builds.Steps[at]; return new Notice { Key = "step", Of = next, Title = "Step done: " + builds.Steps[at - 1].Name, Text = "Next is " + next.Name + ", step " + (at + 1) + " of " + builds.Steps.Count, Loud = true };
    }

    public List<Notice> Dropped(List<Drop> drops)
    {
        List<Notice> say = new List<Notice>(); if (drops == null || last == null) return say;
        lying.IntersectWith(drops.Select(Name));
        if (!ground) { ground = true; lying.UnionWith(drops.Select(Name)); return say; }
        foreach (IGrouping<int, Drop> same in drops.Where(d => wanted.Contains(d.Id) && Far(d) <= Reach).GroupBy(d => d.Id))
        {
            if (!same.ToList().Select(d => lying.Add(Name(d))).ToList().Contains(true)) continue;
            Item i = wiki.Items[same.Key]; say.Add(new Notice { Key = Key(i), Of = i, Title = i.Name + " dropped nearby", Text = "Your build needs it. " + Way(same.OrderBy(Far).First()), Loud = true });
        }
        return say;
    }

    public Notice Caught(int id, DateTime now)
    {
        Item i; if (!wiki.Items.TryGetValue(id, out i)) return null;
        DateTime before; if (!when.TryGetValue(id, out before) || now - before > Streak) caught[id] = 0;
        when[id] = now; int n = ++caught[id]; bool need = wanted.Contains(id);
        return new Notice { Key = Key(i), Of = i, Title = "Caught " + (n > 1 ? n + " " : "") + i.Name, Text = need ? "Your build needs it" : "Fishing", Loud = need };
    }

    public Notice Fishing(bool on, string what)
    {
        return new Notice { Key = "fishing", Of = wiki.Find("Golden Fishing Rod"), Title = on ? "Started auto fishing" : "Stopped auto fishing", Text = on ? "Fishing for " + what + ". Press F6 to stop" : what == null ? "Press F6 to start again" : what.Trim('*', ' ', '.') };
    }

    static string Key(Item i) { return "item " + i.Id; }
    static string Name(Drop d) { return d.Slot + ":" + d.Id; }
    static double Far(Drop d) { return Math.Max(Math.Abs(d.Dx), Math.Abs(d.Dy)); }

    static string Way(Drop d)
    {
        int far = (int)Math.Round(Far(d)); if (far < 3) return "Right next to you";
        return far + " blocks " + (Math.Abs(d.Dy) > Math.Abs(d.Dx) ? d.Dy < 0 ? "above you" : "below you" : d.Dx < 0 ? "to the left" : "to the right");
    }
}
