using System;
using System.Collections.Generic;
using VariantGroupEditor.Core;

namespace ProgressionEditor.Core
{
    public enum BlockState
    {
        /// <summary>The mod's file has an entry: the block has to be unlocked.</summary>
        Locked,
        /// <summary>No entry, and the game's blocks of its kind have one: the editor proposes it.</summary>
        Suggested,
        /// <summary>No entry, and nothing says it should have one.</summary>
        Free,
        /// <summary>No entry, noted in the mod's file as wanted that way.</summary>
        OnPurpose,
        /// <summary>A block of the game without an entry in the mod: the game's own entry applies.</summary>
        Games
    }

    /// <summary>One block on a mod's page.</summary>
    public sealed class BlockRow
    {
        public static readonly string[] None = new string[0];

        public BlockId Id;
        /// <summary>The mod defines the block.</summary>
        public bool InMod;
        /// <summary>The game defines it.</summary>
        public bool InGame;
        /// <summary>The player can build it at all (the definition's Public).</summary>
        public bool Public = true;

        /// <summary>What the mod's files are to say: the groups that unlock the block. Empty: no entry.</summary>
        public string[] Groups = None;
        /// <summary>Noted as always available on purpose.</summary>
        public bool Free;

        public string[] SavedGroups = None;
        public bool SavedFree;

        /// <summary>The game's own entry for this block, when it is a block of the game. Null without one.</summary>
        public string[] GameGroups;
        public Suggestion Suggestion = new Suggestion();

        public bool Ticked { get { return Groups.Length > 0; } }

        public bool Changed { get { return !Suggest.SameGroups(Groups, SavedGroups) || Free != SavedFree; } }

        public BlockState State
        {
            get
            {
                if (Groups.Length > 0) return BlockState.Locked;
                if (Free) return BlockState.OnPurpose;
                if (GameGroups != null && GameGroups.Length > 0) return BlockState.Games;
                if (InMod && Public && Suggestion.Has) return BlockState.Suggested;
                return BlockState.Free;
            }
        }
    }

    /// <summary>What is to change for one block in a mod's files.</summary>
    public sealed class BlockChange
    {
        public BlockId Id;
        /// <summary>The groups that unlock the block. Empty: no entry.</summary>
        public string[] Groups = BlockRow.None;
        /// <summary>A note that the block is to stay without progression.</summary>
        public bool Free;
    }

    /// <summary>
    /// A mod's page: its blocks with what unlocks each, and what a tick or a button does.
    /// The rows are the mod's own blocks, then every other block its files have an entry for.
    /// </summary>
    public sealed class ProgressionSheet
    {
        public readonly List<BlockRow> Rows = new List<BlockRow>();
        public readonly World World;

        /// <summary>The groups picked last, for a tick on a row nothing is proposed for.</summary>
        public string[] LastPicked = BlockRow.None;

        ProgressionSheet(World world) { World = world; }

        public static ProgressionSheet Build(ModResearch mod, GameData game, GameResearch research)
        {
            World world = new World(game, research, mod);
            ProgressionSheet sheet = new ProgressionSheet(world);
            Dictionary<BlockId, List<BlockId>> mates = Mates(mod.Mod, game);
            HashSet<BlockId> seen = new HashSet<BlockId>();

            foreach (BlockInfo info in mod.Mod.Catalog.InOrder)
            {
                if (seen.Add(info.Id)) sheet.Rows.Add(sheet.Row(info.Id, mates));
            }
            List<BlockId> others = mod.EntryIds();
            foreach (BlockId id in mod.FreeIds())
            {
                if (!others.Contains(id)) others.Add(id);
            }
            foreach (BlockId id in others)
            {
                if (seen.Add(id)) sheet.Rows.Add(sheet.Row(id, mates));
            }
            return sheet;
        }

        BlockRow Row(BlockId id, Dictionary<BlockId, List<BlockId>> mates)
        {
            ModResearch mod = World.Mod;
            BlockRow row = new BlockRow();
            row.Id = id;
            BlockInfo own = mod.Mod.Catalog.Get(id);
            row.InMod = own != null;
            row.InGame = World.Game.Catalog.Has(id);
            BlockInfo info = World.Info(id);
            row.Public = info == null || info.Public;
            row.SavedGroups = mod.EntryOf(id) ?? BlockRow.None;
            row.SavedFree = row.SavedGroups.Length == 0 && mod.IsFree(id);
            row.Groups = row.SavedGroups;
            row.Free = row.SavedFree;
            string[] theirs;
            if (World.Research.Entries.TryGetValue(id, out theirs)) row.GameGroups = theirs;
            if (row.InMod)
            {
                List<BlockId> with;
                mates.TryGetValue(id, out with);
                row.Suggestion = Suggest.For(id, World.Game, World.Research, with);
            }
            return row;
        }

        /// <summary>For each block of the mod: the game's blocks it shares a variant group of the mod with.</summary>
        static Dictionary<BlockId, List<BlockId>> Mates(ModData mod, GameData game)
        {
            Dictionary<BlockId, List<BlockId>> mates = new Dictionary<BlockId, List<BlockId>>();
            BlockCatalog own = mod.Catalog;
            foreach (ModGroup mg in mod.Groups())
            {
                List<BlockId> theirs = new List<BlockId>();
                foreach (BlockId id in mg.Group.Blocks)
                {
                    if (!own.Has(id) && game.Catalog.Has(id)) theirs.Add(id);
                }
                if (theirs.Count == 0) continue;
                foreach (BlockId id in mg.Group.Blocks)
                {
                    if (own.Has(id)) mates[id] = theirs;
                }
            }
            return mates;
        }

        // ---------------------------------------------------------------- what a click does

        /// <summary>
        /// A tick: the block has to be unlocked, by what the editor proposes, else by what the
        /// game has for it, else by what those of the game's blocks of its kind have that
        /// need unlocking, else by the groups picked last. False when there is none of
        /// these: the window then asks which groups.
        /// </summary>
        public bool Tick(int index)
        {
            BlockRow row = Rows[index];
            if (row.Ticked) return true;
            string[] take = row.Suggestion.Has ? row.Suggestion.Groups
                          : row.GameGroups != null && row.GameGroups.Length > 0 ? row.GameGroups
                          : row.Suggestion.Locked ?? LastPicked;
            if (take.Length == 0) return false;
            row.Groups = (string[])take.Clone();
            row.Free = false;
            return true;
        }

        /// <summary>
        /// No tick: the block gets no entry. Where the editor would propose one, that is
        /// noted in the mod as wanted, so the block is not reported again.
        /// </summary>
        public void Untick(int index)
        {
            BlockRow row = Rows[index];
            row.Groups = BlockRow.None;
            row.Free = row.InMod && row.Public && row.Suggestion.Has && ResearchDocument.CanNote(row.Id);
        }

        /// <summary>Sets what unlocks these rows. No groups is the same as no tick.</summary>
        public void Set(IList<int> rows, IList<string> groups)
        {
            List<string> clean = new List<string>();
            foreach (string g in groups)
            {
                if (!clean.Contains(g)) clean.Add(g);
            }
            if (clean.Count > 0) LastPicked = clean.ToArray();
            foreach (int i in rows)
            {
                if (clean.Count == 0) { Untick(i); continue; }
                Rows[i].Groups = clean.ToArray();
                Rows[i].Free = false;
            }
        }

        /// <summary>Takes what the editor proposes for every row it proposes something for. Gives back the rows.</summary>
        public List<int> UseSuggestions()
        {
            List<int> rows = new List<int>();
            for (int i = 0; i < Rows.Count; i++)
            {
                if (Rows[i].State != BlockState.Suggested) continue;
                Tick(i);
                rows.Add(i);
            }
            return rows;
        }

        /// <summary>Back to what the files say.</summary>
        public void Reset(IList<int> rows)
        {
            foreach (int i in rows)
            {
                Rows[i].Groups = Rows[i].SavedGroups;
                Rows[i].Free = Rows[i].SavedFree;
            }
        }

        public int SuggestedCount
        {
            get
            {
                int n = 0;
                foreach (BlockRow row in Rows) if (row.State == BlockState.Suggested) n++;
                return n;
            }
        }

        public int LockedCount
        {
            get
            {
                int n = 0;
                foreach (BlockRow row in Rows) if (row.Ticked) n++;
                return n;
            }
        }

        public bool Changed
        {
            get
            {
                foreach (BlockRow row in Rows) if (row.Changed) return true;
                return false;
            }
        }

        public List<BlockChange> Changes()
        {
            List<BlockChange> changes = new List<BlockChange>();
            foreach (BlockRow row in Rows)
            {
                if (!row.Changed) continue;
                BlockChange c = new BlockChange();
                c.Id = row.Id;
                c.Groups = row.Groups;
                c.Free = row.Free;
                changes.Add(c);
            }
            return changes;
        }

        // ---------------------------------------------------------------- what a row reads

        /// <summary>"Group 22: Battery  or  Group 27: Solar Panel": building a block of any of them unlocks.</summary>
        public string GroupsText(IList<string> groups)
        {
            List<string> parts = new List<string>();
            foreach (string g in groups) parts.Add(World.GroupLabel(g));
            return string.Join("  or  ", parts.ToArray());
        }

        /// <summary>The "Unlocked by building" column.</summary>
        public string UnlockedBy(BlockRow row)
        {
            switch (row.State)
            {
                case BlockState.Locked: return GroupsText(row.Groups);
                case BlockState.Games: return GroupsText(row.GameGroups);
                case BlockState.Suggested: return "Suggested: " + GroupsText(row.Suggestion.Groups);
                default: return "";
            }
        }

        /// <summary>What is wrong with a row's groups, or null.</summary>
        public string Problem(BlockRow row)
        {
            if (!row.Ticked) return null;
            string all = null;
            foreach (string g in row.Groups)
            {
                string p = World.GroupProblem(g);
                if (p != null) all = all == null ? p : all + "; " + p;
            }
            return all;
        }

        /// <summary>
        /// An entry for a block that neither the mod nor the game defines. It may be meant
        /// for a block of another mod, which is fine, or be left over, which does no harm:
        /// the game skips an entry without a block.
        /// </summary>
        public const string NotHere = "Not a block of this mod or the game: for another mod's block, or left over";

        /// <summary>The "Note" column.</summary>
        public string Note(BlockRow row)
        {
            Suggestion s = row.Suggestion;
            switch (row.State)
            {
                case BlockState.Locked:
                {
                    string problem = Problem(row);
                    if (problem != null) return problem;
                    if (!row.InMod && !row.InGame) return NotHere;
                    if (!row.Public) return "Not public: players cannot build it anyway";
                    if (row.SavedGroups.Length == 0) return s.Has && Suggest.SameGroups(row.Groups, s.Groups) ? "New, like " + s.Like : "New";
                    return row.Changed ? "Changed" : "";
                }
                case BlockState.Suggested:
                    return "No progression yet. Suggested like " + (s.Same == s.Of ? "" : s.Same + " of " + s.Of + " of ") + s.Like;
                case BlockState.OnPurpose:
                    return "Always available on purpose";
                case BlockState.Games:
                    return "A block of the game: the game's own entry applies";
                default:
                    if (!row.InMod && !row.InGame) return NotHere;
                    if (!row.Public) return "Not public: players cannot build it";
                    if (!row.InMod) return "Always available";
                    if (s.Groups == null) return "Always available. The game has no " + row.Id.Type + " blocks to go by";
                    if (s.Groups.Length == 0)
                    {
                        return s.Same == s.Of ? "Always available, like " + s.Like
                                              : "Always available, like " + s.Same + " of " + s.Of + " of " + s.Like;
                    }
                    return "Always available";
            }
        }
    }

    public enum MemberState { In, New, LeftOut, Off }

    /// <summary>One block on a research group's page.</summary>
    public sealed class MemberRow
    {
        public BlockId Id;
        public bool Ticked;
        public MemberState State;
        /// <summary>The game's group of this name has the block.</summary>
        public bool InGameGroup;
        public bool InMod, InGame;
    }

    /// <summary>
    /// A research group's page: its members with a tick, then the blocks of the game's group
    /// of the same name that the mod's lacks, then the mod's blocks that are in no group.
    /// </summary>
    public sealed class MemberSheet
    {
        public readonly List<MemberRow> Rows = new List<MemberRow>();
        List<BlockId> theirs;
        BlockCatalog own;
        GameData game;

        public static MemberSheet Build(ResearchGroup group, ModResearch mod, GameData game, GameResearch research)
        {
            MemberSheet sheet = new MemberSheet();
            List<BlockId> theirs;
            if (!research.Groups.TryGetValue(group.Subtype, out theirs)) theirs = new List<BlockId>();
            BlockCatalog own = mod.Mod.Catalog;
            sheet.theirs = theirs;
            sheet.own = own;
            sheet.game = game;
            HashSet<BlockId> seen = new HashSet<BlockId>();

            foreach (BlockId id in group.Members)
            {
                if (!seen.Add(id)) continue;
                sheet.Rows.Add(Row(id, true, MemberState.In, theirs, own, game));
            }
            foreach (BlockId id in theirs)
            {
                if (!seen.Add(id)) continue;
                sheet.Rows.Add(Row(id, false, group.LeftOut.Contains(id) ? MemberState.LeftOut : MemberState.New, theirs, own, game));
            }
            // The mod's blocks that are in none of its groups are offered.
            HashSet<BlockId> grouped = new HashSet<BlockId>();
            foreach (ModGroupRef r in mod.Groups())
            {
                foreach (BlockId id in r.Group.Members) grouped.Add(id);
            }
            foreach (BlockInfo info in own.InOrder)
            {
                if (grouped.Contains(info.Id) || !seen.Add(info.Id)) continue;
                sheet.Rows.Add(Row(info.Id, false, MemberState.Off, theirs, own, game));
            }
            return sheet;
        }

        static MemberRow Row(BlockId id, bool ticked, MemberState state, List<BlockId> theirs, BlockCatalog own, GameData game)
        {
            MemberRow row = new MemberRow();
            row.Id = id;
            row.Ticked = ticked;
            row.State = state;
            row.InGameGroup = theirs.Contains(id);
            row.InMod = own.Has(id);
            row.InGame = game.Catalog.Has(id);
            return row;
        }

        public bool Has(BlockId id)
        {
            foreach (MemberRow row in Rows) if (row.Id.Equals(id)) return true;
            return false;
        }

        /// <summary>Puts another block on the list as a member, below the last member. Gives back its row.</summary>
        public int Add(BlockId id)
        {
            for (int i = 0; i < Rows.Count; i++)
            {
                if (!Rows[i].Id.Equals(id)) continue;
                SetTicked(i, true);
                return i;
            }
            int at = 0;
            for (int i = 0; i < Rows.Count; i++) if (Rows[i].Ticked) at = i + 1;
            Rows.Insert(at, Row(id, true, MemberState.In, theirs, own, game));
            return at;
        }

        public void SetTicked(int index, bool on)
        {
            MemberRow row = Rows[index];
            row.Ticked = on;
            row.State = on ? MemberState.In : row.InGameGroup ? MemberState.LeftOut : MemberState.Off;
        }

        /// <summary>Ticks every block of the game's group that is new to the mod's. Gives back the rows.</summary>
        public List<int> AddAllNew()
        {
            List<int> rows = new List<int>();
            for (int i = 0; i < Rows.Count; i++)
            {
                if (Rows[i].State != MemberState.New) continue;
                SetTicked(i, true);
                rows.Add(i);
            }
            return rows;
        }

        public int NewCount
        {
            get
            {
                int n = 0;
                foreach (MemberRow row in Rows) if (row.State == MemberState.New) n++;
                return n;
            }
        }

        public List<BlockId> Members()
        {
            List<BlockId> all = new List<BlockId>();
            foreach (MemberRow row in Rows) if (row.Ticked) all.Add(row.Id);
            return all;
        }

        public List<BlockId> LeftOut()
        {
            List<BlockId> all = new List<BlockId>();
            foreach (MemberRow row in Rows) if (row.State == MemberState.LeftOut) all.Add(row.Id);
            return all;
        }

        public bool Changed(ResearchGroup group)
        {
            if (!SbcDocument.Same(Members(), group.Members)) return true;
            List<BlockId> left = LeftOut();
            if (left.Count != group.LeftOut.Count) return true;
            foreach (BlockId id in left) if (!group.LeftOut.Contains(id)) return true;
            return false;
        }
    }

    /// <summary>Something "Check all mods" found.</summary>
    public sealed class ResearchFinding
    {
        public ModResearch Mod;
        /// <summary>Null: blocks without progression. Else the research group that lacks blocks of the game's.</summary>
        public string Group;
        public readonly List<BlockId> Blocks = new List<BlockId>();
    }

    public static class ResearchChecker
    {
        /// <summary>
        /// Looks through the mods for blocks without progression where the game's blocks of
        /// their kind have it, and for research groups that replace one of the game's and
        /// lack some of its blocks, which is what a game update leaves behind. Workshop
        /// mods are not looked at: they are not changed.
        /// </summary>
        public static List<ResearchFinding> Findings(IList<ModResearch> mods, GameData game, GameResearch research)
        {
            List<ResearchFinding> findings = new List<ResearchFinding>();
            foreach (ModResearch mod in mods)
            {
                if (mod.ReadOnly) continue;
                ProgressionSheet sheet = ProgressionSheet.Build(mod, game, research);
                ResearchFinding blocks = new ResearchFinding();
                blocks.Mod = mod;
                foreach (BlockRow row in sheet.Rows)
                {
                    if (row.State == BlockState.Suggested) blocks.Blocks.Add(row.Id);
                }
                if (blocks.Blocks.Count > 0) findings.Add(blocks);

                foreach (ModGroupRef r in mod.Groups())
                {
                    List<BlockId> missing = Missing(r.Group, research);
                    if (missing.Count == 0) continue;
                    ResearchFinding f = new ResearchFinding();
                    f.Mod = mod;
                    f.Group = r.Group.Subtype;
                    f.Blocks.AddRange(missing);
                    findings.Add(f);
                }
            }
            return findings;
        }

        /// <summary>The blocks of the game's group of the same name that a mod's group lacks and does not leave out on purpose.</summary>
        public static List<BlockId> Missing(ResearchGroup group, GameResearch research)
        {
            List<BlockId> missing = new List<BlockId>();
            List<BlockId> theirs;
            if (!research.Groups.TryGetValue(group.Subtype, out theirs)) return missing;
            foreach (BlockId id in theirs)
            {
                if (!group.Members.Contains(id) && !group.LeftOut.Contains(id) && !missing.Contains(id)) missing.Add(id);
            }
            return missing;
        }
    }
}
