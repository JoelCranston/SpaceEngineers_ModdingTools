using System;
using System.Collections.Generic;
using VariantGroupEditor.Core;

namespace BlueprintClassEditor.Core
{
    /// <summary>The classes proposed for a block or an item blueprint, and what they were taken from.</summary>
    public sealed class Suggestion
    {
        public static readonly string[] None = new string[0];
        public string[] Classes = None;
        /// <summary>A sentence on what the game does, like "The game's 909 large blocks are in LargeBlocks."</summary>
        public string Why = "";

        public bool Has { get { return Classes.Length > 0; } }
    }

    /// <summary>
    /// Proposes classes from what the game's own blocks and blueprints of the same kind
    /// are in: every class that more than half of them have. Blocks are compared by type
    /// and size, and by size alone when that gives nothing (the game's jump drives are one
    /// plain and one Prototech). Item blueprints are compared by the kind of thing they make.
    /// </summary>
    public sealed class Suggester
    {
        sealed class Count
        {
            public int Total;
            public readonly Dictionary<string, int> PerClass = new Dictionary<string, int>(StringComparer.Ordinal);
            public readonly List<string> Order = new List<string>();

            public void Add(List<string> classes)
            {
                Total++;
                foreach (string c in classes)
                {
                    int n;
                    if (!PerClass.TryGetValue(c, out n)) Order.Add(c);
                    PerClass[c] = n + 1;
                }
            }

            public string[] Most()
            {
                List<string> most = new List<string>();
                foreach (string c in Order)
                {
                    if (PerClass[c] * 2 > Total) most.Add(c);
                }
                return most.ToArray();
            }
        }

        readonly Dictionary<string, Count> byTypeAndSize = new Dictionary<string, Count>(StringComparer.Ordinal);
        readonly Dictionary<string, Count> bySize = new Dictionary<string, Count>(StringComparer.Ordinal);
        readonly Dictionary<string, Count> byResult = new Dictionary<string, Count>(StringComparer.Ordinal);

        public Suggester(GameData game, GameClasses classes)
        {
            if (game == null || classes == null) return;
            foreach (BlockInfo first in game.Catalog.InOrder)
            {
                BlockInfo info = game.Catalog.Get(first.Id);
                if (!info.Public) continue;
                List<string> has = classes.ClassesOf(Keys.OfBlock(info.Id));
                if (has.Count == 0) continue;
                In(byTypeAndSize, info.Id.Type + "|" + info.CubeSize).Add(has);
                In(bySize, info.CubeSize).Add(has);
            }
            foreach (string subtype in classes.BlueprintOrder)
            {
                BlueprintDef b = classes.Blueprints[subtype];
                List<string> has = classes.ClassesOf(subtype);
                if (has.Count == 0 || b.ResultType.Length == 0) continue;
                In(byResult, b.ResultType).Add(has);
            }
        }

        static Count In(Dictionary<string, Count> counts, string key)
        {
            Count c;
            if (!counts.TryGetValue(key, out c))
            {
                c = new Count();
                counts[key] = c;
            }
            return c;
        }

        public Suggestion ForBlock(BlockInfo info)
        {
            Suggestion s = new Suggestion();
            if (info == null) return s;
            string size = info.CubeSize.ToLowerInvariant();
            Count c;
            if (byTypeAndSize.TryGetValue(info.Id.Type + "|" + info.CubeSize, out c))
            {
                s.Classes = c.Most();
                if (s.Has)
                {
                    s.Why = c.Total == 1
                        ? "The game's " + size + " block of this type is in " + Join(s.Classes) + "."
                        : "The game's " + c.Total + " " + size + " blocks of this type are in " + Join(s.Classes) + ".";
                    return s;
                }
            }
            if (bySize.TryGetValue(info.CubeSize, out c))
            {
                s.Classes = c.Most();
                if (s.Has) s.Why = "The game's " + size + " blocks are in " + Join(s.Classes) + ".";
            }
            return s;
        }

        public Suggestion ForBlueprint(BlueprintDef b)
        {
            Suggestion s = new Suggestion();
            Count c;
            if (b == null || !byResult.TryGetValue(b.ResultType, out c)) return s;
            s.Classes = c.Most();
            if (s.Has)
            {
                s.Why = "Most of the game's " + c.Total + " blueprints of this kind (" + World.ResultKind(b.ResultType).ToLowerInvariant()
                      + ") are in " + Join(s.Classes) + ".";
            }
            return s;
        }

        public static string Join(IList<string> classes)
        {
            if (classes.Count == 0) return "";
            if (classes.Count == 1) return classes[0];
            List<string> head = new List<string>(classes);
            string last = head[head.Count - 1];
            head.RemoveAt(head.Count - 1);
            return string.Join(", ", head.ToArray()) + " and " + last;
        }
    }

    public enum ClassState
    {
        /// <summary>The mod has an entry for it.</summary>
        Has,
        /// <summary>The mod's own, buildable, without an entry, and the game's of its kind have one.</summary>
        Missing,
        /// <summary>Without an entry on purpose: the mod's file says so.</summary>
        OnPurpose,
        /// <summary>The mod replaces something of the game, and the game's entry counts for it.</summary>
        GameHas,
        /// <summary>A block that is not public: the game makes no blueprint for it.</summary>
        NotPublic,
        /// <summary>Without an entry, and nothing to go by.</summary>
        Plain
    }

    /// <summary>One line of a mod's page: a block or an item blueprint, and the classes the mod puts it into.</summary>
    public sealed class ClassRow
    {
        public string Key = "";
        public bool IsBlock;
        /// <summary>The mod defines it.</summary>
        public bool InMod;
        /// <summary>The game defines it.</summary>
        public bool InGame;
        public bool Public = true;
        /// <summary>The classes the mod's entries name, as read and as they are to be.</summary>
        public string[] Original = Suggestion.None, Classes = Suggestion.None;
        public bool OriginalOnPurpose, OnPurpose;
        /// <summary>The classes the game's own entries put it into, less what the mod switches off.</summary>
        public string[] GameClasses = Suggestion.None;
        public Suggestion Suggestion = new Suggestion();

        public bool Exists { get { return InMod || InGame; } }

        /// <summary>A tick: it is in a class, through the mod's entries or the game's.</summary>
        public bool Ticked { get { return Classes.Length > 0 || GameClasses.Length > 0; } }

        public bool Changed
        {
            get { return !ClassSheet.Same(Original, Classes) || OriginalOnPurpose != OnPurpose; }
        }

        public ClassState State
        {
            get
            {
                if (Classes.Length > 0) return ClassState.Has;
                if (GameClasses.Length > 0) return ClassState.GameHas;
                if (IsBlock && !Public) return ClassState.NotPublic;
                if (OnPurpose) return ClassState.OnPurpose;
                if (InMod && Suggestion.Has) return ClassState.Missing;
                return ClassState.Plain;
            }
        }
    }

    /// <summary>What a save is to make of one name: these classes in the mod's entries, or the note.</summary>
    public sealed class KeyChange
    {
        public string Key = "";
        public string[] Classes = Suggestion.None;
        public bool OnPurpose;
    }

    /// <summary>
    /// A mod's page: its blocks, its item blueprints and whatever else its entries name,
    /// each with the classes it is in. What a tick or a button means is decided here, the
    /// window only shows it.
    /// </summary>
    public sealed class ClassSheet
    {
        public readonly List<ClassRow> Rows = new List<ClassRow>();
        public World World;

        public static ClassSheet Build(ModClasses mod, GameData game, GameClasses classes)
        {
            return Build(mod, game, classes, new Suggester(game, classes));
        }

        public static ClassSheet Build(ModClasses mod, GameData game, GameClasses classes, Suggester suggester)
        {
            ClassSheet sheet = new ClassSheet();
            World world = new World(game, classes, mod);
            sheet.World = world;
            HashSet<string> have = new HashSet<string>(StringComparer.Ordinal);

            if (mod.Mod != null)
            {
                foreach (BlockInfo first in mod.Mod.Catalog.InOrder)
                {
                    string key = Keys.OfBlock(first.Id);
                    if (have.Add(key)) sheet.Rows.Add(sheet.Row(key, suggester));
                }
            }
            foreach (string subtype in mod.BlueprintOrder)
            {
                if (have.Add(subtype)) sheet.Rows.Add(sheet.Row(subtype, suggester));
            }
            // What the mod's entries name beyond its own things: the game's, another mod's, or nothing.
            foreach (string key in mod.Named())
            {
                if (have.Add(key)) sheet.Rows.Add(sheet.Row(key, suggester));
            }
            return sheet;
        }

        ClassRow Row(string key, Suggester suggester)
        {
            World world = World;
            ModClasses mod = world.Mod;
            ClassRow row = new ClassRow();
            row.Key = key;
            BlockInfo modBlock = world.ModBlock(key), gameBlock = world.GameBlock(key);
            BlueprintDef modBlueprint = world.ModBlueprint(key), gameBlueprint = world.GameBlueprint(key);
            row.IsBlock = modBlock != null || (modBlueprint == null && gameBlock != null);
            row.InMod = modBlock != null || modBlueprint != null;
            row.InGame = gameBlock != null || gameBlueprint != null;
            BlockInfo block = modBlock ?? gameBlock;
            row.Public = row.IsBlock ? block.Public : true;

            row.Original = mod.ClassesOf(key).ToArray();
            row.Classes = row.Original;
            row.OriginalOnPurpose = row.OnPurpose = mod.OnPurpose(key);

            List<string> games = new List<string>(world.Classes.ClassesOf(key));
            foreach (string off in mod.SwitchedOff(key)) games.Remove(off);
            row.GameClasses = games.ToArray();

            if (row.IsBlock) row.Suggestion = suggester.ForBlock(block);
            else if (row.Exists) row.Suggestion = suggester.ForBlueprint(modBlueprint ?? gameBlueprint);
            return row;
        }

        public static bool Same(string[] a, string[] b)
        {
            if (a.Length != b.Length) return false;
            foreach (string x in a)
            {
                if (Array.IndexOf(b, x) < 0) return false;
            }
            return true;
        }

        public int MissingCount
        {
            get
            {
                int n = 0;
                foreach (ClassRow row in Rows) if (row.State == ClassState.Missing) n++;
                return n;
            }
        }

        public bool Changed
        {
            get
            {
                foreach (ClassRow row in Rows) if (row.Changed) return true;
                return false;
            }
        }

        /// <summary>True when a tick can be taken off: the mod has entries for it. The game's entry cannot be taken away here.</summary>
        public bool CanUntick(int row)
        {
            return Rows[row].Classes.Length > 0;
        }

        /// <summary>Ticks a row with what is proposed for it. False when nothing is: then the window asks.</summary>
        public bool Tick(int row)
        {
            ClassRow r = Rows[row];
            if (r.Classes.Length > 0) return true;
            if (!r.Suggestion.Has) return false;
            r.Classes = r.Suggestion.Classes;
            r.OnPurpose = false;
            return true;
        }

        /// <summary>
        /// Takes the mod's entries for a row away. A row that would be reported as missing
        /// then gets the note that it is without on purpose.
        /// </summary>
        public void Untick(int row)
        {
            ClassRow r = Rows[row];
            r.Classes = Suggestion.None;
            r.OnPurpose = false;
            if (r.State == ClassState.Missing && ClassDocument.CanNote(r.Key)) r.OnPurpose = true;
        }

        /// <summary>Sets the classes of some rows. None is the same as taking the tick off.</summary>
        public void Set(IList<int> rows, IList<string> classes)
        {
            foreach (int i in rows)
            {
                if (classes.Count == 0) { Untick(i); continue; }
                Rows[i].Classes = new List<string>(classes).ToArray();
                Rows[i].OnPurpose = false;
            }
        }

        /// <summary>Gives every row that is reported as missing what is proposed for it. The rows it changed.</summary>
        public List<int> UseSuggestions()
        {
            List<int> rows = new List<int>();
            for (int i = 0; i < Rows.Count; i++)
            {
                if (Rows[i].State != ClassState.Missing) continue;
                Tick(i);
                rows.Add(i);
            }
            return rows;
        }

        public List<KeyChange> Changes()
        {
            List<KeyChange> changes = new List<KeyChange>();
            foreach (ClassRow row in Rows)
            {
                if (!row.Changed) continue;
                KeyChange c = new KeyChange();
                c.Key = row.Key;
                c.Classes = row.Classes;
                c.OnPurpose = row.OnPurpose;
                changes.Add(c);
            }
            return changes;
        }

        /// <summary>The "Blueprint class" column.</summary>
        public string ClassText(ClassRow row)
        {
            if (row.Classes.Length > 0) return string.Join(", ", row.Classes);
            if (row.GameClasses.Length > 0) return string.Join(", ", row.GameClasses) + "  (the game's entry)";
            return "";
        }

        /// <summary>What is wrong with a row's entries. Null when nothing is.</summary>
        public string Problem(ClassRow row)
        {
            if (row.Classes.Length == 0) return null;
            foreach (string cls in row.Classes)
            {
                if (World.Classes.Found && !World.ClassExists(cls)) return "There is no class named " + cls + ": the game drops the entry.";
            }
            return null;
        }

        /// <summary>The "Note" column.</summary>
        public string Note(ClassRow row)
        {
            string unsaved = row.Changed ? "Not saved yet. " : "";
            switch (row.State)
            {
                case ClassState.Missing:
                    return "No entry, so it is on no production tab. " + row.Suggestion.Why + " Tick to add it.";
                case ClassState.OnPurpose:
                    return unsaved + "Without an entry on purpose.";
                case ClassState.GameHas:
                    return unsaved + (row.InMod ? "The mod replaces " + (row.IsBlock ? "a block" : "a blueprint") + " of the game, whose entry counts for it."
                                                : "The game's own entry.");
                case ClassState.NotPublic:
                    return unsaved + "Not public: the game makes no blueprint for it, so it needs no entry.";
                case ClassState.Plain:
                    if (!row.Exists) return unsaved + "The entry is taken out.";
                    return unsaved + (row.InMod ? "No entry." + (World.Classes.Found ? "" : " The game's files were not found, so nothing can be proposed.")
                                                : "The entry is taken out.");
            }

            string problem = Problem(row);
            if (problem != null) return unsaved + problem;
            if (!row.Exists)
            {
                return unsaved + "Neither this mod nor the game has a block or blueprint of this name: the game skips the entry. "
                     + "Take the tick off to remove it, unless it is for another mod's block.";
            }
            if (row.IsBlock && !row.Public) return unsaved + "Not public: the game makes no blueprint for it, so the entry does nothing.";
            // Only for the mod's own blocks, where the class follows the size. What a blueprint
            // of an item is for cannot be told from its result, and an entry for a block of the
            // game is the mod author's wish.
            if (row.Suggestion.Has && row.IsBlock && row.InMod)
            {
                bool any = false;
                foreach (string cls in row.Classes) if (Array.IndexOf(row.Suggestion.Classes, cls) >= 0) any = true;
                if (!any) return unsaved + "Not the class the game uses. " + row.Suggestion.Why;
            }
            if (World.Classes.Found)
            {
                bool used = false;
                foreach (string cls in row.Classes) if (World.Users(cls).Count > 0) used = true;
                if (!used) return unsaved + "No block offers " + (row.Classes.Length == 1 ? "this class" : "these classes") + ", so it is on no production tab.";
            }
            if (!row.InMod) return unsaved + (row.IsBlock ? "A block of the game." : "A blueprint of the game.");
            return unsaved.Trim();
        }
    }

    /// <summary>What "Check all mods" found in one mod.</summary>
    public sealed class ClassFinding
    {
        public ModClasses Mod;
        /// <summary>The blocks and item blueprints without an entry.</summary>
        public readonly List<string> Keys = new List<string>();
    }

    /// <summary>Looks through all mods for blocks and item blueprints that lack an entry.</summary>
    public static class ClassChecker
    {
        public static List<ClassFinding> Findings(IList<ModClasses> mods, GameData game, GameClasses classes)
        {
            List<ClassFinding> all = new List<ClassFinding>();
            Suggester suggester = new Suggester(game, classes);
            foreach (ModClasses mod in mods)
            {
                if (mod.ReadOnly) continue;
                ClassSheet sheet = ClassSheet.Build(mod, game, classes, suggester);
                ClassFinding f = new ClassFinding();
                f.Mod = mod;
                foreach (ClassRow row in sheet.Rows)
                {
                    if (row.State == ClassState.Missing) f.Keys.Add(row.Key);
                }
                if (f.Keys.Count > 0) all.Add(f);
            }
            return all;
        }
    }
}
