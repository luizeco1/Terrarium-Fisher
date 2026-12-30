// Terrarium Fisher. Reads the bobber's state from the running game (read-only) and
// sends ordinary left clicks to reel in and recast. The window is in Window.cs, the hotkeys in
// Hotkeys.cs and the wiki data in Wiki.cs. Built by build.bat.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

[assembly: AssemblyTitle("Terrarium Fisher")]
[assembly: AssemblyProduct("Terrarium Fisher")]
[assembly: AssemblyDescription("Automatic fishing, hotkeys and guides for Terraria")]
[assembly: AssemblyVersion("2.3.0.0")]
[assembly: AssemblyFileVersion("2.3.0.0")]

public class Bobber
{
    public int Id;
    public float State;      // ai[0]: 0 = out, 1 = being reeled in, 2+ = line snapped
    public float BiteTimer;  // ai[1]: negative while something is biting; the item id once landed
    public float Hooked;     // localAI[1]: item id during a bite, negative for an enemy
    public float Bait;       // localAI[2]: item id of the bait
    public bool Wet;
    public bool Biting { get { return State == 0 && BiteTimer < 0 && Hooked != 0; } }
}

public class Snapshot
{
    public string Blocked;   // why clicking is unsafe right now, or null
    public int BaitLeft;
    public bool Night, BloodMoon;
    public List<Bobber> Bobbers = new List<Bobber>();
}

public enum Act { None, Click, Stop }
public enum Happening { Caught, LetGo, Snapped }

// Decides what to do from a series of snapshots. No game or Windows access, so it can be tested.
public class Fisher
{
    const int TruffleWorm = 2673;
    const long ClickGap = 700, RecastDelay = 600, CastTimeout = 2500, DryLimit = 12000;

    readonly Func<int, string> name;
    readonly Func<int, bool> reel, finish;
    readonly Action<string> log;
    readonly Dictionary<int, int> onHook = new Dictionary<int, int>(); // bobber -> what it hooked
    long lastClick = -100000, lastBobber = -100000, lastWet;
    bool casting, stopWhenIn, letGoNoted;
    int failedCasts, dryCasts, biteReads;
    string lastBlocked;
    public int Catches;
    public event Action<Happening, int> On = delegate { };

    // reel: is this worth reeling in (item id, or negative for an enemy)? finish: stop after catching it?
    public Fisher(Func<int, string> name, Func<int, bool> reel, Func<int, bool> finish, Action<string> log)
    {
        this.name = name; this.reel = reel; this.finish = finish; this.log = log;
    }

    public Act Step(Snapshot s, long now)
    {
        if (s.Bobbers.Count > 0) { lastBobber = now; ReportLanded(s.Bobbers); }
        else onHook.Clear();

        if (stopWhenIn && s.Bobbers.Count == 0) return Act.Stop;

        if (s.Blocked != lastBlocked)
        {
            if (s.Blocked != null) log("Waiting: " + s.Blocked);
            else if (lastBlocked != null) log("Resuming.");
            lastBlocked = s.Blocked;
        }
        if (s.Blocked != null) { biteReads = 0; lastWet = now; return Act.None; }

        return s.Bobbers.Count == 0 ? NoBobber(s, now) : WithBobbers(s.Bobbers, now);
    }

    Act NoBobber(Snapshot s, long now)
    {
        biteReads = 0; letGoNoted = false;
        if (s.BaitLeft == 0) { log("Out of bait."); return Act.Stop; }
        if (now - lastBobber < RecastDelay) return Act.None;
        if (casting)
        {
            if (now - lastClick < CastTimeout) return Act.None;
            if (++failedCasts >= 3)
            {
                log("Three casts in a row did nothing. Check where the cursor is aimed.");
                return Act.Stop;
            }
        }
        if (now - lastClick < ClickGap) return Act.None;
        casting = true; lastClick = now; lastWet = now;
        return Act.Click;
    }

    Act WithBobbers(List<Bobber> bobbers, long now)
    {
        casting = false; failedCasts = 0;
        List<Bobber> outThere = bobbers.Where(b => b.State == 0).ToList();
        if (outThere.Count == 0) { biteReads = 0; return Act.None; }
        if (outThere.Any(b => b.Wet)) { lastWet = now; dryCasts = 0; }

        List<Bobber> bites = outThere.Where(b => b.Biting).ToList();
        if (bites.Count == 0)
        {
            biteReads = 0; letGoNoted = false;
            if (now - lastWet > DryLimit && now - lastClick >= ClickGap)
            {
                if (++dryCasts >= 3) { log("The bobber keeps missing the water. Aim again."); return Act.Stop; }
                log("The bobber isn't in liquid. Recasting.");
                lastClick = now; lastWet = now;
                return Act.Click;
            }
            return Act.None;
        }

        if (bites.Any(b => (int)b.Bait == TruffleWorm))
        {
            log("That's a Truffle Worm: reeling in would summon Duke Fishron. Stopping.");
            return Act.Stop;
        }
        // Two reads in a row, so a read torn by the game's garbage collector can't cause a click.
        if (++biteReads < 2) return Act.None;
        // A click reels in every bobber, so an unwanted enemy on any of them means waiting.
        if (!bites.Any(b => reel((int)b.Hooked)) || bites.Any(b => b.Hooked < 0 && !reel((int)b.Hooked)))
        {
            if (!letGoNoted) foreach (Bobber b in bites) On(Happening.LetGo, (int)b.Hooked);
            if (!letGoNoted) log("Let go: " + string.Join(", ", bites.Select(b => b.Hooked < 0 ? "an enemy" : name((int)b.Hooked))));
            letGoNoted = true;
            return Act.None;
        }
        if (now - lastClick < ClickGap) return Act.None;
        foreach (Bobber b in bites) onHook[b.Id] = (int)b.Hooked;
        biteReads = 0; lastClick = now;
        return Act.Click;
    }

    void ReportLanded(List<Bobber> bobbers)
    {
        foreach (Bobber b in bobbers)
        {
            if (b.State == 0 || !onHook.ContainsKey(b.Id)) continue;
            int what = onHook[b.Id];
            if (b.State >= 2)
            {
                onHook.Remove(b.Id);
                if (what < 0) log("Reeled in an enemy."); // the game drops the line for these too
                else { log("The line snapped. Lost: " + name(what)); On(Happening.Snapped, what); }
            }
            else if (b.BiteTimer > 0)
            {
                onHook.Remove(b.Id);
                int id = (int)b.BiteTimer;
                log("Caught #" + (++Catches) + ": " + name(id));
                On(Happening.Caught, id);
                if (finish(id)) { stopWhenIn = true; log("*** That's what you wanted! ***"); }
            }
        }
    }
}

// Field positions and item names, taken from the installed Terraria.exe by name, so an
// ordinary game update doesn't need new numbers here.
public class GameInfo
{
    const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
    static Assembly game;
    static readonly object gate = new object();
    public readonly Dictionary<int, string> Items = new Dictionary<int, string>();

    public GameInfo(string exe)
    {
        lock (gate) // the fishing engine and the wiki may both be first
            if (game == null)
            {
                AppDomain.CurrentDomain.AssemblyResolve += ResolveEmbedded;
                game = Assembly.LoadFrom(exe);
            }
        LoadItemNames();
    }

    static Assembly ResolveEmbedded(object sender, ResolveEventArgs e)
    {
        if (game == null) return null;
        string file = new AssemblyName(e.Name).Name + ".dll";
        string res = game.GetManifestResourceNames().FirstOrDefault(r => r.EndsWith("." + file) || r == file);
        return res == null ? null : Assembly.Load(ReadResource(res));
    }

    public byte[] Resource(string ending)
    {
        string res = game.GetManifestResourceNames().FirstOrDefault(r => r.EndsWith(ending));
        return res == null ? new byte[0] : ReadResource(res);
    }

    static byte[] ReadResource(string res)
    {
        using (Stream s = game.GetManifestResourceStream(res))
        using (MemoryStream m = new MemoryStream()) { s.CopyTo(m); return m.ToArray(); }
    }

    static FieldInfo Field(string type, string field)
    {
        for (Type t = type == "List" ? typeof(List<object>) : game.GetType(type); t != null; t = t.BaseType)
        {
            FieldInfo f = t.GetField(field, All);
            if (f != null) return f;
        }
        throw new Exception("This version of Terraria isn't supported. Update the game and try again. (Missing " + type + "." + field + ")");
    }

    // The CLR keeps a field's offset in the low 27 bits of the third dword of its FieldDesc.
    public int Offset(string type, string field)
    {
        return Marshal.ReadInt32(Field(type, field).FieldHandle.Value, 8) & 0x7FFFFFF;
    }



    void LoadItemNames()
    {
        Dictionary<string, string> display = new Dictionary<string, string>();
        string res = game.GetManifestResourceNames().FirstOrDefault(r => r.EndsWith("en-US.Items.json"));
        if (res != null)
        {
            string json = Encoding.UTF8.GetString(ReadResource(res));
            Match section = Regex.Match(json, "\"ItemName\"\\s*:\\s*\\{(.*?)\\n\\s*\\}", RegexOptions.Singleline);
            foreach (Match m in Regex.Matches(section.Groups[1].Value, "\"(\\w+)\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\""))
                if (!m.Groups[2].Value.Contains("{")) display[m.Groups[1].Value] = Regex.Unescape(m.Groups[2].Value);
        }
        foreach (FieldInfo f in game.GetType("Terraria.ID.ItemID", true).GetFields(BindingFlags.Public | BindingFlags.Static))
        {
            if (!f.IsLiteral || f.FieldType != typeof(short)) continue;
            string shown;
            Items[Convert.ToInt32(f.GetRawConstantValue())] = display.TryGetValue(f.Name, out shown) ? shown : f.Name;
        }
    }

    public string ItemName(int id) { string n; return Items.TryGetValue(id, out n) ? n : "item " + id; }
}

// Read-only view of the running game.
public class GameMemory : IDisposable
{
    [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr OpenProcess(int access, bool inherit, int pid);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll")] static extern bool ReadProcessMemory(IntPtr h, IntPtr addr, byte[] buf, IntPtr size, out IntPtr read);
    [DllImport("kernel32.dll")] static extern IntPtr VirtualQueryEx(IntPtr h, IntPtr addr, out Region r, IntPtr size);
    [StructLayout(LayoutKind.Sequential)]
    struct Region { public IntPtr Base, AllocBase; public int AllocProtect; public IntPtr Size; public int State, Protect, Type; }

    const int ArrayData = 8;    // x86 arrays: method table, length, then the elements
    const int ObjectData = 4;   // x86 objects: method table, then the fields
    const string P = "Terraria.Projectile", Y = "Terraria.Player", I = "Terraria.Item", M = "Terraria.Main";

    readonly IntPtr handle;
    readonly GameInfo info;
    readonly System.Collections.Concurrent.ConcurrentDictionary<string, int> offsets = new System.Collections.Concurrent.ConcurrentDictionary<string, int>();
    [ThreadStatic] static byte[] four; // the fishing and hotkey threads both read
    // Lengths of Terraria's fixed-size lists. Locate() only accepts a match on all three.
    const int projectiles = 1001, players = 256, npcs = 201;
    uint refStatics, valueStatics;

    public const string NoAccess = "Windows refused access to Terraria. If the game runs as administrator, run this as administrator too.";

    public GameMemory(int pid, GameInfo info)
    {
        this.info = info;
        handle = OpenProcess(0x0410, false, pid); // query + read; no write access requested
        if (handle == IntPtr.Zero)
            throw new Exception(NoAccess);
    }

    public void Dispose() { CloseHandle(handle); }

    int Off(string type, string field)
    {
        int v; string key = type + "." + field;
        if (!offsets.TryGetValue(key, out v)) offsets[key] = v = info.Offset(type, field);
        return v;
    }

    byte[] Bytes(uint addr, int size)
    {
        byte[] b = new byte[size]; IntPtr n;
        if (!ReadProcessMemory(handle, new IntPtr(unchecked((int)addr)), b, new IntPtr(size), out n) || n.ToInt32() != size)
            throw new IOException("unreadable address");
        return b;
    }
    uint U32(uint addr)
    {
        IntPtr n;
        if (four == null) four = new byte[4];
        if (addr < 0x10000 || !ReadProcessMemory(handle, new IntPtr(unchecked((int)addr)), four, new IntPtr(4), out n) || n.ToInt32() != 4)
            throw new IOException("unreadable address");
        return BitConverter.ToUInt32(four, 0);
    }
    int I32(uint addr) { return unchecked((int)U32(addr)); }
    uint Ref(uint obj, string type, string field) { return U32(obj + ObjectData + (uint)Off(type, field)); }
    int Int(uint obj, string type, string field) { return unchecked((int)Ref(obj, type, field)); }
    bool Bool(uint obj, string type, string field) { return (Ref(obj, type, field) & 0xFF) != 0; }
    float FloatAt(uint array, int i) { return BitConverter.ToSingle(BitConverter.GetBytes(U32(array + ArrayData + (uint)(4 * i))), 0); }
    uint StaticRef(string field) { return U32(refStatics + (uint)Off(M, field)); }
    int StaticInt(string field) { return I32(valueStatics + (uint)Off(M, field)); }
    bool StaticBool(string field) { return (StaticInt(field) & 0xFF) != 0; }

    // Calls visit(address, bytes, count) for each block of the game's private writable memory.
    void Scan(Action<uint, byte[], int> visit)
    {
        const int Block = 1 << 20, Overlap = 4096;
        byte[] buf = new byte[Block + Overlap];
        long addr = 0x10000; Region r;
        while (addr < 0xFFFF0000L && VirtualQueryEx(handle, new IntPtr(unchecked((int)(uint)addr)), out r, new IntPtr(Marshal.SizeOf(typeof(Region)))) != IntPtr.Zero)
        {
            long start = unchecked((uint)r.Base.ToInt32()), size = unchecked((uint)r.Size.ToInt32());
            if (size == 0) break;
            bool writable = (r.Protect & 0x100) == 0 && (r.Protect & 0x44) != 0;
            if (r.State == 0x1000 && r.Type == 0x20000 && writable)
                for (long o = 0; o < size; o += Block)
                {
                    int want = (int)Math.Min(Block + Overlap, size - o); IntPtr n;
                    if (ReadProcessMemory(handle, new IntPtr(unchecked((int)(uint)(start + o))), buf, new IntPtr(want), out n))
                        visit((uint)(start + o), buf, n.ToInt32());
                }
            addr = start + size;
        }
    }

    // Finds the block of static fields of Terraria.Main. Its slots sit at known distances from
    // each other, so three arrays of the right lengths at the right spacing identify it.
    public bool Locate()
    {
        HashSet<uint> projArrays = new HashSet<uint>(), playerArrays = new HashSet<uint>(), npcArrays = new HashSet<uint>();
        Scan((at, b, n) =>
        {
            for (int i = 4; i + 4 <= n; i += 4)
            {
                int v = BitConverter.ToInt32(b, i);
                if (v == projectiles) projArrays.Add(at + (uint)i - 4);
                else if (v == players) playerArrays.Add(at + (uint)i - 4);
                else if (v == npcs) npcArrays.Add(at + (uint)i - 4);
            }
        });

        int dPlayer = Off(M, "player") - Off(M, "projectile"), dNpc = Off(M, "npc") - Off(M, "projectile");
        HashSet<uint> bases = new HashSet<uint>();
        Scan((at, b, n) =>
        {
            int lo = Math.Max(0, -Math.Min(dPlayer, dNpc)), hi = n - 4 - Math.Max(0, Math.Max(dPlayer, dNpc));
            for (int i = (lo + 3) & ~3; i <= hi; i += 4)
                if (projArrays.Contains(BitConverter.ToUInt32(b, i))
                    && playerArrays.Contains(BitConverter.ToUInt32(b, i + dPlayer))
                    && npcArrays.Contains(BitConverter.ToUInt32(b, i + dNpc)))
                    bases.Add(at + (uint)i - (uint)Off(M, "projectile"));
        });
        if (bases.Count == 0) return false;

        // The module's record of plain (int/bool) statics starts near a pointer to that block.
        List<KeyValuePair<uint, uint>> pairs = new List<KeyValuePair<uint, uint>>();
        Scan((at, b, n) =>
        {
            for (int i = 0; i + 4 <= n; i += 4)
            {
                uint v = BitConverter.ToUInt32(b, i);
                if (bases.Contains(v)) pairs.Add(new KeyValuePair<uint, uint>(v, at + (uint)i));
            }
        });
        foreach (KeyValuePair<uint, uint> pair in pairs)
            for (uint back = 0; back <= 32; back += 4)
            {
                refStatics = pair.Key; valueStatics = pair.Value - back;
                try { if (LooksRight()) return true; } catch (IOException) { }
            }
        refStatics = valueStatics = 0;
        return false;
    }

    bool LooksRight()
    {
        int w = StaticInt("maxTilesX"), h = StaticInt("maxTilesY"), me = StaticInt("myPlayer"), net = StaticInt("netMode");
        int sw = StaticInt("screenWidth"), sh = StaticInt("screenHeight");
        if (w < 1000 || w > 20000 || h < 300 || h > 10000 || me < 0 || me >= players || net < 0 || net > 2) return false;
        if (sw < 400 || sw > 16000 || sh < 300 || sh > 16000) return false;
        uint player = U32(StaticRef("player") + ArrayData + (uint)(4 * me));
        return Int(player, Y, "whoAmI") == me && I32(Ref(player, Y, "inventory") + 4) >= 58;
    }

    // Everything in the game's own table of fishing drops, sorted by name.
    public List<FishItem> ReadFishItems()
    {
        for (int attempt = 1; ; attempt++)
        {
            try { return TryReadFishItems(); }
            catch (IOException) { if (attempt == 20) throw new Exception("Couldn't read the game's fishing table."); }
            Thread.Sleep(100);
        }
    }

    List<FishItem> TryReadFishItems()
    {
        const string Rules = "Terraria.GameContent.FishDropRules.";
        HashSet<int> ids = new HashSet<int>();
        uint list = Ref(StaticRef("FishDropsDB"), Rules + "FishDropRuleList", "_rules");
        uint rules = Ref(list, "List", "_items");
        int count = Int(list, "List", "_size");
        if (count < 1 || count > 5000) throw new IOException("fishing table not ready");
        for (int i = 0; i < count; i++)
            ids.UnionWith(Ints(Ref(U32(rules + ArrayData + (uint)(4 * i)), Rules + "FishDropRule", "PossibleItems")));
        HashSet<int> quest = new HashSet<int>(Ints(StaticRef("anglerQuestItemNetIDs")));
        ids.Remove(0);
        if (ids.Any(id => !info.Items.ContainsKey(id))) throw new IOException("unknown item id");
        return ids.Select(id => new FishItem { Id = id, Name = info.ItemName(id), Quest = quest.Contains(id) })
            .OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    int[] Ints(uint array)
    {
        int n = I32(array + 4);
        if (n < 0 || n > 1000) throw new IOException("bad array");
        int[] v = new int[n];
        for (int i = 0; i < n; i++) v[i] = I32(array + ArrayData + (uint)(4 * i));
        return v;
    }

    uint Me()
    {
        int me = StaticInt("myPlayer");
        if (me < 0 || me >= players) throw new IOException("bad player index");
        return U32(StaticRef("player") + ArrayData + (uint)(4 * me));
    }

    int Selected(uint player) { return I32(player + ObjectData + (uint)(Off(Y, "selectedItemState") + Off("Terraria.Player+SelectedItemState", "selected"))); }

    public bool InWorld { get { return !StaticBool("gameMenu"); } }

    // The item ids the player carries, slot by slot (0 = empty). The first ten are the hotbar.
    public int[] ReadInventory()
    {
        uint inventory = Ref(Me(), Y, "inventory");
        int[] ids = new int[58];
        for (int i = 0; i < ids.Length; i++)
        {
            uint item = U32(inventory + ArrayData + (uint)(4 * i));
            ids[i] = Int(item, I, "stack") > 0 ? Int(item, I, "type") : 0;
        }
        return ids;
    }

    // Everything the Builds tab wants to know. The fields of other classes sit in the same blocks as those of Main.
    public Belongings ReadBelongings()
    {
        uint me = Me(); Belongings b = new Belongings { Character = Text(Ref(me, Y, "name")), World = Text(StaticRef("worldName")), Life = Int(me, Y, "statLifeMax"), Hardmode = StaticBool("hardMode"), Crimson = Flag("Terraria.WorldGen", "crimson") };
        int mode = Int(StaticRef("ActiveWorldFileData"), "Terraria.IO.WorldFileData", "GameMode"); b.Expert = mode == 1 || mode == 2;
        foreach (string list in new[] { "inventory", "armor", "miscEquips" }) Count(Ref(me, Y, list), b.Items);
        foreach (string bank in new[] { "bank", "bank2", "bank3", "bank4" }) Count(Ref(Ref(me, Y, bank), "Terraria.Chest", "item"), b.Items);
        foreach (string boss in Bosses) if (Flag("Terraria.NPC", boss)) b.Beaten.Add(boss);
        return b;
    }
    static readonly string[] Bosses = { "downedBoss1", "downedBoss2", "downedBoss3", "downedQueenBee", "downedMechBoss1", "downedMechBoss2", "downedMechBoss3", "downedPlantBoss", "downedGolemBoss", "downedFishron", "downedEmpressOfLight", "downedAncientCultist", "downedMoonlord" };

    bool Flag(string type, string field) { return (U32(valueStatics + (uint)Off(type, field)) & 0xFF) != 0; }

    void Count(uint array, Dictionary<int, int> into)
    {
        int n = I32(array + 4); if (n < 0 || n > 400) throw new IOException("bad item list");
        for (int i = 0; i < n; i++)
        {
            uint item = U32(array + ArrayData + (uint)(4 * i)); if (item == 0) continue;
            int id = Int(item, I, "type"), stack = Int(item, I, "stack"), old; if (id <= 0 || stack <= 0) continue;
            into.TryGetValue(id, out old); into[id] = old + stack;
        }
    }

    string Text(uint s)
    {
        if (s == 0) return ""; int n = I32(s + 4); if (n < 0 || n > 200) throw new IOException("bad text");
        return n == 0 ? "" : Encoding.Unicode.GetString(Bytes(s + 8, 2 * n));
    }

    public List<Drop> ReadDrops()
    {
        const string W = "Terraria.WorldItem";
        uint me = Me(), items = StaticRef("item"); int n = I32(items + 4); if (n < 0 || n > 2000) throw new IOException("bad item list");
        uint at = (uint)Off(W, "position"), mine = (uint)Off(Y, "position"); float x = Single(me + ObjectData + mine), y = Single(me + ObjectData + mine + 4);
        byte[] refs = Bytes(items + ArrayData, 4 * n); List<Drop> all = new List<Drop>();
        for (int i = 0; i < n; i++)
        {
            uint o = BitConverter.ToUInt32(refs, 4 * i); if (o == 0) continue;
            uint item = Ref(o, W, "<inner>k__BackingField"); if (item == 0) continue;
            int id = Int(item, I, "type"); if (id <= 0 || Int(item, I, "stack") <= 0) continue;
            all.Add(new Drop { Slot = i, Id = id, Dx = (Single(o + ObjectData + at) - x) / 16, Dy = (Single(o + ObjectData + at + 4) - y) / 16 });
        }
        return all;
    }
    float Single(uint addr) { return BitConverter.ToSingle(BitConverter.GetBytes(U32(addr)), 0); }

    public int SelectedSlot { get { return Selected(Me()); } }
    public bool UsingItem { get { return Int(Me(), Y, "itemAnimation") > 0; } }

    // False whenever a key press could end up in a text box or menu instead of the hotbar.
    public bool Playing
    {
        get
        {
            foreach (string busy in new[] { "gameMenu", "playerInventory", "drawingPlayerChat", "editSign", "editChest", "inFancyUI", "ingameOptionsWindow", "gamePaused" })
                if (StaticBool(busy)) return false;
            return !Bool(Me(), Y, "dead");
        }
    }

    public Snapshot Read()
    {
        Snapshot s = new Snapshot();
        s.Night = !StaticBool("dayTime"); s.BloodMoon = StaticBool("bloodMoon");
        if (StaticBool("gameMenu")) { s.Blocked = "you're in the menu"; return s; }

        int me = StaticInt("myPlayer");
        if (me < 0 || me >= players) throw new IOException("bad player index");
        uint player = U32(StaticRef("player") + ArrayData + (uint)(4 * me));

        uint inventory = Ref(player, Y, "inventory");
        int selected = Selected(player);
        bool pole = false;
        for (int i = 0; i < 58; i++)
        {
            uint item = U32(inventory + ArrayData + (uint)(4 * i));
            int stack = Int(item, I, "stack");
            if (stack > 0 && Int(item, I, "bait") > 0) s.BaitLeft += stack;
            if (i == selected) pole = stack > 0 && Int(item, I, "fishingPole") > 0;
        }

        if (Bool(player, Y, "dead")) s.Blocked = "your character is dead";
        else if (StaticBool("playerInventory")) s.Blocked = "close your inventory";
        else if (StaticBool("drawingPlayerChat")) s.Blocked = "chat is open";
        else if (StaticBool("gamePaused")) s.Blocked = "the game is paused";
        else if (!pole) s.Blocked = "hold your fishing pole";

        uint array = StaticRef("projectile");
        if (I32(array + 4) != projectiles) throw new IOException("projectile list moved");
        byte[] refs = Bytes(array + ArrayData, 4 * projectiles);
        uint type = U32(BitConverter.ToUInt32(refs, 0));
        for (int i = 0; i < projectiles - 1; i++)
        {
            uint p = BitConverter.ToUInt32(refs, 4 * i);
            if (!Bool(p, P, "active") || !Bool(p, P, "bobber") || Int(p, P, "owner") != me) continue;
            if (U32(p) != type) throw new IOException("projectile moved");
            uint ai = Ref(p, P, "ai"), local = Ref(p, P, "localAI");
            s.Bobbers.Add(new Bobber
            {
                Id = i, State = FloatAt(ai, 0), BiteTimer = FloatAt(ai, 1),
                Hooked = FloatAt(local, 1), Bait = FloatAt(local, 2), Wet = Bool(p, P, "wet")
            });
        }
        return s;
    }
}

public class Sprite { public int W, H; public int[] Pixels; } // premultiplied BGRA

public class FishItem
{
    public int Id; public string Name; public bool Quest; public Sprite Sprite;
}

// Reads item pictures from the installed game's own files.
public class SpriteLoader
{
    readonly string folder;
    static readonly ConstructorInfo decompressor = FindDecompressor();

    public SpriteLoader(string gameExe) { folder = Path.Combine(Path.GetDirectoryName(gameExe), "Content", "Images"); }

    // The files are compressed with a scheme that XNA, which Terraria needs to run, can unpack.
    static ConstructorInfo FindDecompressor()
    {
        try
        {
            return Assembly.Load("Microsoft.Xna.Framework, Version=4.0.0.0, Culture=neutral, PublicKeyToken=842cf8be1de50553")
                .GetType("Microsoft.Xna.Framework.Content.DecompressStream", true)
                .GetConstructor(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance, null, new[] { typeof(Stream), typeof(int), typeof(int) }, null);
        }
        catch (Exception) { return null; } // the app works without pictures
    }

    public Sprite Load(int item)
    {
        Sprite s = Load("Item_" + item);
        return s == null ? null : FirstFrame(s);
    }

    // The first of a picture's animation frames, which are stacked from top to bottom.
    public Sprite Load(string name, int frames)
    {
        Sprite s = Load(name);
        if (s == null || frames < 2) return s;
        return new Sprite { W = s.W, H = s.H / frames, Pixels = s.Pixels.Take(s.H / frames * s.W).ToArray() };
    }

    // Null when the picture is missing or in a format this doesn't know.
    Sprite Load(string name)
    {
        try
        {
            byte[] file = File.ReadAllBytes(Path.Combine(folder, name + ".xnb"));
            bool packed = (file[5] & 0x80) != 0;
            byte[] data;
            if (packed)
            {
                if (decompressor == null) return null;
                data = new byte[BitConverter.ToInt32(file, 10)];
                using (MemoryStream raw = new MemoryStream(file, 14, file.Length - 14))
                using (Stream s = (Stream)decompressor.Invoke(new object[] { raw, file.Length - 14, data.Length }))
                    for (int got = 0, n; got < data.Length; got += n)
                        if ((n = s.Read(data, got, data.Length - got)) <= 0) return null;
            }
            else data = file.Skip(10).ToArray();
            return Parse(data);
        }
        catch (Exception) { return null; }
    }

    static Sprite Parse(byte[] d)
    {
        int at = 0;
        for (int readers = Packed(d, ref at); readers > 0; readers--) { int name = Packed(d, ref at); at += name + 4; }
        Packed(d, ref at); Packed(d, ref at); // shared resources, type
        int format = BitConverter.ToInt32(d, at), w = BitConverter.ToInt32(d, at + 4), h = BitConverter.ToInt32(d, at + 8);
        at += 20;
        if (format != 0 || w < 1 || h < 1 || w > 4096 || h > 8192) return null;
        Sprite s = new Sprite { W = w, H = h, Pixels = new int[w * h] };
        for (int i = 0; i < s.Pixels.Length; i++, at += 4)
            s.Pixels[i] = d[at + 3] << 24 | d[at] << 16 | d[at + 1] << 8 | d[at + 2];
        return s;
    }

    // Food and drink pictures stack their animation frames in one tall image, split by empty rows.
    static Sprite FirstFrame(Sprite s)
    {
        if (s.H < s.W * 2) return s;
        Func<int, bool> empty = y => { for (int x = 0; x < s.W; x++) if (s.Pixels[y * s.W + x] != 0) return false; return true; };
        int top = 0; while (top < s.H && empty(top)) top++;
        int end = top; while (end < s.H && !empty(end)) end++;
        if (end - top < 8 || end >= s.H - 8) return s;
        return new Sprite { W = s.W, H = end - top, Pixels = s.Pixels.Skip(top * s.W).Take((end - top) * s.W).ToArray() };
    }

    static int Packed(byte[] d, ref int at)
    {
        int v = 0, shift = 0; byte b;
        do { b = d[at++]; v |= (b & 0x7F) << shift; shift += 7; } while ((b & 0x80) != 0);
        return v;
    }
}

// What the menu is set to. Replaced as a whole when anything changes, so the fishing thread
// always sees a consistent set, even mid-session.
public class Settings
{
    public bool Everything = true, Enemies, StopAfter = true;
    public HashSet<int> Items = new HashSet<int>();

    // got: what has been landed since fishing started. When stopping after one of each, what's already
    // landed is let go, because that uses no bait.
    public bool Reel(int hooked, HashSet<int> got)
    {
        if (Everything) return hooked > 0 || Enemies;
        return Items.Contains(hooked) && !(StopAfter && got.Contains(hooked));
    }
    public bool Finish(HashSet<int> got) { return !Everything && StopAfter && Items.Count > 0 && Items.All(got.Contains); }
}

// Counts for this session and for all time. The latter and the menu choices are kept in a small text file.
public class Stats
{
    public readonly Dictionary<int, int> Session = new Dictionary<int, int>(), AllTime = new Dictionary<int, int>();
    public int Caught, LetGo, Lost;
    public double Seconds;
    public readonly SortedDictionary<string, string> Other = new SortedDictionary<string, string>(); // choices from the other tabs

    public void Reset(bool everything)
    {
        Session.Clear(); Caught = LetGo = Lost = 0; Seconds = 0;
        if (everything) AllTime.Clear();
    }

    public void Add(Happening what, int id)
    {
        if (what == Happening.LetGo) LetGo++;
        else if (what == Happening.Snapped) Lost++;
        else if (what == Happening.Caught)
        {
            Caught++;
            Session[id] = Of(Session, id) + 1;
            AllTime[id] = Of(AllTime, id) + 1;
        }
    }
    public static int Of(Dictionary<int, int> d, int id) { int n; return d.TryGetValue(id, out n) ? n : 0; }

    // Null for the first minute, when a rate would only be noise.
    public int? PerHour { get { return Seconds < 60 ? (int?)null : (int)Math.Round(Caught * 3600 / Seconds); } }

    public void Save(string path, Settings s)
    {
        List<string> lines = new List<string> { "everything=" + s.Everything, "enemies=" + s.Enemies, "stopafter=" + s.StopAfter, "items=" + string.Join(",", s.Items.OrderBy(i => i)) };
        lines.AddRange(Other.Select(p => p.Key + "=" + p.Value));
        lines.AddRange(AllTime.OrderBy(p => p.Key).Select(p => "caught." + p.Key + "=" + p.Value));
        File.WriteAllLines(path + ".new", lines);
        if (File.Exists(path)) File.Replace(path + ".new", path, null); else File.Move(path + ".new", path);
    }

    public Settings Load(string path)
    {
        Settings s = new Settings();
        if (!File.Exists(path)) return s;
        foreach (string line in File.ReadAllLines(path))
        {
            string[] kv = line.Split(new[] { '=' }, 2); bool b; int n, id;
            if (kv.Length != 2) continue;
            if (kv[0] == "everything" && bool.TryParse(kv[1], out b)) s.Everything = b;
            else if (kv[0] == "enemies" && bool.TryParse(kv[1], out b)) s.Enemies = b;
            else if (kv[0] == "stopafter" && bool.TryParse(kv[1], out b)) s.StopAfter = b;
            else if (kv[0] == "item" || kv[0] == "items") // version 1 had a single "item"
                s.Items.UnionWith(kv[1].Split(',').Select(x => int.TryParse(x, out n) ? n : 0).Where(x => x > 0));
            else if (kv[0].StartsWith("caught.") && int.TryParse(kv[0].Substring(7), out id) && int.TryParse(kv[1], out n)) AllTime[id] = n;
            else if (kv[0] != "") Other[kv[0]] = kv[1];
        }
        return s;
    }
}

public enum Phase { Offline, Connecting, Idle, Casting, Waiting, Biting, Reeling }

// What the window should show right now.
public class View
{
    public Phase Phase; public bool Fishing, Night, BloodMoon;
    public string Blocked;   // why fishing is on hold, or null
    public string Note;      // an error, or why it last stopped
    public int Hooked, Bait = -1;
    public bool Same(View v)
    {
        return v != null && Phase == v.Phase && Fishing == v.Fishing && Night == v.Night && BloodMoon == v.BloodMoon
            && Blocked == v.Blocked && Note == v.Note && Hooked == v.Hooked && Bait == v.Bait;
    }
}

// Runs on its own thread: connects to the game, watches it, and clicks while fishing.
public class Engine
{
    [StructLayout(LayoutKind.Sequential)] struct Point { public int X, Y; }
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr hwnd, int how);
    [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr hwnd, out int pid);
    [DllImport("user32.dll")] static extern bool GetCursorPos(out Point p);
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] static extern void mouse_event(uint flags, uint dx, uint dy, uint data, UIntPtr extra);

    public volatile Settings Settings = new Settings();
    public volatile string KnownExe;         // where Terraria was last time, or null
    public volatile GameMemory Memory;       // the running game once connected, or null
    public volatile int GameId;
    volatile bool toggle;
    GameInfo info; SpriteLoader sprites; View last; string note;

    // All raised on the engine's thread.
    public event Action<string> Log = delegate { };
    public event Action<View> Changed = delegate { };
    public event Action<Happening, int> Happened = delegate { };
    public event Action<List<FishItem>> Items = delegate { };
    public event Action<int[], int> Carrying = delegate { }; // inventory (null when not in a world) and selected slot

    public event Action<Belongings> Looked = delegate { }; // for the Builds tab, null when not in a world

    public event Action<List<Drop>> Dropped = delegate { };
    public event Action<bool, string> Switched = delegate { };

    // The installed game: running, where it was last time, or in one of Steam's folders.
    public static string FindGame(string known)
    {
        try
        {
            Process game = Process.GetProcessesByName("Terraria").FirstOrDefault();
            if (game != null) return game.MainModule.FileName;
        }
        catch (Exception) { }
        if (known != null && File.Exists(known)) return known;
        try
        {
            string steam = Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
            if (steam == null) return null;
            List<string> folders = new List<string> { steam };
            string list = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
            if (File.Exists(list))
                foreach (Match m in Regex.Matches(File.ReadAllText(list), "\"path\"\\s*\"([^\"]+)\"")) folders.Add(m.Groups[1].Value.Replace(@"\\", @"\"));
            return folders.Select(f => Path.Combine(f, "steamapps", "common", "Terraria", "Terraria.exe").Replace('/', '\\')).FirstOrDefault(File.Exists);
        }
        catch (Exception) { return null; }
    }

    public void Start() { new Thread(Run) { IsBackground = true }.Start(); }
    public void Toggle() { toggle = true; }

    public void ShowGame()
    {
        Process game = Process.GetProcessesByName("Terraria").FirstOrDefault();
        if (game == null) return;
        if (IsIconic(game.MainWindowHandle)) ShowWindow(game.MainWindowHandle, 9);
        SetForegroundWindow(game.MainWindowHandle);
    }

    void Show(View v)
    {
        v.Note = note;
        if (v.Same(last)) return;
        last = v; Changed(v);
    }

    void Run()
    {
        while (true)
        {
            try { Session(); }
            catch (Exception e) { note = e.Message; Show(new View { Phase = Phase.Offline }); }
            Thread.Sleep(2000);
        }
    }

    void Session()
    {
        Process game = Process.GetProcessesByName("Terraria").FirstOrDefault();
        if (game == null) { note = null; Show(new View { Phase = Phase.Offline }); return; }
        Show(new View { Phase = Phase.Connecting });
        try
        {
            string exe = game.MainModule.FileName;
            KnownExe = exe;
            if (info == null) { info = new GameInfo(exe); sprites = new SpriteLoader(exe); }
        }
        catch (System.ComponentModel.Win32Exception) { throw new Exception(GameMemory.NoAccess); }

        using (GameMemory memory = new GameMemory(game.Id, info))
        {
            while (!memory.Locate())
            {
                if (game.HasExited) return;
                note = "Enter your world and this will connect."; Show(new View { Phase = Phase.Connecting });
                Thread.Sleep(3000);
            }
            List<FishItem> items = memory.ReadFishItems();
            foreach (FishItem i in items) i.Sprite = sprites.Load(i.Id);
            Items(items);
            note = null; toggle = false;
            GameId = game.Id; Memory = memory;
            try { Fish(game, memory); } finally { Memory = null; Carrying(null, -1); Looked(null); }
            note = null;
        }
    }

    public static bool Focused(int pid) { int p; GetWindowThreadProcessId(GetForegroundWindow(), out p); return p == pid; }

    static void Click(Point aim)
    {
        SetCursorPos(aim.X, aim.Y);
        Thread.Sleep(40);
        mouse_event(0x0002, 0, 0, 0, UIntPtr.Zero);
        try { Thread.Sleep(80); } finally { mouse_event(0x0004, 0, 0, 0, UIntPtr.Zero); }
    }

    static View ViewOf(Snapshot s, bool fishing)
    {
        View v = new View { Fishing = fishing, Bait = s.BaitLeft, Night = s.Night, BloodMoon = s.BloodMoon, Blocked = s.Blocked };
        Bobber bite = s.Bobbers.FirstOrDefault(b => b.Biting);
        if (bite != null) { v.Phase = Phase.Biting; v.Hooked = (int)bite.Hooked; }
        else if (s.Bobbers.Any(b => b.State == 0)) v.Phase = Phase.Waiting;
        else if (s.Bobbers.Count > 0) v.Phase = Phase.Reeling;
        else v.Phase = fishing ? Phase.Casting : Phase.Idle;
        return v;
    }

    void Fish(Process game, GameMemory memory)
    {
        Stopwatch clock = Stopwatch.StartNew();
        Fisher fisher = null; Point aim = new Point(); long lastGood = 0; string lastLog = null;
        Action<string> say = t => { lastLog = t; Log(t); };
        HashSet<int> got = new HashSet<int>(); long nextLook = 0, nextCount = 0, nextDrop = 0; string looked = "";
        while (!game.HasExited)
        {
            Thread.Sleep(50);
            if (toggle)
            {
                toggle = false;
                if (fisher != null) { fisher = null; note = null; Log("Stopped."); Switched(false, null); }
                else if (!Settings.Everything && Settings.Items.Count == 0) note = "Choose at least one item from the list first.";
                else if (!Focused(game.Id)) note = "Switch to Terraria and aim before you press F6.";
                else
                {
                    GetCursorPos(out aim);
                    got.Clear();
                    fisher = new Fisher(info.ItemName, id => Settings.Reel(id, got), id => { got.Add(id); return Settings.Finish(got); }, say);
                    fisher.On += (what, id) => Happened(what, id);
                    lastGood = clock.ElapsedMilliseconds; note = null;
                    Log(Settings.Everything ? "Fishing for everything." : "Fishing for " + string.Join(", ", Settings.Items.Select(info.ItemName)) + ".");
                    Switched(true, Settings.Everything ? "everything" : Settings.Items.Count == 1 ? info.ItemName(Settings.Items.First()) : Settings.Items.Count + " items");
                }
            }

            if (clock.ElapsedMilliseconds >= nextLook)
            {
                nextLook = clock.ElapsedMilliseconds + 300;
                try
                {
                    int[] carried = memory.InWorld ? memory.ReadInventory() : null; int slot = carried == null ? -1 : memory.SelectedSlot;
                    string now = slot + ":" + (carried == null ? "" : string.Join(",", carried));
                    if (now != looked) { looked = now; Carrying(carried, slot); }
                }
                catch (IOException) { } // the next look will do
            }

            if (clock.ElapsedMilliseconds >= nextCount)
            {
                nextCount = clock.ElapsedMilliseconds + 2000;
                try { Looked(memory.InWorld ? memory.ReadBelongings() : null); }
                catch (IOException) { }
                catch (Exception e) { nextCount = long.MaxValue; Log("The Builds tab can't follow this version of the game. " + e.Message); } // fishing goes on
            }

            if (clock.ElapsedMilliseconds >= nextDrop)
            {
                nextDrop = clock.ElapsedMilliseconds + 300;
                try { Dropped(memory.InWorld ? memory.ReadDrops() : null); }
                catch (IOException) { }
                catch (Exception e) { nextDrop = long.MaxValue; Log("Notifications can't see items on the ground in this version of the game. " + e.Message); }
            }

            Snapshot s;
            try { s = memory.Read(); lastGood = clock.ElapsedMilliseconds; }
            catch (IOException)
            {
                // Normal for an instant while the game tidies its memory.
                if (clock.ElapsedMilliseconds - lastGood > 3000)
                {
                    Log("Lost track of the game's data. Reconnecting.");
                    memory.Locate();
                    lastGood = clock.ElapsedMilliseconds;
                }
                continue;
            }
            if (fisher != null && !Focused(game.Id)) s.Blocked = "switch back to Terraria";
            Show(ViewOf(s, fisher != null));
            if (fisher == null) continue;

            Act act = fisher.Step(s, clock.ElapsedMilliseconds);
            if (act == Act.Click && Focused(game.Id)) Click(aim);
            else if (act == Act.Stop)
            {
                fisher = null; note = lastLog;
                Log("Stopped."); Switched(false, lastLog);
                Show(ViewOf(s, false));
                Console.Beep(880, 250); Console.Beep(1175, 400);
            }
        }
        Log("Terraria closed.");
    }
}
