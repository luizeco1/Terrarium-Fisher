// The Builds tab: a build for each class, followed from the first day to the end of the game.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

public class BuildsTab
{
    static readonly int[] Icons = { 368, 98, 165, 1157 }; // Excalibur, Minishark, Water Bolt, Pygmy Staff
    readonly Hub hub; readonly Builds builds; readonly BossStage scene = new BossStage(); readonly Leaf leaf; readonly StackPanel list; readonly List<Button> rows = new List<Button>(); readonly List<CheckBox> ticks = new List<CheckBox>();
    Belongings now; HashSet<int> seen = new HashSet<int>(); int role = -1, shown = -1, played = -1, barStep = -1, barRole = -1; string looked = "", who = "", world = "";

    public Builds Builds { get { return builds; } }
    public event Action<Belongings, int, string, List<Goal>, bool> Followed = delegate { };
    void Tell(bool quiet) { int at = At; Followed(now, at, Role, now == null ? null : builds.Goals(builds.Steps[at], Role, now, seen), quiet); }

    public BuildsTab(Hub hub)
    {
        this.hub = hub; builds = new Builds(hub.Wiki, hub.Guide); hub.Get<Border>("BuildHost").Child = scene; scene.Arrived += (earth, color) => hub.Dress("BuildsPage", "BuildGround", earth, color);
        leaf = new Leaf(hub, hub.Get<StackPanel>("BuildBody")); list = hub.Get<StackPanel>("BuildList");
        role = Math.Max(0, Array.IndexOf(Guide.Classes, Saved("build"))); who = Saved("build.who"); world = Saved("build.world"); Remember();
        hub.Refreshed += delegate { played = -1; if (Open) Draw(false); };
    }

    bool Open { get { return hub.Get<FrameworkElement>("BuildsPage").Visibility == Visibility.Visible; } }
    string Role { get { return Guide.Classes[role].ToLowerInvariant(); } }
    string Saved(string key) { string s; return hub.Stats.Other.TryGetValue(key, out s) ? s : ""; }

    // What was seen belongs to the character, how far you are also to the world. Names may hold anything, so they're escaped.
    string SeenKey { get { return "build.seen." + Uri.EscapeDataString(who); } }
    string AtKey { get { return "build.at." + Uri.EscapeDataString(who) + "." + Uri.EscapeDataString(world); } }
    void Remember() { int n; seen = new HashSet<int>(Saved(SeenKey).Split(',').Select(x => int.TryParse(x, out n) ? n : 0).Where(x => x > 0)); }
    int Reached { get { int n; return int.TryParse(Saved(AtKey), out n) ? Math.Max(0, Math.Min(builds.Steps.Count - 1, n)) : 0; } }
    int At { get { return builds.At(now, Reached, Role, seen); } }
    void Keep() { hub.Stats.Other[SeenKey] = string.Join(",", seen.OrderBy(i => i)); hub.Stats.Other[AtKey] = At.ToString(); hub.Stats.Other["build.who"] = who; hub.Stats.Other["build.world"] = world; }

    public void Shown() { shown = -1; Draw(true); }

    // The game was read again. null: no world is open; what was known stays on the page.
    public void Look(Belongings b)
    {
        if (b == null) { looked = ""; if (now != null) { now = null; Tell(true); if (Open) Draw(false); } return; }
        string s = b.Character + "\n" + b.World + "\n" + b.Life + b.Hardmode + b.Crimson + string.Join(",", b.Beaten.OrderBy(x => x)) + string.Join(",", b.Items.OrderBy(p => p.Key).Select(p => p.Key + ":" + p.Value));
        if (s == looked) return; looked = s; now = b;
        if (who != b.Character || world != b.World) { who = b.Character; world = b.World; shown = -1; Remember(); }
        seen.UnionWith(b.Items.Keys.Where(hub.Wiki.Items.ContainsKey).Select(i => hub.Wiki.Items[i]).Where(i => Builds.Keeps(i) && (i.Weapon || i.Tool || i.Armor || i.Is("acc") || i.Get("tile") > 0 || i.Kind == "Item")).Select(i => i.Id));
        int before = Reached; Keep(); if (At != before) shown = -1;
        Tell(false);
        if (Open) Draw(false);
    }

    void List()
    {
        list.Children.Clear(); rows.Clear();
        for (int n = 0; n < Guide.Classes.Length; n++)
        {
            int c = n; DockPanel d = new DockPanel { Margin = new Thickness(8, 7, 6, 7) }; Image im = Hub.Picture(hub.Pictures.Item(Icons[n]), 34, 32); im.Margin = new Thickness(0, 0, 11, 0); d.Children.Add(im);
            StackPanel words = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; words.Children.Add(hub.Words(Guide.Classes[n], 15, null, n == role)); if (n == role) words.Children.Add(hub.Words("Following", 12, "Gold")); d.Children.Add(words);
            Button row = new Button { Style = (Style)hub.Window.FindResource("Caption"), Width = double.NaN, Height = double.NaN, Content = d, Cursor = System.Windows.Input.Cursors.Hand, Foreground = (Brush)hub.Window.FindResource("Text"), Template = (ControlTemplate)hub.Window.FindResource("BossRow") };
            if (n == role) row.SetResourceReference(Control.BackgroundProperty, "Raised"); else row.Background = Brushes.Transparent;
            AutomationProperties.SetName(row, Guide.Classes[n] + (n == role ? ", following" : "")); row.Click += delegate { Follow(c); }; rows.Add(row); list.Children.Add(row);
        }
    }

    public void Follow(int c) { if (c == role) return; role = c; hub.Stats.Other["build"] = Guide.Classes[c]; hub.Save(); shown = -1; Tell(true); Draw(true); }
    public void Show(int step) { shown = step; Draw(true); }

    public ImageSource Face(Step s) { return s.Bosses.Count == 0 ? hub.Pictures.Item(hub.Wiki.Find("Work Bench").Id) : hub.Look(s.Bosses[0]) ?? (s.Bosses[0].Summon == null ? null : hub.Pictures.Item(s.Bosses[0].Summon.Id)); }

    // Every step in order: done ones faded, the current one in gold.
    UIElement Trail(int at)
    {
        WrapPanel w = new WrapPanel();
        for (int n = 0; n < builds.Steps.Count; n++)
        {
            int to = n; Step s = builds.Steps[n]; Border knot = new Border { Width = 38, Height = 38, CornerRadius = new CornerRadius(19), BorderThickness = new Thickness(2), Child = Hub.Picture(Face(s), 26, 26), Opacity = n < at ? .5 : 1 };
            knot.SetResourceReference(Border.BackgroundProperty, n == shown ? "Raised" : "Bed"); knot.SetResourceReference(Border.BorderBrushProperty, n == at ? "Gold" : n == shown ? "Line" : "Raised");
            Button b = new Button { Style = (Style)hub.Window.FindResource("Caption"), Template = (ControlTemplate)hub.Window.FindResource("BossRow"), Width = 42, Height = 42, Margin = new Thickness(0, 0, 4, 4), Content = knot, Background = Brushes.Transparent, Cursor = System.Windows.Input.Cursors.Hand, ToolTip = s.Name + (n < at ? ", done" : n == at ? ", you're here" : "") };
            AutomationProperties.SetName(b, (string)b.ToolTip); b.Click += delegate { Show(to); }; w.Children.Add(b);
        }
        return w;
    }

    void Draw(bool moved)
    {
        int at = At; if (shown < 0) shown = at; Step s = builds.Steps[shown]; List(); hub.Here = null;
        List<Goal> goals = builds.Goals(s, Role, now, seen), main = goals.Where(g => !g.Extra).ToList(); int done = main.Count(g => g.Done);
        hub.Get<TextBlock>("BuildName").Text = Guide.Classes[role] + ": " + s.Name; hub.Get<TextBlock>("BuildStep").Text = "Step " + (shown + 1) + " of " + builds.Steps.Count + (shown < at ? ", done" : shown == at ? ", you're here" : "") + ". " + done + " of " + main.Count + " ready";
        Fill(done, main.Count);
        hub.Get<TextBlock>("BuildAbout").Text = now != null ? "Following " + now.Character + " in " + now.World + "." : "Open Terraria and enter your world, and this keeps up with you by itself.";
        if (played != shown && hub.Pictures.Loader != null) { played = shown; if (s.Bosses.Count == 0) scene.Show(hub.Atlas.Biomes[0], hub.Wiki, hub.Pictures.Loader); else scene.Show(s.Bosses[0], hub.Pictures.Loader, s.Bosses[0].Icon == null ? null : hub.Pictures.ItemSprite(s.Bosses[0].Icon.Id)); }

        leaf.Body.Children.Clear(); ticks.Clear(); leaf.Add(Trail(at));
        List<Goal> next = builds.Next(goals, now != null ? now.Hardmode : shown > builds.Steps.FindIndex(x => x.Beaten.Contains("hardMode"))); bool ready = main.All(g => g.Done);
        if (ready && s.Bosses.Count > 0) leaf.Note("Next", s.Beaten.Length == 0 ? "You have everything this build asks for." : "You're ready for " + string.Join(" or ", s.Bosses.Select(b => b.Name)) + ". Read how to win before you start.");
        else if (now != null && s.Life > now.Life && !next.Any(g => g.Ready)) leaf.Note("Next", "You have " + now.Life + " health. Look for {Life Crystal} underground: each one adds 20. Aim for " + s.Life + ".");
        else if (next.Count > 0) { leaf.Note("Next", builds.Say(next[0])); next.RemoveAt(0); }
        if (s.Bosses.Count > 0 && s.Beaten.Length > 0) { WrapPanel doors = Leaf.Wrap(s.Bosses.Select(b => (UIElement)hub.Door(b, "How to beat it"))); doors.Margin = new Thickness(0, 10, 0, 0); leaf.Add(doors); }
        if (next.Count > 0) leaf.Points("After that", next.Take(3).Select(builds.Say).ToList());

        foreach (IGrouping<string, Goal> g in goals.GroupBy(x => x.Group)) { leaf.Head(g.Key); if (g.Key == "Potions") leaf.Add(Leaf.Wrap(g.Select(x => (UIElement)hub.Chip(x.Have ?? x.Aim, null, State(x))))); else foreach (Goal x in g) leaf.Add(Row(x)); }
        leaf.Points("Good to know", s.Tips);

        if (shown == at && at < builds.Steps.Count - 1) { Button on = hub.Quiet("Move on to " + builds.Steps[at + 1].Name, delegate { hub.Stats.Other[AtKey] = (at + 1).ToString(); hub.Save(); shown = -1; Tell(true); Draw(true); }); on.HorizontalAlignment = HorizontalAlignment.Left; on.Margin = new Thickness(0, 24, 0, 0); leaf.Add(on); }
        if (!moved) return; hub.Get<ScrollViewer>("BuildScroll").ScrollToTop(); Hub.Arrive(leaf.Body, 0, 10); Hub.Arrive(hub.Get<StackPanel>("BuildWords"), -12, 0);
    }

    // One piece for each thing the step asks for. A piece that was just earned fades in.
    void Fill(int done, int all)
    {
        System.Windows.Controls.Primitives.UniformGrid bar = hub.Get<System.Windows.Controls.Primitives.UniformGrid>("BuildBar"); int had = barStep == shown && barRole == role ? bar.Children.OfType<Border>().Count(x => x.Tag != null) : all; barStep = shown; barRole = role;
        bar.Children.Clear(); AutomationProperties.SetName(bar, done + " of " + all + " ready");
        for (int n = 0; n < all; n++)
        {
            Border piece = new Border { Margin = new Thickness(n == 0 ? 0 : 1, 0, n == all - 1 ? 0 : 1, 0), CornerRadius = new CornerRadius(1), Tag = n < done ? "on" : null }; piece.SetResourceReference(Border.BackgroundProperty, n < done ? "Gold" : "Raised");
            bar.Children.Add(piece); if (n < done && n >= had) piece.BeginAnimation(UIElement.OpacityProperty, Hub.Tween(0, 1, .4));
        }
    }

    static string State(Goal g) { return g.Done ? "you have it" : g.Ready ? "you can make it now" : g.Near >= .005 ? (int)(g.Near * 100) + "% of the materials" : "missing"; }

    // Ticks itself for what the game shows. Chests in the world can't be read, so what's in them is ticked by hand.
    CheckBox Tick(Goal g, Item i)
    {
        bool there = now != null && now.Of(i) > 0, hand = !there && Builds.Keeps(i); int n = ticks.Count;
        CheckBox c = new CheckBox { Style = (Style)hub.Window.FindResource("Tick"), IsChecked = g.Done, IsEnabled = hand, Margin = new Thickness(-6, 0, 8, 6), VerticalAlignment = VerticalAlignment.Center };
        c.ToolTip = there ? "The app sees it on you" : !hand ? "This ticks itself while you carry it" : g.Done ? "Untick it if you don't have it anymore" : "Tick it if you have it in a chest";
        AutomationProperties.SetName(c, i.Name + ", " + State(g)); c.Click += delegate { if (g.Done) seen.Remove(i.Id); else seen.Add(i.Id); Keep(); hub.Save(); Tell(true); Draw(false); if (n < ticks.Count) ticks[n].Focus(); };
        ticks.Add(c); return c;
    }

    UIElement Row(Goal g)
    {
        DockPanel d = new DockPanel { Margin = new Thickness(0, 0, 0, 2) }; d.Children.Add(Tick(g, g.Have ?? g.Aim)); TextBlock label = hub.Words(g.Label, 14, "Muted"); label.Width = 92; label.VerticalAlignment = VerticalAlignment.Center; label.Margin = new Thickness(0, 0, 0, 6); d.Children.Add(label);
        Item i = g.Have ?? g.Aim; WrapPanel w = new WrapPanel(); w.Children.Add(hub.Chip(i)); TextBlock t = hub.Words(State(g), 14, g.Done || g.Ready ? "Gold" : "Muted", g.Ready); t.VerticalAlignment = VerticalAlignment.Center; t.Margin = new Thickness(6, 0, 14, 6); w.Children.Add(t);
        if (!g.Done && g.Choices.Count > 1) { TextBlock or = hub.Words("or " + string.Join(", ", g.Choices.Where(x => x != g.Aim).Take(4).Select(x => x.Name)), 13, "Muted"); or.VerticalAlignment = VerticalAlignment.Center; or.Margin = new Thickness(6, 0, 0, 6); w.Children.Add(or); }
        d.Children.Add(w); return d;
    }
}
