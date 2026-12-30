// The window and its Fishing tab. Window.xaml holds the layout; the other tabs have a file each.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

public class ItemView : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler PropertyChanged = delegate { };
    bool chosen;
    public bool Chosen { get { return chosen; } set { chosen = value; PropertyChanged(this, new PropertyChangedEventArgs("Chosen")); } }
    public int Id { get; set; }
    public string Name { get; set; }
    public string Note { get; set; }
    public ImageSource Image { get; set; }
    public Sprite Sprite;
    public override string ToString() { return Name + (chosen ? ", chosen" : ""); } // read out by screen readers
}

public class MainWindow
{
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hwnd, int id, uint mods, uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hwnd, int id);

    class Row { public FrameworkElement Root; public TextBlock Count, Total; public ScaleTransform Bar; }

    public readonly Window Window;
    public readonly Pond Pond = new Pond();
    readonly Engine engine; readonly Hub hub; readonly HotkeysTab hotkeys; readonly WikiTab wiki; readonly BossesTab bosses; readonly BiomesTab biomes; readonly MobsTab mobs; readonly PeopleTab people; readonly EventsTab events; readonly BuildsTab builds; readonly Alerts alerts;
    readonly string savePath;
    readonly Stats stats = new Stats();
    readonly Dictionary<int, ItemView> items = new Dictionary<int, ItemView>();
    readonly Dictionary<int, Row> rows = new Dictionary<int, Row>();
    readonly Dictionary<string, TextBlock> numbers = new Dictionary<string, TextBlock>();
    List<ItemView> all = new List<ItemView>();
    static readonly int[] Shoal = { 2290, 2297, 2298, 2299, 2300, 2301, 2302, 2303, 2304, 2305, 2307, 2309, 2311, 2312, 2315, 2321 }; // the fish that leap in the pond
    View view = new View { Phase = Phase.Connecting };
    bool loading = true, saveFailed, keyTaken; DateTime lastTick;

    T Get<T>(string name) where T : class { return (T)Window.FindName(name); }
    RadioButton everything, some; readonly RadioButton[] tabs; readonly FrameworkElement[] pages; ItemView pressed; CheckBox enemies, stopAfter; TextBox search, activity; ListBox list;

    public MainWindow(Engine engine, string savePath)
    {
        this.engine = engine; this.savePath = savePath;
        using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Window.xaml")) Window = (Window)XamlReader.Load(s);
        Get<Border>("PondHost").Child = Pond;
        everything = Get<RadioButton>("Everything"); some = Get<RadioButton>("Some");
        enemies = Get<CheckBox>("Enemies"); stopAfter = Get<CheckBox>("StopAfter");
        search = Get<TextBox>("Search"); activity = Get<TextBox>("Activity"); list = Get<ListBox>("List");
        foreach (string n in new[] { "Bait left", "Caught", "Per hour", "Let go", "Lost" }) AddNumber(n);

        try { engine.Settings = stats.Load(savePath); }
        catch (Exception e) { AddActivity("Couldn't read your saved totals: " + e.Message); }
        everything.IsChecked = engine.Settings.Everything; some.IsChecked = !engine.Settings.Everything;
        enemies.IsChecked = engine.Settings.Enemies; stopAfter.IsChecked = engine.Settings.StopAfter;
        chosenLate.UnionWith(engine.Settings.Items); loading = false; ShowChosen();
        Hub.Swap(everything.IsChecked == true, Get<FrameworkElement>("EverythingPane"), Get<FrameworkElement>("SomePane"));

        RoutedEventHandler changed = delegate { Apply(); };
        foreach (RadioButton r in new[] { everything, some })
            r.Checked += delegate { Hub.Swap(everything.IsChecked == true, Get<FrameworkElement>("EverythingPane"), Get<FrameworkElement>("SomePane")); Apply(); };
        foreach (CheckBox c in new[] { enemies, stopAfter }) { c.Checked += changed; c.Unchecked += changed; }
        // A click or Space ticks an item; the list's own selection only marks where the keyboard is.
        list.PreviewMouseLeftButtonDown += (s, e) => pressed = Under(e);
        list.PreviewMouseLeftButtonUp += (s, e) => { ItemView i = Under(e); if (i != null && i == pressed) Toggle(i); pressed = null; };
        list.PreviewKeyDown += (s, e) =>
        {
            ItemView i = list.SelectedItem as ItemView;
            if (i != null && (e.Key == Key.Space || e.Key == Key.Enter)) { Toggle(i); e.Handled = true; }
        };
        Get<Button>("ClearChosen").Click += delegate { foreach (ItemView i in all) i.Chosen = false; chosenLate.Clear(); Apply(); };
        search.TextChanged += delegate { Filter(); };
        search.PreviewKeyDown += (s, e) =>
        {
            if (e.Key == Key.Down && list.Items.Count > 0)
            {
                if (list.SelectedIndex < 0) list.SelectedIndex = 0;
                list.ScrollIntoView(list.SelectedItem); list.UpdateLayout();
                ListBoxItem c = list.ItemContainerGenerator.ContainerFromItem(list.SelectedItem) as ListBoxItem;
                if (c != null) c.Focus();
                e.Handled = true;
            }
            else if (e.Key == Key.Escape) search.Clear();
        };
        RadioButton catches = Get<RadioButton>("CatchesTab");
        foreach (RadioButton r in new[] { catches, Get<RadioButton>("ActivityTab") })
            r.Checked += delegate { Hub.Swap(catches.IsChecked == true, Get<FrameworkElement>("CatchesPane"), activity); };

        Get<Button>("Main").Click += delegate { if (view.Fishing) engine.Toggle(); else engine.ShowGame(); };
        Get<Button>("Minimise").Click += delegate { Window.WindowState = WindowState.Minimized; };
        Get<Button>("Maximise").Click += delegate { Window.WindowState = Window.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized; };
        Get<Button>("CloseButton").Click += delegate { Window.Close(); };
        // A maximised borderless window hangs over the screen edges by its resize border.
        Window.StateChanged += delegate { Get<Grid>("Root").Margin = new Thickness(Window.WindowState == WindowState.Maximized ? 7 : 0); };
        Window.SourceInitialized += delegate { HookKey(); };
        Window.Closing += delegate { Save(); };

        Border resetBar = Get<Border>("ResetBar"); Button reset = Get<Button>("Reset");
        reset.Click += delegate { bool open = resetBar.Visibility != Visibility.Visible; Hub.Unfold(resetBar, open); if (open) Get<Button>("ResetSession").Focus(); };
        Get<Button>("ResetCancel").Click += delegate { Hub.Unfold(resetBar, false); reset.Focus(); };
        Get<Button>("ResetSession").Click += delegate { Reset(false); };
        Get<Button>("ResetAll").Click += delegate { Reset(true); };

        hub = new Hub { Window = Window, Stats = stats, Save = Save };
        string known; stats.Other.TryGetValue("game", out known); engine.KnownExe = known;
        hotkeys = new HotkeysTab(hub, engine); wiki = new WikiTab(hub); bosses = new BossesTab(hub); biomes = new BiomesTab(hub); mobs = new MobsTab(hub); people = new PeopleTab(hub); events = new EventsTab(hub); builds = new BuildsTab(hub); alerts = new Alerts(hub, engine, builds);
        tabs = new[] { "FishingTab", "HotkeysTab", "WikiTab", "BossesTab", "BiomesTab", "MobsTab", "PeopleTab", "EventsTab", "BuildsTab" }.Select(n => Get<RadioButton>(n)).ToArray();
        pages = new[] { "FishingPage", "HotkeysPage", "WikiPage", "BossesPage", "BiomesPage", "MobsPage", "PersonsPage", "EventsPage", "BuildsPage" }.Select(n => Get<FrameworkElement>(n)).ToArray();
        foreach (FrameworkElement p in pages) p.Margin = new Thickness(0, 0, 0, 38);
        for (int n = 0; n < tabs.Length; n++) { int at = n; tabs[n].Checked += delegate { ShowPage(at); }; }
        LabelTabs(); hub.Refreshed += LabelTabs; Window.SizeChanged += delegate { FitTabs(); };
        hub.Refreshed += delegate { Pictures p = hub.Pictures; System.Threading.ThreadPool.QueueUserWorkItem(delegate { Pond.Shoal = Shoal.Select(p.ItemSprite).Where(s => s != null).ToArray(); }); };
        hub.OpenItem = i => { Go(2); wiki.Open(i); };
        hub.OpenBoss = b => { Go(3); bosses.Open(b); };
        hub.OpenBiome = b => { Go(4); biomes.Open(b); };
        hub.OpenMob = m => { Go(5); mobs.Open(m); };
        hub.OpenPerson = p => { Go(6); people.Open(p); };
        hub.OpenAffair = a => { Go(7); events.Open(a); };
        Get<Button>("Status").Click += delegate { Go(0); };
        Window.PreviewKeyDown += (s, e) =>
        {
            if (Keyboard.Modifiers != ModifierKeys.Control || hotkeys.Listening) return;
            int n = e.Key - Key.D1; if (n < 0 || n >= tabs.Length) return;
            Go(n); e.Handled = true;
        };
        int first; string saved;
        if (stats.Other.TryGetValue("tab", out saved) && int.TryParse(saved, out first) && first > 0 && first < tabs.Length) Go(first);
        Window.Loaded += delegate { hub.FindGame(known); };
        double room = SystemParameters.WorkArea.Height; if (Window.Height > room) Window.Height = Math.Max(Window.MinHeight, room);

        engine.Log += t => Ui(() => AddActivity(t));
        engine.Changed += v => Ui(() => Render(v));
        engine.Items += l => Ui(() => SetItems(l));
        engine.Happened += (what, id) => Ui(() => { Happen(what, id); alerts.Happen(what, id); });
        engine.Switched += (on, what) => Ui(() => alerts.Switched(on, what));
        engine.Dropped += d => Ui(() => alerts.Dropped(d));
        engine.Carrying += (carried, slot) => Ui(() => { hub.Carried = carried; hotkeys.Carry(carried, slot); wiki.Carry(); });
        engine.Looked += b => Ui(() => builds.Look(b));

        DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        lastTick = DateTime.UtcNow;
        timer.Tick += delegate
        {
            DateTime now = DateTime.UtcNow;
            if (view.Fishing && view.Blocked == null) { stats.Seconds += Math.Min(5, (now - lastTick).TotalSeconds); ShowNumbers(); }
            lastTick = now;
        };
        timer.Start();
        ShowNumbers(); Render(view);
    }

    public void StartHotkeys() { hotkeys.Start(); }

    // ---- pages

    void Go(int page) { tabs[page].IsChecked = true; }

    void ShowPage(int page)
    {
        for (int n = 0; n < pages.Length; n++) if (n != page) pages[n].Visibility = Visibility.Collapsed;
        pages[page].Visibility = Visibility.Visible;
        pages[page].BeginAnimation(UIElement.OpacityProperty, Hub.Tween(0, 1, .2));
        stats.Other["tab"] = page.ToString();
        hotkeys.Listen(false); ShowStatus();
        if (page == 2) wiki.Shown(); else if (page == 3) bosses.Shown(); else if (page == 4) biomes.Shown(); else if (page == 5) mobs.Shown(); else if (page == 6) people.Shown(); else if (page == 7) events.Shown(); else if (page == 8) builds.Shown();
    }

    void LabelTabs()
    {
        string[] names = { "Fishing", "Hotkeys", "Wiki", "Bosses", "Biomes", "Mobs", "NPCs", "Events", "Builds" }; int[] icons = { 2294, 1326, 149, 43, hub.Wiki.Find("World Globe").Id, hub.Wiki.Find("Zombie Banner").Id, hub.Wiki.Find("Wooden Door").Id, hub.Wiki.Find("Bloody Tear").Id, hub.Wiki.Find("Molten Breastplate").Id };
        for (int n = 0; n < tabs.Length; n++)
        {
            StackPanel p = new StackPanel { Orientation = Orientation.Horizontal };
            BitmapSource b = hub.Pictures.Item(icons[n]);
            if (b != null) { Image i = Hub.Picture(b, 24, 24); i.Margin = new Thickness(0, 0, 6, 0); p.Children.Add(i); }
            p.Children.Add(new TextBlock { Text = names[n], VerticalAlignment = VerticalAlignment.Center });
            tabs[n].Content = p; tabs[n].ToolTip = "Ctrl+" + (n + 1);
        }
        FitTabs();
    }

    // In a narrow window the tabs go without pictures, so the fishing status keeps its place.
    void FitTabs()
    {
        foreach (RadioButton t in tabs) { StackPanel p = t.Content as StackPanel; if (p != null && p.Children.Count > 1) p.Children[0].Visibility = Window.ActualWidth < 1060 ? Visibility.Collapsed : Visibility.Visible; }
    }

    // On the other tabs, the title bar keeps showing how the fishing goes.
    void ShowStatus()
    {
        Button b = Get<Button>("Status");
        b.Visibility = view.Fishing && tabs[0].IsChecked != true ? Visibility.Visible : Visibility.Collapsed;
        string now = Get<TextBlock>("Headline").Text.ToLower(); b.Content = Window.ActualWidth < 1160 ? "Fishing" : "Fishing: " + now; AutomationProperties.SetName(b, "Fishing: " + now);
    }

    void Ui(Action a) { Window.Dispatcher.BeginInvoke(a); }

    void HookKey()
    {
        HwndSource source = (HwndSource)PresentationSource.FromVisual(Window);
        source.AddHook((IntPtr hwnd, int msg, IntPtr wp, IntPtr lp, ref bool handled) =>
        {
            if (msg == 0x0312) { engine.Toggle(); handled = true; }
            return IntPtr.Zero;
        });
        keyTaken = !RegisterHotKey(source.Handle, 1, 0x4000, 0x75);
        if (keyTaken) Render(view);
        IntPtr h = source.Handle;
        Window.Closed += delegate { UnregisterHotKey(h, 1); };
    }

    // ---- status

    public void Render(View v)
    {
        view = v;
        ItemView hooked; items.TryGetValue(v.Hooked, out hooked);
        string head, detail, name = v.Hooked < 0 ? "An enemy" : hooked != null ? hooked.Name : "Something";
        HashSet<int> wanted = engine.Settings.Items;
        string target = engine.Settings.Everything ? "everything" : wanted.Count == 1 ? NameOf(wanted.First()) : wanted.Count + " items";
        if (v.Phase != Phase.Offline && v.Phase != Phase.Connecting) hub.FindGame(engine.KnownExe);
        if (keyTaken) { head = "F6 is already in use"; detail = "If Terrarium Fisher is already open, use that window. Otherwise close the program using F6 and open this again."; }
        else if (v.Phase == Phase.Offline) { head = v.Note == null ? "Terraria isn't running" : "Can't connect"; detail = v.Note ?? "Start the game and this connects by itself."; }
        else if (v.Phase == Phase.Connecting) { head = "Connecting to Terraria"; detail = v.Note ?? "This takes about ten seconds."; }
        else if (v.Fishing && v.Blocked != null) { head = "On hold"; detail = char.ToUpper(v.Blocked[0]) + v.Blocked.Substring(1) + "."; }
        else if (v.Phase == Phase.Biting) { head = name + " is biting"; detail = !v.Fishing ? "Reel it in!" : engine.Settings.Everything && (v.Hooked > 0 || engine.Settings.Enemies) || wanted.Contains(v.Hooked) && !engine.Settings.Everything ? "Reeling it in." : "Letting it go."; }
        else if (v.Phase == Phase.Waiting && v.Fishing) { head = "Waiting for a bite"; detail = "Fishing for " + target + ". Press F6 to stop."; }
        else if (v.Fishing) { head = v.Phase == Phase.Reeling ? "Reeling in" : "Casting"; detail = "Fishing for " + target + ". Press F6 to stop."; }
        else { head = v.Note != null ? "Not fishing" : "Ready to fish"; detail = v.Note ?? "In the game, hold your pole, aim, then press F6."; }

        TextBlock h = Get<TextBlock>("Headline");
        if (h.Text != head)
        {
            h.Text = head;
            FrameworkElement words = Get<FrameworkElement>("Words");
            words.BeginAnimation(UIElement.OpacityProperty, Hub.Tween(.25, 1, .2));
            words.RenderTransform.BeginAnimation(TranslateTransform.XProperty, Hub.Tween(-8, 0, .22));
        }
        Get<TextBlock>("Detail").Text = detail;
        Button main = Get<Button>("Main");
        main.Content = v.Fishing ? "Stop fishing" : "Switch to Terraria";
        main.Visibility = v.Phase == Phase.Offline || v.Phase == Phase.Connecting ? Visibility.Hidden : Visibility.Visible;
        Pond.Show(v, hooked == null ? null : hooked.Sprite);
        ShowNumbers(); ShowStatus(); hotkeys.Show(v);
    }

    // ---- choosing

    public void SetItems(List<FishItem> found)
    {
        items.Clear();
        all = found.Select(f => new ItemView { Id = f.Id, Name = f.Name, Note = f.Quest ? "Angler quest" : "", Sprite = f.Sprite, Image = Pictures.Of(f.Sprite), Chosen = engine.Settings.Items.Contains(f.Id) }).ToList();
        foreach (ItemView i in all) items[i.Id] = i;
        chosenLate.Clear(); ShowChosen();
        Get<TextBlock>("SearchHint").Text = "Search " + all.Count + " items";
        Filter();
        foreach (int id in rows.Keys.ToList()) Get<StackPanel>("Catches").Children.Remove(rows[id].Root);
        rows.Clear(); ShowCatches();
    }

    void Filter()
    {
        string q = search.Text.Trim();
        Get<TextBlock>("SearchHint").Visibility = search.Text == "" ? Visibility.Visible : Visibility.Hidden;
        List<ItemView> shown = all.Where(i => i.Name.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0).ToList();
        list.ItemsSource = shown;
        TextBlock empty = Get<TextBlock>("ListEmpty");
        empty.Text = all.Count == 0 ? "Items appear here once Terraria is connected." : "No fishable item matches \"" + q + "\".";
        empty.Visibility = shown.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    // Choices from the last run, kept until the game's list of fishable items has been read.
    readonly HashSet<int> chosenLate = new HashSet<int>();

    ItemView Under(MouseEventArgs e)
    {
        ListBoxItem c = ItemsControl.ContainerFromElement(list, (DependencyObject)e.OriginalSource) as ListBoxItem;
        return c == null ? null : c.Content as ItemView;
    }

    public void Toggle(ItemView i) { i.Chosen = !i.Chosen; Apply(); }

    void Apply()
    {
        if (loading) return;
        HashSet<int> chosen = new HashSet<int>(all.Where(i => i.Chosen).Select(i => i.Id)); chosen.UnionWith(chosenLate);
        engine.Settings = new Settings { Everything = everything.IsChecked == true, Enemies = enemies.IsChecked == true, StopAfter = stopAfter.IsChecked == true, Items = chosen };
        ShowChosen(); Save(); Render(view);
    }

    void ShowChosen()
    {
        WrapPanel p = Get<WrapPanel>("Chosen"); p.Children.Clear(); int n = engine.Settings.Items.Count;
        foreach (ItemView i in all.Where(x => x.Chosen))
        {
            ItemView it = i;
            Button b = new Button { Style = (Style)Window.FindResource("Slot"), Width = 36, Height = 36, Margin = new Thickness(0, 0, 4, 4), Content = Hub.Picture(i.Image, 28, 28), ToolTip = i.Name + "\nClick to remove" };
            AutomationProperties.SetName(b, "Remove " + i.Name); b.Click += delegate { Toggle(it); };
            p.Children.Add(b);
        }
        Get<FrameworkElement>("ChosenBar").Visibility = n > 0 ? Visibility.Visible : Visibility.Collapsed;
        Get<TextBlock>("ChosenCount").Text = n + " chosen";
        stopAfter.Content = n > 1 ? "Stop once I have one of each" : "Stop after catching it";
    }

    void Save()
    {
        try { stats.Save(savePath, engine.Settings); }
        catch (Exception e) { if (!saveFailed) AddActivity("Couldn't save your totals: " + e.Message); saveFailed = true; }
    }

    // ---- statistics

    void AddNumber(string label)
    {
        TextBlock n = new TextBlock { FontSize = 26, FontWeight = FontWeights.Bold, RenderTransform = new ScaleTransform(), RenderTransformOrigin = new Point(0, .7) };
        StackPanel p = new StackPanel();
        p.Children.Add(n);
        p.Children.Add(new TextBlock { Text = label, FontSize = 13, Foreground = Brush("Muted") });
        Get<Panel>("Numbers").Children.Add(p);
        numbers[label] = n;
    }

    Brush Brush(string key) { return (Brush)Window.FindResource(key); }

    void Number(string label, string value, bool pop)
    {
        TextBlock n = numbers[label];
        if (n.Text == value) return;
        n.Text = value; AutomationProperties.SetName(n, value + " " + label);
        if (!pop) return;
        n.RenderTransform.BeginAnimation(ScaleTransform.ScaleXProperty, Hub.Tween(1.35, 1, .35));
        n.RenderTransform.BeginAnimation(ScaleTransform.ScaleYProperty, Hub.Tween(1.35, 1, .35));
    }

    void ShowNumbers()
    {
        Number("Bait left", view.Bait < 0 ? "–" : view.Bait.ToString(), false);
        numbers["Bait left"].Foreground = view.Bait >= 0 && view.Bait <= 5 ? Brush("Gold") : Brush("Text");
        Number("Caught", stats.Caught.ToString(), stats.Caught > 0);
        Number("Per hour", stats.PerHour == null ? "–" : stats.PerHour.ToString(), false);
        Number("Let go", stats.LetGo.ToString(), stats.LetGo > 0);
        Number("Lost", stats.Lost.ToString(), stats.Lost > 0);
        TimeSpan s = TimeSpan.FromSeconds(stats.Seconds);
        Get<TextBlock>("Time").Text = stats.Seconds < 1 ? "" : ((int)s.TotalHours > 0 ? (int)s.TotalHours + " h " : "") + s.Minutes + " min " + s.Seconds + " s fishing";
    }

    void Reset(bool everything)
    {
        stats.Reset(everything); Save();
        foreach (Row r in rows.Values) Get<StackPanel>("Catches").Children.Remove(r.Root);
        rows.Clear(); Hub.Unfold(Get<Border>("ResetBar"), false); Get<Button>("Reset").Focus();
        ShowNumbers(); ShowCatches();
        Get<Panel>("Numbers").BeginAnimation(UIElement.OpacityProperty, Hub.Tween(0, 1, .4));
        AddActivity(everything ? "Statistics reset, all-time totals included." : "Statistics for this session reset.");
    }

    public void Happen(Happening what, int id)
    {
        stats.Add(what, id);
        ShowNumbers();
        if (what != Happening.Caught) return;
        ItemView i; items.TryGetValue(id, out i);
        Pond.Leap(i == null ? null : i.Sprite);
        ShowCatches(); Save();
    }

    void ShowCatches()
    {
        StackPanel panel = Get<StackPanel>("Catches");
        Get<TextBlock>("CatchesEmpty").Visibility = stats.Session.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        int most = stats.Session.Count == 0 ? 1 : stats.Session.Values.Max(), at = 0;
        foreach (KeyValuePair<int, int> c in stats.Session.OrderByDescending(p => p.Value).ThenBy(p => NameOf(p.Key)))
        {
            Row r;
            if (!rows.TryGetValue(c.Key, out r))
            {
                rows[c.Key] = r = NewRow(c.Key); panel.Children.Insert(at, r.Root);
                r.Root.BeginAnimation(FrameworkElement.HeightProperty, Hub.Tween(0, 46, .25));
                r.Root.BeginAnimation(UIElement.OpacityProperty, Hub.Tween(0, 1, .35));
            }
            else if (panel.Children.IndexOf(r.Root) != at) { panel.Children.Remove(r.Root); panel.Children.Insert(at, r.Root); }
            r.Count.Text = c.Value.ToString();
            r.Total.Text = Stats.Of(stats.AllTime, c.Key) + " all time";
            r.Bar.BeginAnimation(ScaleTransform.ScaleXProperty, Hub.Tween(r.Bar.ScaleX, (double)c.Value / most, .4));
            at++;
        }
    }

    string NameOf(int id) { ItemView i; return items.TryGetValue(id, out i) ? i.Name : "Item " + id; }

    Row NewRow(int id)
    {
        ItemView i; items.TryGetValue(id, out i);
        Row r = new Row { Bar = new ScaleTransform(0, 1) };
        Image pic = new Image { Width = 40, Height = 34, Margin = new Thickness(0, 0, 12, 0), Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, Source = i == null ? null : i.Image };
        r.Count = new TextBlock { FontSize = 18, FontWeight = FontWeights.Bold, MinWidth = 34, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 4, 0) };
        r.Total = new TextBlock { FontSize = 12, Foreground = Brush("Muted"), VerticalAlignment = VerticalAlignment.Bottom };
        DockPanel words = new DockPanel();
        DockPanel.SetDock(r.Total, Dock.Right); words.Children.Add(r.Total);
        words.Children.Add(new TextBlock { Text = NameOf(id), TextTrimming = TextTrimming.CharacterEllipsis });
        Border bar = new Border { Height = 6, CornerRadius = new CornerRadius(1), Background = Brush("Gold"), RenderTransform = r.Bar, Margin = new Thickness(0, 5, 0, 0) };
        StackPanel middle = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        middle.Children.Add(words); middle.Children.Add(bar);
        DockPanel d = new DockPanel { Height = 46, ClipToBounds = true };
        DockPanel.SetDock(pic, Dock.Left); DockPanel.SetDock(r.Count, Dock.Right);
        d.Children.Add(pic); d.Children.Add(r.Count); d.Children.Add(middle);
        r.Root = d;
        return r;
    }

    void AddActivity(string t)
    {
        if (activity.LineCount > 2000) activity.Clear();
        activity.AppendText(DateTime.Now.ToString("HH:mm:ss") + "  " + t + Environment.NewLine);
        activity.ScrollToEnd();
    }
}

public static class Program
{
    [STAThread]
    public static void Main()
    {
        string save = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "AutoFisher.save");
        Engine engine = new Engine();
        MainWindow main = new MainWindow(engine, save);
        main.Window.Loaded += delegate { engine.Start(); main.StartHotkeys(); };
        new Application().Run(main.Window);
    }
}
