using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

public class Alerts
{
    [StructLayout(LayoutKind.Sequential)] struct Box { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] struct Spot { public int X, Y; }
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr hwnd, out Box box);
    [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr hwnd, ref Spot spot);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);

    static readonly string[] Corners = { "top left", "top right", "bottom left", "bottom right" };
    public readonly Overlay Overlay; readonly Hub hub; readonly Engine engine; readonly BuildsTab builds; readonly Notices notices; readonly Chime chime = new Chime();
    readonly FrameworkElement panel, away; readonly Button gear; readonly CheckBox on, sound; readonly Slider volume; readonly DispatcherTimer sample = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };

    public Alerts(Hub hub, Engine engine, BuildsTab builds)
    {
        this.hub = hub; this.engine = engine; this.builds = builds; notices = new Notices(hub.Wiki, builds.Builds); Overlay = new Overlay(hub, delegate { return Playing; });
        panel = hub.Get<FrameworkElement>("SettingsPanel"); away = hub.Get<FrameworkElement>("SettingsAway"); gear = hub.Get<Button>("Gear"); on = hub.Get<CheckBox>("NotesOn"); sound = hub.Get<CheckBox>("NotesSound");
        on.IsChecked = Saved("notes") != "off"; sound.IsChecked = Saved("notes.sound") != "off"; Name(); Dim();
        on.Click += delegate { Keep("notes", on.IsChecked == true ? "on" : "off"); Dim(); };
        sound.Click += delegate { Keep("notes.sound", sound.IsChecked == true ? "on" : "off"); Dim(); };
        foreach (string c in Corners) { string corner = c; RadioButton r = Pick(c); r.IsChecked = c == Corner; r.Checked += delegate { Keep("notes.corner", corner); Test(false); }; }
        int level; volume = hub.Get<Slider>("SoundVolume"); volume.Value = int.TryParse(Saved("notes.volume"), out level) ? Math.Max(0, Math.Min(100, level)) : 50; Level();
        volume.ValueChanged += delegate { hub.Stats.Other["notes.volume"] = ((int)volume.Value).ToString(); Level(); sample.Stop(); sample.Start(); };
        sample.Tick += delegate { if (volume.IsMouseCaptureWithin) return; sample.Stop(); hub.Save(); chime.Play(Saved("notes.file"), Saved("game"), true); };
        hub.Get<Button>("SoundPick").Click += delegate { Choose(); };
        hub.Get<Button>("SoundPlay").Click += delegate { chime.Play(Saved("notes.file"), Saved("game"), true); };
        hub.Get<Button>("SoundReset").Click += delegate { hub.Stats.Other.Remove("notes.file"); hub.Save(); Name(); if (hub.Window.IsActive) hub.Get<Button>("SoundPick").Focus(); };
        hub.Get<Button>("NotesTest").Click += delegate { Test(true); };
        gear.Click += delegate { Open(panel.Visibility != Visibility.Visible); }; away.MouseLeftButtonDown += delegate { Open(false); };
        hub.Window.PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape && panel.Visibility == Visibility.Visible) { Open(false); gear.Focus(); e.Handled = true; } };
        hub.Window.Closed += delegate { sample.Stop(); chime.Stop(); Overlay.Close(); };
        builds.Followed += (b, at, role, goals, quiet) => Say(notices.Look(b, at, role, goals, quiet));
    }

    bool Playing { get { return engine.GameId != 0 && Engine.Focused(engine.GameId); } }
    string Saved(string key) { string s; return hub.Stats.Other.TryGetValue(key, out s) ? s : ""; }
    void Keep(string key, string value) { hub.Stats.Other[key] = value; hub.Save(); }
    string Corner { get { string c = Saved("notes.corner"); return Corners.Contains(c) ? c : "bottom right"; } }
    RadioButton Pick(string corner) { return hub.Get<RadioButton>("Corner" + Array.IndexOf(Corners, corner)); }

    public void Dropped(List<Drop> drops) { if (drops == null || Playing) Say(notices.Dropped(drops)); }
    public void Happen(Happening what, int id) { Notice n = what == Happening.Caught ? notices.Caught(id, DateTime.UtcNow) : null; if (n != null) Say(new List<Notice> { n }); }

    public void Switched(bool on, string what) { Say(new List<Notice> { notices.Fishing(on, what) }); }

    void Say(List<Notice> all)
    {
        if (all.Count == 0 || on.IsChecked != true || !Playing) return; Rect area = Area();
        foreach (Notice n in all) Overlay.Show(n, Art(n.Of), area, Corner, false);
        if (sound.IsChecked == true && all.Any(n => n.Loud)) chime.Play(Saved("notes.file"), Saved("game"), false);
    }

    void Test(bool loud)
    {
        Item i = hub.Wiki.Find("Feral Claws"); Overlay.Show(new Notice { Key = "test", Title = i.Name + " dropped nearby", Text = "This is a test. 12 blocks to the right" }, Art(i), Area(), Corner, true);
        if (loud && sound.IsChecked == true) chime.Play(Saved("notes.file"), Saved("game"), true);
    }

    ImageSource Art(object of) { Item i = of as Item; return i != null ? hub.Pictures.Item(i.Id) : of is Step ? builds.Face((Step)of) : null; }

    Rect Area()
    {
        try
        {
            using (Process game = Process.GetProcessesByName("Terraria").FirstOrDefault())
            {
                Box b; Spot s = new Spot(); IntPtr h = game == null ? IntPtr.Zero : game.MainWindowHandle;
                if (h != IntPtr.Zero && !IsIconic(h) && GetClientRect(h, out b) && b.Right > 0 && b.Bottom > 0 && ClientToScreen(h, ref s)) return new Rect(s.X, s.Y, b.Right, b.Bottom);
            }
        }
        catch (InvalidOperationException) { }
        PresentationSource source = PresentationSource.FromVisual(hub.Window); return source == null ? SystemParameters.WorkArea : Rect.Transform(SystemParameters.WorkArea, source.CompositionTarget.TransformToDevice);
    }

    void Open(bool open) { away.Visibility = open ? Visibility.Visible : Visibility.Collapsed; panel.Visibility = away.Visibility; if (open) Hub.Arrive(panel, 0, 10); }

    void Dim()
    {
        hub.Get<FrameworkElement>("NotesMore").IsEnabled = on.IsChecked == true; hub.Get<FrameworkElement>("NotesMore").Opacity = on.IsChecked == true ? 1 : .45;
        hub.Get<FrameworkElement>("SoundMore").IsEnabled = sound.IsChecked == true; hub.Get<FrameworkElement>("SoundMore").Opacity = sound.IsChecked == true ? 1 : .45;
    }

    void Level() { chime.Volume = volume.Value / 100; hub.Get<TextBlock>("VolumeText").Text = (int)volume.Value + "%"; }

    void Name()
    {
        string f = Saved("notes.file"); bool own = f != "", there = own && File.Exists(f); TextBlock t = hub.Get<TextBlock>("SoundName");
        t.Text = !own ? "The game's Life Crystal sound" : there ? Path.GetFileName(f) : "File not found, using the default"; t.ToolTip = own ? f : null;
        hub.Get<Button>("SoundReset").Visibility = own ? Visibility.Visible : Visibility.Collapsed;
    }

    void Choose()
    {
        Microsoft.Win32.OpenFileDialog d = new Microsoft.Win32.OpenFileDialog { Title = "Choose a notification sound", Filter = "Sounds (*.mp3, *.wav)|*.mp3;*.wav" };
        if (d.ShowDialog(hub.Window) == true) Use(d.FileName);
    }

    public void Use(string file) { Keep("notes.file", file); Name(); if (sound.IsChecked == true) chime.Play(file, Saved("game"), true); }
}
