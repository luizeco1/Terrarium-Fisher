using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Media;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

public class Overlay
{
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hwnd, int index);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr hwnd, int index, int value);
    const int ExStyle = -20, ClickThrough = 0x20, ToolWindow = 0x80, NoActivate = 0x08000000;
    const int Most = 3; const double Wide = 372, High = 300, Edge = 16;
    static readonly TimeSpan Life = TimeSpan.FromSeconds(5);

    class Card { public string Key; public Border Root, Frame; public TextBlock Title, Text; public DateTime Ends; public bool Test; }

    public readonly Window Window; readonly Hub hub; readonly Func<bool> inFront; readonly StackPanel stack = new StackPanel { Margin = new Thickness(Edge) };
    readonly List<Card> cards = new List<Card>(); readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) }; bool bottom, right;

    public Overlay(Hub hub, Func<bool> inFront)
    {
        this.hub = hub; this.inFront = inFront;
        Window = new Window { Title = "Terrarium Fisher notifications", WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent, Topmost = true, ShowInTaskbar = false, ShowActivated = false, Focusable = false, IsHitTestVisible = false, ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.Manual, Width = Wide, Height = High, FontFamily = hub.Window.FontFamily, Foreground = hub.Window.Foreground, UseLayoutRounding = true };
        Grid whole = new Grid(); whole.Children.Add(stack); Window.Content = whole;
        Window.Resources.MergedDictionaries.Add(hub.Window.Resources);
        Window.SourceInitialized += delegate { IntPtr h = new WindowInteropHelper(Window).Handle; SetWindowLong(h, ExStyle, GetWindowLong(h, ExStyle) | ClickThrough | ToolWindow | NoActivate); };
        timer.Tick += delegate { Tick(); };
    }

    public int Count { get { return cards.Count; } }
    public void Close() { timer.Stop(); Window.Close(); }

    public void Show(Notice n, ImageSource picture, Rect area, string corner, bool test)
    {
        Place(area, corner); Card c = cards.FirstOrDefault(x => x.Key == n.Key);
        if (c == null)
        {
            c = new Card { Key = n.Key, Title = hub.Words("", 15, null, true), Text = hub.Words("", 13, "Muted"), Frame = new Border { Width = 44, Height = 44, CornerRadius = new CornerRadius(3) } };
            c.Title.TextWrapping = TextWrapping.NoWrap; c.Text.MaxHeight = 34; foreach (TextBlock t in new[] { c.Title, c.Text }) t.TextTrimming = TextTrimming.CharacterEllipsis;
            c.Frame.SetResourceReference(Border.BackgroundProperty, "Ink"); StackPanel words = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 12, 0) }; words.Children.Add(c.Title); words.Children.Add(c.Text);
            Border mark = new Border { Width = 4 }; mark.SetResourceReference(Border.BackgroundProperty, "Gold"); c.Frame.Margin = new Thickness(10, 8, 0, 8);
            DockPanel row = new DockPanel(); row.Children.Add(mark); row.Children.Add(c.Frame); row.Children.Add(words);
            c.Root = new Border { Child = row, Background = new SolidColorBrush(Color.FromArgb(0xF2, 0x1A, 0x23, 0x48)), BorderThickness = new Thickness(0, 2, 2, 2), CornerRadius = new CornerRadius(3), RenderTransform = new TranslateTransform() }; c.Root.SetResourceReference(Border.BorderBrushProperty, "Line");
            cards.Add(c); while (cards.Count > Most) cards.RemoveAt(0);
        }
        else { cards.Remove(c); cards.Add(c); }
        c.Title.Text = n.Title; c.Text.Text = n.Text; c.Frame.Child = picture == null ? null : Hub.Picture(picture, 34, 34); c.Ends = DateTime.UtcNow + Life; c.Test = test;
        Lay(); Hub.Arrive(c.Root, right ? 24 : -24, 0); timer.Start(); Tick();
    }

    void Place(Rect area, string corner)
    {
        bottom = corner.StartsWith("bottom"); right = corner.EndsWith("right");
        IntPtr h = new WindowInteropHelper(Window).EnsureHandle(); Matrix m = HwndSource.FromHwnd(h).CompositionTarget.TransformFromDevice; area = Rect.Transform(area, m);
        Window.Left = right ? area.Right - Wide : area.Left; Window.Top = bottom ? area.Bottom - High : area.Top;
    }

    void Lay()
    {
        stack.Children.Clear(); stack.VerticalAlignment = bottom ? VerticalAlignment.Bottom : VerticalAlignment.Top;
        foreach (Card c in bottom ? cards : Enumerable.Reverse(cards)) { c.Root.Margin = new Thickness(0, bottom ? 8 : 0, 0, bottom ? 0 : 8); stack.Children.Add(c.Root); }
    }

    void Tick()
    {
        DateTime now = DateTime.UtcNow; bool left = false;
        foreach (Card c in cards.ToList())
        {
            double rest = (c.Ends - now).TotalSeconds; if (rest <= 0) { cards.Remove(c); left = true; }
            else if (rest < .3 && c.Root.Tag == null) { c.Root.Tag = "leaving"; c.Root.BeginAnimation(UIElement.OpacityProperty, Hub.Tween(1, 0, .25)); }
            else if (rest >= .3) c.Root.Tag = null;
        }
        if (left) Lay();
        if (cards.Count == 0) { timer.Stop(); Window.Hide(); return; }
        if (cards.Any(c => c.Test) || inFront()) Window.Show(); else Window.Hide();
    }
}

public class Chime
{
    static readonly TimeSpan Gap = TimeSpan.FromSeconds(1.2), Longest = TimeSpan.FromSeconds(6);
    readonly DispatcherTimer end = new DispatcherTimer { Interval = Longest }; MediaPlayer player; SoundPlayer standard; string folder, playing; double loud = -1; DateTime last;
    public double Volume = .5;

    public Chime() { end.Tick += delegate { Stop(); }; }

    public void Play(string file, string game, bool now)
    {
        if (!now && DateTime.UtcNow - last < Gap) return; last = DateTime.UtcNow; Stop();
        if (Volume <= 0) return;
        if (string.IsNullOrEmpty(file) || !File.Exists(file)) { Standard(game); return; }
        try
        {
            if (player == null) { player = new MediaPlayer(); player.MediaFailed += delegate { playing = null; Standard(game); }; }
            if (playing != file) { player.Open(new Uri(file)); playing = file; }
            player.Volume = Volume; player.Position = TimeSpan.Zero; player.Play(); end.Start();
        }
        catch (Exception) { playing = null; Standard(game); }
    }

    public void Stop() { end.Stop(); if (player != null) player.Stop(); }

    void Standard(string game)
    {
        try
        {
            string from = string.IsNullOrEmpty(game) ? "" : Path.Combine(Path.GetDirectoryName(game), "Content", "Sounds", "Item_4.xnb");
            if (standard == null || folder != from || loud != Volume) { byte[] wave = File.Exists(from) ? Wave(File.ReadAllBytes(from), Volume * .8) : null; standard = wave == null ? null : new SoundPlayer(new MemoryStream(wave)); folder = from; loud = Volume; }
            if (standard != null) { standard.Play(); return; }
        }
        catch (Exception) { standard = null; }
        SystemSounds.Asterisk.Play();
    }

    public static byte[] Wave(byte[] xnb, double loud)
    {
        using (BinaryReader r = new BinaryReader(new MemoryStream(xnb)))
        {
            if (new string(r.ReadChars(3)) != "XNB") return null; r.ReadByte(); r.ReadByte(); if ((r.ReadByte() & 0xC0) != 0) return null; r.ReadInt32();
            if (r.ReadByte() != 1 || !r.ReadString().Contains("SoundEffectReader")) return null; r.ReadInt32(); r.ReadByte(); r.ReadByte();
            byte[] format = r.ReadBytes(r.ReadInt32()); if (format.Length < 16 || BitConverter.ToInt16(format, 0) != 1 || BitConverter.ToInt16(format, 14) != 16) return null; byte[] data = r.ReadBytes(r.ReadInt32());
            for (int i = 0; i + 1 < data.Length; i += 2) { short v = (short)(BitConverter.ToInt16(data, i) * loud); data[i] = (byte)v; data[i + 1] = (byte)(v >> 8); }
            MemoryStream wave = new MemoryStream(); BinaryWriter w = new BinaryWriter(wave);
            w.Write("RIFF".ToCharArray()); w.Write(36 + data.Length); w.Write("WAVEfmt ".ToCharArray()); w.Write(16); w.Write(format, 0, 16); w.Write("data".ToCharArray()); w.Write(data.Length); w.Write(data); w.Flush(); return wave.ToArray();
        }
    }
}
