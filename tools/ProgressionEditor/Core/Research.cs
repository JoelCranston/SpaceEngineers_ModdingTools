using System;
using System.Collections.Generic;
using System.IO;
using VariantGroupEditor.Core;

namespace ProgressionEditor.Core
{
    /// <summary>The game's own progression: which block is unlocked by which groups, and who is in a group.</summary>
    public sealed class GameResearch
    {
        public readonly Dictionary<BlockId, string[]> Entries = new Dictionary<BlockId, string[]>();
        public readonly List<BlockId> EntryOrder = new List<BlockId>();
        public readonly Dictionary<string, List<BlockId>> Groups = new Dictionary<string, List<BlockId>>(StringComparer.Ordinal);
        public readonly List<string> GroupOrder = new List<string>();
        public readonly List<string> Problems = new List<string>();

        /// <summary>Files larger than this are not looked into (the particle list is 27 MB).</summary>
        const long LargeFile = 8 * 1024 * 1024;

        HashSet<BlockId> members;

        /// <summary>True for a block that is in one of the game's research groups.</summary>
        public bool IsMember(BlockId id)
        {
            if (members == null)
            {
                members = new HashSet<BlockId>();
                foreach (List<BlockId> list in Groups.Values)
                {
                    foreach (BlockId m in list) members.Add(m);
                }
            }
            return members.Contains(id);
        }

        /// <summary>
        /// True for a block where the game's progression starts: it needs no unlocking, and
        /// building it unlocks others. The basic cargo containers, landing gear and solar
        /// panels are such blocks.
        /// </summary>
        public bool IsStart(BlockId id)
        {
            string[] groups;
            return IsMember(id) && (!Entries.TryGetValue(id, out groups) || groups.Length == 0);
        }

        public void Add(ResearchDocument doc)
        {
            members = null;
            foreach (ResearchEntry e in doc.Entries)
            {
                if (e.Id.Type.Length == 0) continue;
                // A later entry replaces an earlier one, as in the game.
                if (!Entries.ContainsKey(e.Id)) EntryOrder.Add(e.Id);
                Entries[e.Id] = e.Groups.ToArray();
            }
            foreach (ResearchGroup g in doc.Groups)
            {
                if (!Groups.ContainsKey(g.Subtype)) GroupOrder.Add(g.Subtype);
                Groups[g.Subtype] = new List<BlockId>(g.Members);
            }
        }

        public static GameResearch Load(string contentFolder)
        {
            GameResearch research = new GameResearch();
            string data = Folders.Sub(contentFolder, "Data");
            if (data == null) return research;
            foreach (string file in Folders.SbcFiles(data, false))
            {
                try
                {
                    if (new FileInfo(file).Length > LargeFile) continue;
                    string text = File.ReadAllText(file);
                    if (ResearchDocument.Mentions(text)) research.Add(ResearchDocument.Parse(text));
                }
                catch (IOException e) { research.Problems.Add(file + ": " + e.Message); }
                catch (UnauthorizedAccessException e) { research.Problems.Add(file + ": " + e.Message); }
            }
            return research;
        }
    }

    /// <summary>One research group of a mod, with the file it is in.</summary>
    public sealed class ModGroupRef
    {
        public ResearchDocument File;
        public ResearchGroup Group;
    }

    /// <summary>A mod's progression files, next to its blocks.</summary>
    public sealed class ModResearch
    {
        public const string NewBlocksFile = "ResearchBlocks.sbc";
        public const string NewGroupsFile = "ResearchGroups.sbc";

        public ModData Mod;
        public readonly List<ResearchDocument> Files = new List<ResearchDocument>();
        public readonly List<string> Problems = new List<string>();

        /// <summary>A mod from the Workshop: Steam writes over it, so it is shown and not changed.</summary>
        public bool ReadOnly;

        public string Name { get { return Mod.Name; } }

        public static ModResearch Load(ModData mod)
        {
            ModResearch research = new ModResearch();
            research.Mod = mod;
            research.ReadOnly = IsWorkshop(mod.Folder);
            research.Reload();
            return research;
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
            Files.Clear();
            Problems.Clear();
            Mod.Reload();
            if (Mod.DataFolder.Length == 0) return;
            foreach (string file in Folders.SbcFiles(Mod.DataFolder, true))
            {
                try
                {
                    ResearchDocument doc = ResearchDocument.Load(file);
                    if (doc.HasBlockSection || doc.HasGroupSection || doc.Free.Count > 0) Files.Add(doc);
                }
                catch (IOException e) { Problems.Add(file + ": " + e.Message); }
                catch (UnauthorizedAccessException e) { Problems.Add(file + ": " + e.Message); }
            }
        }

        /// <summary>The groups that unlock a block by the mod's own files, or null without an entry.</summary>
        public string[] EntryOf(BlockId id)
        {
            string[] found = null;
            foreach (ResearchDocument doc in Files)
            {
                foreach (ResearchEntry e in doc.Entries)
                {
                    if (e.Id.Equals(id)) found = e.Groups.ToArray();
                }
            }
            return found;
        }

        /// <summary>Every block the mod's files have an entry for, each once, in the files' order.</summary>
        public List<BlockId> EntryIds()
        {
            List<BlockId> ids = new List<BlockId>();
            HashSet<BlockId> seen = new HashSet<BlockId>();
            foreach (ResearchDocument doc in Files)
            {
                foreach (ResearchEntry e in doc.Entries)
                {
                    if (seen.Add(e.Id)) ids.Add(e.Id);
                }
            }
            return ids;
        }

        public bool IsFree(BlockId id)
        {
            foreach (ResearchDocument doc in Files)
            {
                if (doc.Free.Contains(id)) return true;
            }
            return false;
        }

        public List<BlockId> FreeIds()
        {
            List<BlockId> ids = new List<BlockId>();
            foreach (ResearchDocument doc in Files)
            {
                foreach (BlockId id in doc.Free)
                {
                    if (!ids.Contains(id)) ids.Add(id);
                }
            }
            return ids;
        }

        /// <summary>The mod's research groups, one per name: the game keeps the last one it reads.</summary>
        public List<ModGroupRef> Groups()
        {
            List<ModGroupRef> all = new List<ModGroupRef>();
            foreach (ResearchDocument doc in Files)
            {
                foreach (ResearchGroup g in doc.Groups)
                {
                    ModGroupRef r = new ModGroupRef();
                    r.File = doc;
                    r.Group = g;
                    int at = all.FindIndex(delegate(ModGroupRef have) { return have.Group.Subtype == g.Subtype; });
                    if (at >= 0) all[at] = r;
                    else all.Add(r);
                }
            }
            return all;
        }

        public ModGroupRef FindGroup(string subtype)
        {
            foreach (ModGroupRef r in Groups())
            {
                if (string.Equals(r.Group.Subtype, subtype, StringComparison.Ordinal)) return r;
            }
            return null;
        }

        string DataFolder { get { return Mod.DataFolder.Length > 0 ? Mod.DataFolder : Path.Combine(Mod.Folder, "Data"); } }

        /// <summary>The file a new entry goes into: the first one that has a list of research blocks, else a new file.</summary>
        public string FileForBlocks()
        {
            foreach (ResearchDocument doc in Files)
            {
                if (doc.HasBlockSection) return doc.Path;
            }
            return Path.Combine(DataFolder, NewBlocksFile);
        }

        /// <summary>The file a new group goes into: the first one that has a list of research groups, else a new file.</summary>
        public string FileForGroups()
        {
            foreach (ResearchDocument doc in Files)
            {
                if (doc.HasGroupSection) return doc.Path;
            }
            return Path.Combine(DataFolder, NewGroupsFile);
        }
    }

    /// <summary>
    /// The progression as the game would have it with one mod loaded: the mod's entries and
    /// groups in place of the game's of the same block or name. Other mods are not known here.
    /// </summary>
    public sealed class World
    {
        public readonly GameData Game;
        public readonly GameResearch Research;
        public readonly ModResearch Mod;

        public World(GameData game, GameResearch research, ModResearch mod)
        {
            Game = game;
            Research = research;
            Mod = mod;
        }

        BlockCatalog ModBlocks { get { return Mod != null ? Mod.Mod.Catalog : null; } }

        public BlockInfo Info(BlockId id)
        {
            BlockCatalog mod = ModBlocks;
            return (mod != null ? mod.Get(id) : null) ?? Game.Catalog.Get(id);
        }

        public bool Exists(BlockId id) { return Info(id) != null; }

        public string NameOf(BlockId id)
        {
            return BlockCatalog.NameOf(id, ModBlocks, Game.Catalog);
        }

        /// <summary>A group's members: the mod's list when it has a group of that name, else the game's. Null: no such group.</summary>
        public List<BlockId> Members(string group)
        {
            if (Mod != null)
            {
                ModGroupRef own = Mod.FindGroup(group);
                if (own != null) return own.Group.Members;
            }
            List<BlockId> members;
            return Research.Groups.TryGetValue(group ?? "", out members) ? members : null;
        }

        /// <summary>The groups that unlock a block: the mod's entry, else the game's. Null without one.</summary>
        public string[] EntryOf(BlockId id)
        {
            string[] own = Mod != null ? Mod.EntryOf(id) : null;
            if (own != null) return own;
            string[] theirs;
            return Research.Entries.TryGetValue(id, out theirs) ? theirs : null;
        }

        /// <summary>Every group there is: the game's in the game's order, then the mod's own.</summary>
        public List<string> GroupList()
        {
            List<string> all = new List<string>(Research.GroupOrder);
            if (Mod != null)
            {
                foreach (ModGroupRef r in Mod.Groups())
                {
                    if (!all.Contains(r.Group.Subtype)) all.Add(r.Group.Subtype);
                }
            }
            return all;
        }

        /// <summary>
        /// A group by the names of its blocks, as the game's groups only have numbers:
        /// "Battery", or "Interior Light, Corner Light and 20 more". Each name once.
        /// </summary>
        public string GroupName(string group)
        {
            List<BlockId> members = Members(group);
            if (members == null) return "Group " + group;
            List<string> names = new List<string>();
            foreach (BlockId id in members)
            {
                string name = NameOf(id);
                if (name.Length > 0 && !names.Contains(name)) names.Add(name);
            }
            if (names.Count == 0) return "Group " + group;
            if (names.Count == 1) return names[0];
            if (names.Count == 2) return names[0] + ", " + names[1];
            return names[0] + ", " + names[1] + " and " + (names.Count - 2) + " more";
        }

        /// <summary>"Group 22: Battery": what the files call it, then the name. The number goes first so a narrow column still shows it.</summary>
        public string GroupLabel(string group)
        {
            string name = GroupName(group);
            return name == "Group " + group ? name : "Group " + group + ": " + name;
        }

        /// <summary>
        /// What is wrong with naming a group as what unlocks a block, or null. The game skips
        /// a group that does not exist or has no members. A group none of whose members
        /// exists is worse: the block then needs unlocking and nothing can unlock it.
        /// </summary>
        public string GroupProblem(string group)
        {
            List<BlockId> members = Members(group);
            if (members == null) return "Group " + group + " does not exist: the game skips it";
            if (members.Count == 0) return "Group " + group + " has no blocks: the game skips it";
            foreach (BlockId id in members)
            {
                if (Exists(id)) return null;
            }
            return "No block of group " + group + " exists: the block could never be unlocked";
        }

        /// <summary>True when a block with these groups needs unlocking at all, as the game sees it.</summary>
        public bool Locks(IList<string> groups)
        {
            foreach (string g in groups)
            {
                List<BlockId> members = Members(g);
                if (members != null && members.Count > 0) return true;
            }
            return false;
        }

        /// <summary>The groups whose blocks unlock this group's blocks: what comes before it in the game's progression tree.</summary>
        public List<string> Parents(string group)
        {
            List<string> parents = new List<string>();
            List<BlockId> members = Members(group);
            if (members == null) return parents;
            foreach (BlockId id in members)
            {
                string[] entry = EntryOf(id);
                if (entry == null) continue;
                foreach (string g in entry)
                {
                    if (g != group && !parents.Contains(g)) parents.Add(g);
                }
            }
            return parents;
        }

        /// <summary>The blocks that name this group as what unlocks them: the mod's entries, then the game's that the mod has none for.</summary>
        public List<BlockId> Unlocked(string group)
        {
            List<BlockId> all = new List<BlockId>();
            HashSet<BlockId> seen = new HashSet<BlockId>();
            if (Mod != null)
            {
                foreach (BlockId id in Mod.EntryIds())
                {
                    seen.Add(id);
                    if (Array.IndexOf(Mod.EntryOf(id), group) >= 0) all.Add(id);
                }
            }
            foreach (BlockId id in Research.EntryOrder)
            {
                if (seen.Contains(id)) continue;
                if (Array.IndexOf(Research.Entries[id], group) >= 0) all.Add(id);
            }
            return all;
        }

        /// <summary>How many blocks name this group as what unlocks them.</summary>
        public int UnlockCount(string group) { return Unlocked(group).Count; }

        /// <summary>Block names for a line of text: each name once, at most <paramref name="most"/>, then "and n more".</summary>
        public string Names(IList<BlockId> ids, int most)
        {
            List<string> names = new List<string>();
            foreach (BlockId id in ids)
            {
                string name = NameOf(id);
                if (name.Length == 0) name = id.Subtype.Length > 0 ? id.Subtype : id.Type;
                if (!names.Contains(name)) names.Add(name);
            }
            if (names.Count <= most) return string.Join(", ", names.ToArray());
            return string.Join(", ", names.GetRange(0, most).ToArray()) + " and " + (names.Count - most) + " more";
        }

        /// <summary>
        /// The groups in the order of the progression tree: a group, then the groups its blocks
        /// lead to. The number is how deep in the tree a group is. A group with two ways to
        /// it is listed under the first.
        /// </summary>
        public List<KeyValuePair<string, int>> Tree()
        {
            List<string> all = GroupList();
            Dictionary<string, List<string>> parents = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            foreach (string g in all)
            {
                List<string> known = new List<string>();
                foreach (string p in Parents(g))
                {
                    if (all.Contains(p)) known.Add(p);
                }
                parents[g] = known;
            }
            List<KeyValuePair<string, int>> tree = new List<KeyValuePair<string, int>>();
            HashSet<string> done = new HashSet<string>(StringComparer.Ordinal);
            foreach (string g in all)
            {
                if (parents[g].Count == 0) Walk(g, 0, all, parents, done, tree);
            }
            // What is left hangs in a ring: list it at the top.
            foreach (string g in all)
            {
                if (!done.Contains(g)) Walk(g, 0, all, parents, done, tree);
            }
            return tree;
        }

        static void Walk(string group, int depth, List<string> all, Dictionary<string, List<string>> parents,
            HashSet<string> done, List<KeyValuePair<string, int>> tree)
        {
            if (!done.Add(group)) return;
            tree.Add(new KeyValuePair<string, int>(group, depth));
            foreach (string g in all)
            {
                if (parents[g].Contains(group)) Walk(g, depth + 1, all, parents, done, tree);
            }
        }
    }

    /// <summary>What the editor proposes for a block, from how the game treats its own blocks of that kind.</summary>
    public sealed class Suggestion
    {
        /// <summary>Null: nothing to go by. Empty: always available. Else the groups that unlock.</summary>
        public string[] Groups;
        /// <summary>How many of the blocks it was compared with have exactly this, and how many there were.</summary>
        public int Same, Of;
        /// <summary>
        /// What most of those blocks that need unlocking at all have, for a tick on a block
        /// that is proposed as always available. Null when none of them needs unlocking.
        /// </summary>
        public string[] Locked;
        public int LockedSame;
        /// <summary>What it was compared with, to say so: "the game's Beacon blocks".</summary>
        public string Like = "";

        public bool Has { get { return Groups != null && Groups.Length > 0; } }
    }

    public static class Suggest
    {
        /// <summary>
        /// The progression most of the game's blocks of this kind have. "Kind" is first the
        /// game's blocks the block shares a variant group with (<paramref name="mates"/>,
        /// may be null), then the game's blocks of the same type. Not counted: blocks the
        /// player cannot build, and the blocks the game's progression starts with (they
        /// need no unlocking because they are what unlocks the rest, which a mod's block is
        /// not), unless the kind has no others.
        /// </summary>
        public static Suggestion For(BlockId id, GameData game, GameResearch research, IList<BlockId> mates)
        {
            if (mates != null && mates.Count > 0)
            {
                Suggestion byGroup = Tally(mates, game, research, false);
                if (byGroup.Groups != null)
                {
                    byGroup.Like = "the game's blocks in its variant group";
                    return byGroup;
                }
            }
            List<BlockId> sameType = new List<BlockId>();
            foreach (BlockInfo info in game.Catalog.InOrder)
            {
                if (info.Public && info.Id.Type == id.Type && !info.Id.Equals(id)) sameType.Add(info.Id);
            }
            Suggestion byType = Tally(sameType, game, research, false);
            if (byType.Groups == null) byType = Tally(sameType, game, research, true);
            byType.Like = "the game's " + id.Type + " blocks";
            return byType;
        }

        static Suggestion Tally(IList<BlockId> blocks, GameData game, GameResearch research, bool withStarts)
        {
            Dictionary<string, int> count = new Dictionary<string, int>(StringComparer.Ordinal);
            Dictionary<string, string[]> first = new Dictionary<string, string[]>(StringComparer.Ordinal);
            List<string> order = new List<string>();
            int of = 0;
            foreach (BlockId id in blocks)
            {
                BlockInfo info = game.Catalog.Get(id);
                if (info == null || !info.Public) continue;
                if (!withStarts && research.IsStart(id)) continue;
                string[] groups;
                if (!research.Entries.TryGetValue(id, out groups)) groups = new string[0];
                string[] sorted = (string[])groups.Clone();
                Array.Sort(sorted, StringComparer.Ordinal);
                string key = string.Join("\n", sorted);
                if (!count.ContainsKey(key))
                {
                    count[key] = 0;
                    first[key] = groups;
                    order.Add(key);
                }
                count[key]++;
                of++;
            }
            Suggestion s = new Suggestion();
            s.Of = of;
            foreach (string key in order)
            {
                // Of two that are as common, the one with groups: progression is what is asked for.
                if (count[key] > s.Same || (count[key] == s.Same && s.Groups.Length == 0))
                {
                    s.Same = count[key];
                    s.Groups = first[key];
                }
                if (key.Length > 0 && count[key] > s.LockedSame)
                {
                    s.LockedSame = count[key];
                    s.Locked = first[key];
                }
            }
            return s;
        }

        public static bool SameGroups(string[] a, string[] b)
        {
            if (a == null || b == null) return a == b;
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
            {
                if (!string.Equals(a[i], b[i], StringComparison.Ordinal)) return false;
            }
            return true;
        }
    }
}
