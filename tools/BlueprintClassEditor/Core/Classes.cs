using System;
using System.Collections.Generic;
using System.IO;
using VariantGroupEditor.Core;

namespace BlueprintClassEditor.Core
{
    /// <summary>How the game names things in a blueprint class entry.</summary>
    public static class Keys
    {
        /// <summary>
        /// The name of the blueprint the game makes for a block: the block's id as the
        /// game writes it, with every "MyObjectBuilder_" taken out. A block without a
        /// subtype is "Door/(null)".
        /// </summary>
        public static string OfBlock(BlockId id)
        {
            string text = id.LongType + "/" + (id.Subtype.Length == 0 ? "(null)" : id.Subtype);
            return text.Replace(BlockId.Prefix, "");
        }
    }

    /// <summary>What the game's own files say about blueprint classes.</summary>
    public sealed class GameClasses
    {
        public string ContentFolder = "";
        public readonly Dictionary<string, ClassDef> Classes = new Dictionary<string, ClassDef>(StringComparer.Ordinal);
        public readonly List<string> ClassOrder = new List<string>();
        /// <summary>For each blueprint the classes it is in, in the files' order.</summary>
        public readonly Dictionary<string, List<string>> Entries = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        public readonly List<string> EntryOrder = new List<string>();
        public readonly Dictionary<string, BlueprintDef> Blueprints = new Dictionary<string, BlueprintDef>(StringComparer.Ordinal);
        public readonly List<string> BlueprintOrder = new List<string>();
        public readonly List<Producer> Producers = new List<Producer>();
        public readonly List<string> Problems = new List<string>();
        public int EntryCount;

        /// <summary>Files larger than this are not looked into (the particle list is 27 MB).</summary>
        const long LargeFile = 8 * 1024 * 1024;

        static readonly List<string> None = new List<string>();

        public bool Found { get { return Classes.Count > 0; } }

        public List<string> ClassesOf(string key)
        {
            List<string> found;
            return Entries.TryGetValue(key, out found) ? found : None;
        }

        public static GameClasses Load(string contentFolder)
        {
            GameClasses game = new GameClasses();
            game.ContentFolder = contentFolder ?? "";
            string data = Folders.Sub(contentFolder, "Data");
            if (data == null) return game;
            List<string> files = Folders.SbcFiles(data, false);
            string cubes = Folders.Sub(data, "CubeBlocks");
            if (cubes != null) files.AddRange(Folders.SbcFiles(cubes, true));
            foreach (string file in files)
            {
                try
                {
                    if (new FileInfo(file).Length > LargeFile) continue;
                    string text = File.ReadAllText(file);
                    if (!ClassDocument.Worth(text)) continue;
                    ClassDocument doc = ClassDocument.Parse(text);
                    doc.Path = file;
                    if (doc.Problem != null) game.Problems.Add(file + ": " + doc.Problem);
                    game.Add(doc);
                }
                catch (IOException e) { game.Problems.Add(file + ": " + e.Message); }
                catch (UnauthorizedAccessException e) { game.Problems.Add(file + ": " + e.Message); }
            }
            return game;
        }

        public void Add(ClassDocument doc)
        {
            foreach (ClassDef c in doc.Classes)
            {
                if (!Classes.ContainsKey(c.Subtype)) ClassOrder.Add(c.Subtype);
                Classes[c.Subtype] = c;
            }
            foreach (EntryRef e in doc.Entries)
            {
                if (e.Key.Length == 0 || e.Class.Length == 0) continue;
                List<string> classes;
                if (!Entries.TryGetValue(e.Key, out classes))
                {
                    if (!e.Enabled) continue;
                    classes = new List<string>();
                    Entries[e.Key] = classes;
                    EntryOrder.Add(e.Key);
                }
                if (!e.Enabled) classes.Remove(e.Class);
                else if (!classes.Contains(e.Class)) { classes.Add(e.Class); EntryCount++; }
            }
            foreach (BlueprintDef b in doc.Blueprints)
            {
                b.File = doc.Path;
                if (!Blueprints.ContainsKey(b.Subtype)) BlueprintOrder.Add(b.Subtype);
                Blueprints[b.Subtype] = b;
            }
            Producers.AddRange(doc.Producers);
        }
    }

    /// <summary>A mod with what its files say about blueprint classes.</summary>
    public sealed class ModClasses
    {
        public ModData Mod;
        /// <summary>The mod's files that hold entries, notes, classes, item blueprints or blocks that make things.</summary>
        public readonly List<ClassDocument> Files = new List<ClassDocument>();
        public readonly Dictionary<string, BlueprintDef> Blueprints = new Dictionary<string, BlueprintDef>(StringComparer.Ordinal);
        public readonly List<string> BlueprintOrder = new List<string>();
        public readonly Dictionary<string, ClassDef> Classes = new Dictionary<string, ClassDef>(StringComparer.Ordinal);
        public readonly List<Producer> Producers = new List<Producer>();
        public readonly List<string> Problems = new List<string>();
        /// <summary>A mod from the Workshop: Steam writes over it, so it is shown and not changed.</summary>
        public bool ReadOnly;

        public string Name { get { return Mod.Name; } }

        public static ModClasses Load(ModData mod)
        {
            ModClasses m = new ModClasses();
            m.Mod = mod;
            m.ReadOnly = IsWorkshop(mod.Folder);
            m.Read();
            return m;
        }

        /// <summary>True for a folder below Steam's Workshop downloads (steamapps\workshop\content).</summary>
        public static bool IsWorkshop(string folder)
        {
            string path = (folder ?? "").Replace('/', '\\');
            return path.IndexOf(@"\steamapps\workshop\", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>Reads the mod's files again, after a change or when asked to.</summary>
        public void Reload()
        {
            Mod.Reload();
            Read();
        }

        void Read()
        {
            Files.Clear();
            Blueprints.Clear();
            BlueprintOrder.Clear();
            Classes.Clear();
            Producers.Clear();
            Problems.Clear();
            if (Mod.DataFolder.Length == 0) return;
            foreach (string file in Folders.SbcFiles(Mod.DataFolder, true))
            {
                try
                {
                    string text = File.ReadAllText(file);
                    if (!ClassDocument.Worth(text)) continue;
                    ClassDocument doc = ClassDocument.Load(file);
                    if (!doc.HasAnything) continue;
                    if (doc.Problem != null) Problems.Add(file + ": " + doc.Problem);
                    Add(doc);
                }
                catch (IOException e) { Problems.Add(file + ": " + e.Message); }
                catch (UnauthorizedAccessException e) { Problems.Add(file + ": " + e.Message); }
            }
        }

        /// <summary>Takes a file in. Used by <see cref="Read"/> and by checks that have no folder.</summary>
        public void Add(ClassDocument doc)
        {
            Files.Add(doc);
            foreach (BlueprintDef b in doc.Blueprints)
            {
                b.File = doc.Path;
                if (!Blueprints.ContainsKey(b.Subtype)) BlueprintOrder.Add(b.Subtype);
                Blueprints[b.Subtype] = b;
            }
            foreach (ClassDef c in doc.Classes) Classes[c.Subtype] = c;
            Producers.AddRange(doc.Producers);
        }

        /// <summary>The classes the mod's own entries put a blueprint into, in the files' order.</summary>
        public List<string> ClassesOf(string key)
        {
            List<string> classes = new List<string>();
            foreach (ClassDocument doc in Files)
            {
                foreach (EntryRef e in doc.Entries)
                {
                    if (e.Enabled && e.Key == key && e.Class.Length > 0 && !classes.Contains(e.Class)) classes.Add(e.Class);
                }
            }
            return classes;
        }

        /// <summary>The classes the mod takes a blueprint out of (entries with Enabled false).</summary>
        public List<string> SwitchedOff(string key)
        {
            List<string> classes = new List<string>();
            foreach (ClassDocument doc in Files)
            {
                foreach (EntryRef e in doc.Entries)
                {
                    if (!e.Enabled && e.Key == key && !classes.Contains(e.Class)) classes.Add(e.Class);
                }
            }
            return classes;
        }

        public bool OnPurpose(string key)
        {
            foreach (ClassDocument doc in Files)
            {
                if (doc.NoteFor(key) != null) return true;
            }
            return false;
        }

        /// <summary>Every name the mod has an entry or a note for, in the files' order.</summary>
        public List<string> Named()
        {
            List<string> keys = new List<string>();
            foreach (ClassDocument doc in Files)
            {
                foreach (EntryRef e in doc.Entries)
                {
                    if (e.Key.Length > 0 && !keys.Contains(e.Key)) keys.Add(e.Key);
                }
                foreach (NoteRef n in doc.Notes)
                {
                    if (!keys.Contains(n.Key)) keys.Add(n.Key);
                }
            }
            return keys;
        }

        /// <summary>
        /// The file a new entry goes into. Of the mod's files with a list of entries it is
        /// the one whose entries are named most like the new one, so a mod that keeps a
        /// file of entries per kind of block gets the line where its author would have
        /// put it. A mod without a list gets a new file.
        /// </summary>
        public string FileForEntries(string key)
        {
            return FileForEntries(Files, Mod != null ? Mod.DataFolder : "", Mod != null ? Mod.Folder : "", key);
        }

        public static string FileForEntries(IList<ClassDocument> files, string dataFolder, string modFolder, string key)
        {
            string best = null;
            int bestLike = -1;
            foreach (ClassDocument doc in files)
            {
                if (doc.Sections.Count == 0 || doc.Problem != null) continue;
                int like = 0;
                foreach (EntryRef e in doc.Entries) like = Math.Max(like, SameStart(e.Key, key));
                if (like > bestLike) { bestLike = like; best = doc.Path; }
            }
            if (best != null) return best;
            // A file of that name that is there already gets the list added to it.
            string data = !string.IsNullOrEmpty(dataFolder) ? dataFolder : Path.Combine(modFolder ?? "", "Data");
            return Path.Combine(data, "BlueprintClassEntries.sbc");
        }

        static int SameStart(string a, string b)
        {
            int n = 0;
            while (n < a.Length && n < b.Length && a[n] == b[n]) n++;
            return n;
        }
    }

    /// <summary>The game and one mod together: who a name belongs to, what a class is, who uses it.</summary>
    public sealed class World
    {
        public readonly GameData Game;
        public readonly GameClasses Classes;
        public readonly ModClasses Mod;

        readonly Dictionary<string, BlockInfo> gameBlocks = new Dictionary<string, BlockInfo>(StringComparer.Ordinal);
        readonly Dictionary<string, BlockInfo> modBlocks = new Dictionary<string, BlockInfo>(StringComparer.Ordinal);

        public World(GameData game, GameClasses classes, ModClasses mod)
        {
            Game = game ?? new GameData();
            Classes = classes ?? new GameClasses();
            Mod = mod;
            foreach (BlockInfo info in Game.Catalog.InOrder) gameBlocks[Keys.OfBlock(info.Id)] = Game.Catalog.Get(info.Id);
            if (mod != null && mod.Mod != null)
            {
                foreach (BlockInfo info in mod.Mod.Catalog.InOrder) modBlocks[Keys.OfBlock(info.Id)] = mod.Mod.Catalog.Get(info.Id);
            }
        }

        BlockCatalog ModCatalog { get { return Mod != null && Mod.Mod != null ? Mod.Mod.Catalog : null; } }

        public BlockInfo ModBlock(string key)
        {
            BlockInfo info;
            return modBlocks.TryGetValue(key, out info) ? info : null;
        }

        public BlockInfo GameBlock(string key)
        {
            BlockInfo info;
            return gameBlocks.TryGetValue(key, out info) ? info : null;
        }

        public BlockInfo Block(string key) { return ModBlock(key) ?? GameBlock(key); }

        public BlueprintDef ModBlueprint(string key)
        {
            BlueprintDef b;
            return Mod != null && Mod.Blueprints.TryGetValue(key, out b) ? b : null;
        }

        public BlueprintDef GameBlueprint(string key)
        {
            BlueprintDef b;
            return Classes.Blueprints.TryGetValue(key, out b) ? b : null;
        }

        public BlueprintDef Blueprint(string key) { return ModBlueprint(key) ?? GameBlueprint(key); }

        public string Text(string key) { return BlockCatalog.Text(key, ModCatalog, Game.Catalog); }

        /// <summary>The name a player reads for a block or an item blueprint. Empty when there is none.</summary>
        public string NameOf(string key)
        {
            BlockInfo block = Block(key);
            if (block != null) return Text(block.DisplayName);
            BlueprintDef b = Blueprint(key);
            if (b == null) return "";
            string name = Text(b.DisplayName);
            return name.Length > 0 ? name : b.Subtype;
        }

        /// <summary>"Large block", "Component" and the like.</summary>
        public string KindOf(string key)
        {
            BlockInfo block = Block(key);
            if (block != null) return block.CubeSize.Length > 0 ? block.CubeSize + " block" : "Block";
            BlueprintDef b = Blueprint(key);
            return b == null ? "" : ResultKind(b.ResultType);
        }

        public static string ResultKind(string resultType)
        {
            switch (resultType)
            {
                case "": return "Item";
                case "AmmoMagazine": return "Ammo";
                case "PhysicalGunObject": return "Tool or weapon";
                case "OxygenContainerObject": return "Oxygen bottle";
                case "GasContainerObject": return "Gas bottle";
                case "ConsumableItem": return "Consumable";
                case "SeedItem": return "Seeds";
                case "PhysicalObject": return "Item";
                default: return resultType;
            }
        }

        public bool ClassExists(string cls)
        {
            return Classes.Classes.ContainsKey(cls) || (Mod != null && Mod.Classes.ContainsKey(cls));
        }

        /// <summary>Every class there is: the game's in its order, then the mod's own.</summary>
        public List<string> ClassList()
        {
            List<string> all = new List<string>(Classes.ClassOrder);
            if (Mod != null)
            {
                foreach (string cls in Mod.Classes.Keys)
                {
                    if (!all.Contains(cls)) all.Add(cls);
                }
            }
            return all;
        }

        /// <summary>The words on a class's tab, like "Large Blocks".</summary>
        public string TabName(string cls)
        {
            ClassDef c = null;
            if (Mod == null || !Mod.Classes.TryGetValue(cls, out c)) Classes.Classes.TryGetValue(cls, out c);
            if (c == null) return "";
            string text = Text(c.DisplayName);
            int line = text.IndexOf('\n');
            return (line >= 0 ? text.Substring(0, line) : text).Trim();
        }

        /// <summary>The blocks that offer a class, the mod's own included.</summary>
        public List<Producer> Users(string cls)
        {
            List<Producer> users = new List<Producer>();
            List<Producer> all = new List<Producer>();
            if (Mod != null) all.AddRange(Mod.Producers);
            foreach (Producer p in Classes.Producers)
            {
                bool replaced = false;
                if (Mod != null)
                {
                    foreach (Producer own in Mod.Producers) if (own.Id.Equals(p.Id)) replaced = true;
                }
                if (!replaced) all.Add(p);
            }
            foreach (Producer p in all)
            {
                if (p.Classes.Contains(cls)) users.Add(p);
            }
            return users;
        }

        /// <summary>The names of the blocks that offer a class: "Assembler, Industrial Assembler". Each name once.</summary>
        public string UserNames(string cls, int most)
        {
            List<string> names = new List<string>();
            foreach (Producer p in Users(cls))
            {
                string name = Text(p.DisplayName);
                if (name.Length == 0) name = p.Id.ToString();
                if (!names.Contains(name)) names.Add(name);
            }
            if (names.Count == 0) return "";
            if (names.Count > most)
            {
                int more = names.Count - most;
                names.RemoveRange(most, more);
                return string.Join(", ", names.ToArray()) + " and " + more + " more";
            }
            return string.Join(", ", names.ToArray());
        }

        /// <summary>A class as a line of text: "LargeBlocks: the Large Blocks tab of Assembler, Industrial Assembler".</summary>
        public string ClassLabel(string cls)
        {
            if (!ClassExists(cls)) return cls + ": no class of this name";
            string tab = TabName(cls), users = UserNames(cls, 4);
            return cls + ": " + (tab.Length > 0 ? "the " + tab + " tab" : "a tab")
                 + (users.Length > 0 ? " of " + users : ", which no block offers");
        }

        /// <summary>The names of some blueprints, for a line of text.</summary>
        public string Names(IList<string> keys, int most)
        {
            List<string> names = new List<string>();
            for (int i = 0; i < keys.Count && i < most; i++)
            {
                string name = NameOf(keys[i]);
                names.Add(name.Length > 0 ? name : keys[i]);
            }
            string text = string.Join(", ", names.ToArray());
            return keys.Count > most ? text + " and " + (keys.Count - most) + " more" : text;
        }
    }
}
