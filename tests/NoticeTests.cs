using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

static partial class Tests
{
    static void Heralds()
    {
        Wiki w = new Wiki(); Guide g = new Guide(w); Builds p = new Builds(w, g); var seen = new HashSet<int>(); Notices n = new Notices(w, p); int at = p.Steps.FindIndex(s => s.Name == "Queen Bee");
        Func<Belongings, int, bool, List<Notice>> look = (b, step, quiet) => n.Look(b, step, "melee", b == null ? null : p.Goals(p.Steps[step], "melee", b, seen), quiet);
        Func<List<Notice>, string> said = l => string.Join(" | ", l.Select(x => x.Title + ": " + x.Text)); Func<string, int, double, double, Drop> drop = (name, slot, dx, dy) => new Drop { Slot = slot, Id = w.Find(name).Id, Dx = dx, Dy = dy };
        Func<Drop[], List<Notice>> fall = d => n.Dropped(d.ToList());

        Ok("nothing is said before the world is known", fall(new[] { drop("Feral Claws", 1, 5, 0) }).Count == 0);
        Ok("entering a world says nothing about what you have", look(Bag(w, "Hellstone Bar", 10, "Night's Edge", 1), at, false).Count == 0 && fall(new[] { drop("Feral Claws", 1, 5, 0) }).Count == 0);
        Ok("what already lay there stays quiet", fall(new[] { drop("Feral Claws", 1, 5, 0) }).Count == 0);
        var one = fall(new[] { drop("Feral Claws", 1, 5, 0), drop("Feral Claws", 2, 12, 1), drop("Wood", 3, 2, 0) }); Ok("a needed drop is told. " + said(one), one.Count == 1 && one[0].Loud && one[0].Title == "Feral Claws dropped nearby");
        Ok("and only once", fall(new[] { drop("Feral Claws", 1, 5, 0), drop("Feral Claws", 2, 12, 1) }).Count == 0);
        Ok("a new one is told again, with the way", fall(new[] { drop("Feral Claws", 4, -3, -20) })[0].Text.EndsWith("20 blocks above you") && fall(new[] { drop("Feral Claws", 5, -12, 2) })[0].Text.EndsWith("12 blocks to the left"));
        Ok("a drop far away waits until you're closer", fall(new[] { drop("Feral Claws", 6, 400, 0) }).Count == 0 && fall(new[] { drop("Feral Claws", 6, 100, 0) }).Count == 1);

        var got = look(Bag(w, "Hellstone Bar", 10, "Night's Edge", 1, "Feral Claws", 1), at, false); Ok("a build item in the bag is told. " + said(got), got.Count == 1 && got[0].Title == "You got Feral Claws" && got[0].Text.Contains(" ready for this step"));
        seen.Add(w.Find("Feral Claws").Id); look(Bag(w, "Hellstone Bar", 10, "Night's Edge", 1), at, false); Ok("throwing it away and picking it up again isn't news", fall(new[] { drop("Feral Claws", 9, 2, 0) }).Count == 0 && look(Bag(w, "Hellstone Bar", 10, "Night's Edge", 1, "Feral Claws", 1), at, false).Count == 0);
        look(Bag(w, "Hellstone Bar", 10, "Night's Edge", 1), at, false); seen.Clear(); look(Bag(w, "Hellstone Bar", 10, "Night's Edge", 1), at, true); Ok("unless you unticked it", fall(new[] { drop("Feral Claws", 10, 2, 0) }).Count == 1 && look(Bag(w, "Hellstone Bar", 10, "Night's Edge", 1, "Feral Claws", 1), at, false).Count == 1);
        var bars = look(Bag(w, "Hellstone Bar", 45, "Night's Edge", 1, "Feral Claws", 1), at, false); Ok("enough bars for more is told. " + said(bars), bars.Count > 0 && bars.All(x => x.Title.StartsWith("You can make Molten") && x.Text.StartsWith("At a")));
        Ok("and not repeated", look(Bag(w, "Hellstone Bar", 46, "Night's Edge", 1, "Feral Claws", 1), at, false).Count == 0);
        var next = look(Bag(w, "Hellstone Bar", 46), at + 1, false); Ok("a finished step is told by itself. " + said(next), next.Count == 1 && next[0].Title == "Step done: Queen Bee");
        Ok("moving on by hand is quiet", look(Bag(w, "Hellstone Bar", 46), at + 2, true).Count == 0);
        look(null, 0, false); Ok("coming back to a world is quiet", look(Bag(w, "Night's Edge", 1), at, false).Count == 0);

        DateTime now = DateTime.UtcNow; int bass = w.Find("Bass").Id; n.Caught(bass, now); n.Caught(bass, now.AddSeconds(20)); Notice third = n.Caught(bass, now.AddSeconds(40));
        Ok("equal fish add up. " + third.Title, third.Title == "Caught 3 Bass" && !third.Loud && n.Caught(bass, now.AddHours(1)).Title == "Caught Bass" && n.Caught(-3, now) == null);
        look(null, 0, false); look(Bag(w), 0, false); int needed = p.Goals(p.Steps[at], "melee", Bag(w), new HashSet<int>()).First(x => !x.Done && !x.Extra).Aim.Id; look(Bag(w), at, true); seen.Clear(); look(Bag(w), at, true); Ok("a needed catch makes a sound", n.Caught(needed, now).Loud);

        Notice start = n.Fishing(true, "Bass"), hand = n.Fishing(false, null), dry = n.Fishing(false, "Out of bait.");
        Ok("fishing says when it starts and stops, and why. " + said(new List<Notice> { start, hand, dry }), start.Of != null && start.Key == dry.Key && start.Text == "Fishing for Bass. Press F6 to stop" && hand.Text == "Press F6 to start again" && dry.Title == "Stopped auto fishing" && dry.Text == "Out of bait" && n.Fishing(false, "*** That's what you wanted! ***").Text == "That's what you wanted!");

        MemoryStream m = new MemoryStream(); BinaryWriter o = new BinaryWriter(m); o.Write("XNBw".ToCharArray()); o.Write((byte)5); o.Write((byte)0); o.Write(0); o.Write((byte)1); o.Write("Microsoft.Xna.Framework.Content.SoundEffectReader"); o.Write(0); o.Write((byte)0); o.Write((byte)1); o.Write(18); o.Write(new byte[] { 1, 0, 1, 0, 0x44, 0xAC, 0, 0, 0x88, 0x58, 1, 0, 2, 0, 16, 0, 0, 0 }); o.Write(4); o.Write((short)1000); o.Write((short)-1000);
        byte[] wave = Chime.Wave(m.ToArray(), .5); Ok("the game's sounds become playable ones", wave != null && wave.Length == 48 && BitConverter.ToInt16(wave, 44) == 500 && BitConverter.ToInt16(wave, 46) == -500); Ok("a packed sound is left alone", Chime.Wave(m.ToArray().Select((x, i) => i == 5 ? (byte)0x80 : x).ToArray(), 1) == null);
    }

    static void Herald(Window w, MainWindow m, string dir)
    {
        Hub hub = Hidden<Hub>(m, "hub"); for (int i = 0; i < 100 && hub.Text == null; i++) Pump(50); Alerts a = Hidden<Alerts>(m, "alerts"); Overlay o = a.Overlay; FrameworkElement panel = (FrameworkElement)w.FindName("SettingsPanel"); Rect far = new Rect(-4000, 0, 1600, 900);
        Func<string, Notice> note = n => { Item i = hub.Wiki.Find(n); return new Notice { Key = n, Of = i, Title = n + " dropped nearby", Text = "Your build needs it. 12 blocks to the right" }; }; Action<string, string> show = (n, corner) => o.Show(note(n), hub.Pictures.Item(hub.Wiki.Find(n).Id), far, corner, true);
        show("Feral Claws", "bottom right"); show("Molten Helmet", "bottom right"); show("Bass", "bottom right"); Pump(500); Shot(o.Window, dir + "/n1.png"); Ok("three cards, in the bottom right", o.Count == 3 && Math.Abs(o.Window.Left + o.Window.Width + 2400) < 2 && Math.Abs(o.Window.Top + o.Window.Height - 900) < 2);
        show("Bass", "bottom right"); Ok("the same card is used again", o.Count == 3); show("Bezoar", "top left"); Ok("never more than three, and the corner changes at once", o.Count == 3 && Math.Abs(o.Window.Left + 4000) < 2 && Math.Abs(o.Window.Top) < 2); Pump(400); Shot(o.Window, dir + "/n2.png");
        Action<bool, string> fish = (on, what) => { Notice f = Hidden<Notices>(a, "notices").Fishing(on, what); o.Show(f, hub.Pictures.Item(((Item)f.Of).Id), far, "bottom right", true); }; fish(true, "everything"); Ok("starting replaces nothing but its own card", o.Count == 3); Pump(400); Shot(o.Window, dir + "/n8.png"); fish(false, "Three casts in a row did nothing. Check where the cursor is aimed."); Pump(400); Shot(o.Window, dir + "/n9.png"); Ok("a long reason fits with three cards", o.Count == 3);
        Ok("the main window keeps the focus", !o.Window.IsActive && o.Window.IsVisible); Pump(5200); Ok("they leave after five seconds", o.Count == 0 && !o.Window.IsVisible);
        o.Show(note("Bezoar"), null, far, "top left", false); Ok("hidden while the game isn't in front", !o.Window.IsVisible);

        Notices rules = Hidden<Notices>(a, "notices"); Belongings bag = Bag(hub.Wiki, "Wood", 1); Hidden<BuildsTab>(m, "builds").Look(bag); rules.Dropped(new List<Drop>()); var hook = new List<Drop> { new Drop { Slot = 1, Id = hub.Wiki.Find("Iron Anvil").Id, Dx = 9 } };
        a.Dropped(hook); Ok("a drop while you're in another window is told when you're back", rules.Dropped(hook).Count == 1);
        Action<string> press = n => ((Button)w.FindName(n)).RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); Action<string, bool> turn = (n, x) => { var c = (CheckBox)w.FindName(n); c.IsChecked = x; c.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); };
        Shot(w, dir + "/n3.png"); press("Gear"); Pump(500); Shot(w, dir + "/n4.png"); Ok("the gear opens the settings", panel.IsVisible);
        Slider volume = (Slider)w.FindName("SoundVolume"); Ok("the volume starts in the middle", volume.Value == 50); volume.Value = 0; Pump(500); Ok("the volume is kept", hub.Stats.Other["notes.volume"] == "0" && Hidden<Chime>(a, "chime").Volume == 0 && ((TextBlock)w.FindName("VolumeText")).Text == "0%"); volume.Value = 30; Pump(200); Shot(w, dir + "/n7.png"); volume.Value = 0;
        turn("NotesSound", false); a.Use("C:\\nowhere\\a very long name for a sound file that goes on and on.mp3"); Pump(200); Shot(w, dir + "/n5.png"); turn("NotesOn", false); w.Width = 960; w.Height = 640; Pump(400); Shot(w, dir + "/n6.png");
        Point top = panel.TranslatePoint(new Point(), w); Ok("the settings fit the smallest window", top.Y > 44 && top.Y + panel.ActualHeight < w.ActualHeight - 38);
        Ok("choices are kept", hub.Stats.Other["notes"] == "off" && hub.Stats.Other["notes.sound"] == "off" && hub.Stats.Other["notes.file"].EndsWith("on.mp3")); press("SoundReset"); Ok("back to the default sound", !hub.Stats.Other.ContainsKey("notes.file"));
        press("Gear"); Ok("and closes them", !panel.IsVisible);
        foreach (string t in new[] { "FishingTab", "HotkeysTab", "WikiTab", "BossesTab", "BuildsTab" }) { ((RadioButton)w.FindName(t)).IsChecked = true; Pump(500); Shot(w, dir + "/n_" + t + ".png"); }
    }
}
