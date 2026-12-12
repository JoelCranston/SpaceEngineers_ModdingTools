using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using VariantGroupEditor.Core;

namespace ProgressionEditor.Core
{
    /// <summary>One block in a list that is only for looking things up: where it stands in the progression.</summary>
    public sealed class LookRow
    {
        public BlockId Id;
        public string Name = "", Size = "";
        /// <summary>"Game", or the name of the mod that defines the block. Empty: nobody defines it.</summary>
        public string From = "";
        public bool Public = true;
        /// <summary>The groups that unlock it. Null: no entry, so always available.</summary>
        public string[] Groups;
        /// <summary>The groups it is a member of: building it unlocks their blocks.</summary>
        public List<string> MemberOf = new List<string>();
        /// <summary>What the columns say, for the filter.</summary>
        public string UnlockedBy = "", Unlocks = "";
    }

    /// <summary>The game's blocks of one type that have the same progression.</summary>
    public sealed class KindPart
    {
        /// <summary>The groups that unlock these blocks. Empty: always available.</summary>
        public string[] Groups = new string[0];
        /// <summary>Always available as blocks the progression starts with: members of these groups.</summary>
        public List<string> StartOf = new List<string>();
        public List<BlockId> Blocks = new List<BlockId>();
    }

    /// <summary>
    /// Looking things up in the progression without changing anything: every block with
    /// what unlocks it and what it unlocks, a group's blocks, and what the game's blocks
    /// of one type have.
    /// </summary>
    public static class Browse
    {
        public const string Always = "Always available";
        public const string StartBlock = "Always available: a starting block";

        /// <summary>One block as the world has it.</summary>
        public static LookRow Row(World world, BlockId id)
        {
            return Row(world, id, null);
        }

        static LookRow Row(World world, BlockId id, Dictionary<BlockId, List<string>> memberOf)
        {
            LookRow row = new LookRow();
            row.Id = id;
            BlockInfo info = world.Info(id);
            row.Name = world.NameOf(id);
            if (info != null)
            {
                row.Size = info.CubeSize;
                row.Public = info.Public;
                row.From = world.Mod != null && world.Mod.Mod.Catalog.Has(id) ? world.Mod.Name : "Game";
            }
            row.Groups = world.EntryOf(id);
            if (memberOf != null)
            {
                List<string> groups;
                if (memberOf.TryGetValue(id, out groups)) row.MemberOf = groups;
            }
            else
            {
                foreach (string g in world.GroupList())
                {
                    List<BlockId> members = world.Members(g);
                    if (members != null && members.Contains(id)) row.MemberOf.Add(g);
                }
            }
            row.UnlockedBy = UnlockedBy(world, row);
            row.Unlocks = Unlocks(world, row);
            return row;
        }

        static Dictionary<BlockId, List<string>> MemberMap(World world)
        {
            Dictionary<BlockId, List<string>> map = new Dictionary<BlockId, List<string>>();
            foreach (string g in world.GroupList())
            {
                List<BlockId> members = world.Members(g);
                if (members == null) continue;
                foreach (BlockId id in members)
                {
                    List<string> groups;
                    if (!map.TryGetValue(id, out groups)) map[id] = groups = new List<string>();
                    if (!groups.Contains(g)) groups.Add(g);
                }
            }
            return map;
        }

        static List<LookRow> Rows(World world, IEnumerable<BlockId> ids)
        {
            Dictionary<BlockId, List<string>> map = MemberMap(world);
            List<LookRow> rows = new List<LookRow>();
            HashSet<BlockId> seen = new HashSet<BlockId>();
            foreach (BlockId id in ids)
            {
                if (seen.Add(id)) rows.Add(Row(world, id, map));
            }
            return rows;
        }

        /// <summary>Every block of the game in the game's order, then the mod's own when the world has a mod.</summary>
        public static List<LookRow> Blocks(World world)
        {
            List<BlockId> ids = new List<BlockId>();
            foreach (BlockInfo info in world.Game.Catalog.InOrder) ids.Add(info.Id);
            if (world.Mod != null)
            {
                foreach (BlockInfo info in world.Mod.Mod.Catalog.InOrder) ids.Add(info.Id);
            }
            return Rows(world, ids);
        }

        /// <summary>The blocks of a group: building one of them unlocks what names the group. Empty for a group that does not exist.</summary>
        public static List<LookRow> Members(World world, string group)
        {
            return Rows(world, world.Members(group) ?? new List<BlockId>());
        }

        /// <summary>The blocks that name a group as what unlocks them.</summary>
        public static List<LookRow> Unlocked(World world, string group)
        {
            return Rows(world, world.Unlocked(group));
        }

        /// <summary>
        /// The "Unlocked by building" column: the groups by their blocks, or why the block
        /// needs no unlocking.
        /// </summary>
        public static string UnlockedBy(World world, LookRow row)
        {
            if (row.Groups == null || row.Groups.Length == 0)
            {
                return row.MemberOf.Count > 0 ? StartBlock : Always;
            }
            if (!world.Locks(row.Groups))
            {
                return Always + ": " + world.GroupProblem(row.Groups[0]);
            }
            List<string> labels = new List<string>();
            foreach (string g in row.Groups) labels.Add(world.GroupLabel(g));
            return string.Join(" or ", labels.ToArray());
        }

        /// <summary>The "Building it unlocks" column: "Group 24 (37 blocks)", or nothing for a block that is in no group.</summary>
        public static string Unlocks(World world, LookRow row)
        {
            List<string> parts = new List<string>();
            foreach (string g in row.MemberOf)
            {
                int n = world.UnlockCount(g);
                parts.Add("Group " + g + " (" + (n == 1 ? "1 block" : n + " blocks") + ")");
            }
            return string.Join(", ", parts.ToArray());
        }

        static readonly Regex GroupWord = new Regex(@"\bgroup\s+(\S+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        /// <summary>
        /// True when every word of the filter is in what the row shows: name, size, type
        /// and subtype, where it is from, and "Always available" for a block that needs no
        /// unlocking. Case does not matter. "group 5" is not two words: it fits a block
        /// that group 5 unlocks and a block that is in group 5, and no block of group 15.
        /// The blocks' names in a group's label are not looked at, or "cargo" would fit
        /// every block that a cargo container unlocks. An empty filter fits every row.
        /// </summary>
        public static bool Fits(LookRow row, string filter)
        {
            if (string.IsNullOrEmpty(filter)) return true;
            foreach (Match m in GroupWord.Matches(filter))
            {
                string g = m.Groups[1].Value;
                bool has = false;
                if (row.Groups != null)
                {
                    foreach (string have in row.Groups) if (string.Equals(have, g, StringComparison.OrdinalIgnoreCase)) has = true;
                }
                foreach (string have in row.MemberOf) if (string.Equals(have, g, StringComparison.OrdinalIgnoreCase)) has = true;
                if (!has) return false;
            }
            string words = GroupWord.Replace(filter, " ");
            string text = row.Name + "\n" + row.Size + "\n" + row.Id + "\n" + row.From
                + (row.UnlockedBy.StartsWith(Always, StringComparison.Ordinal) ? "\n" + row.UnlockedBy : "");
            foreach (string word in words.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (text.IndexOf(word, StringComparison.OrdinalIgnoreCase) < 0) return false;
            }
            return true;
        }

        public static List<LookRow> Filter(IList<LookRow> rows, string filter)
        {
            List<LookRow> fit = new List<LookRow>();
            foreach (LookRow row in rows)
            {
                if (Fits(row, filter)) fit.Add(row);
            }
            return fit;
        }

        /// <summary>
        /// The game's blocks of one type that a player can build, sorted by what unlocks
        /// them: the most common answer first. The blocks the progression starts with are a
        /// part of their own, as they are free for another reason than plain blocks.
        /// </summary>
        public static List<KindPart> Kind(World world, string type)
        {
            World game = new World(world.Game, world.Research, null);
            Dictionary<BlockId, List<string>> map = MemberMap(game);
            List<KindPart> parts = new List<KindPart>();
            Dictionary<string, KindPart> byKey = new Dictionary<string, KindPart>(StringComparer.Ordinal);
            foreach (BlockInfo info in world.Game.Catalog.InOrder)
            {
                if (!info.Public || info.Id.Type != type) continue;
                string[] groups;
                if (!world.Research.Entries.TryGetValue(info.Id, out groups) || !game.Locks(groups)) groups = new string[0];
                List<string> startOf = new List<string>();
                if (groups.Length == 0) map.TryGetValue(info.Id, out startOf);
                if (startOf == null) startOf = new List<string>();
                string[] sorted = (string[])groups.Clone();
                Array.Sort(sorted, StringComparer.Ordinal);
                string key = groups.Length > 0 ? "g\n" + string.Join("\n", sorted) : startOf.Count > 0 ? "s" : "";
                KindPart part;
                if (!byKey.TryGetValue(key, out part))
                {
                    part = new KindPart();
                    part.Groups = groups;
                    byKey[key] = part;
                    parts.Add(part);
                }
                part.Blocks.Add(info.Id);
                foreach (string g in startOf)
                {
                    if (!part.StartOf.Contains(g)) part.StartOf.Add(g);
                }
            }
            // The most common first, in the order found among equals.
            List<KindPart> sortedParts = new List<KindPart>();
            foreach (KindPart part in parts)
            {
                int at = sortedParts.Count;
                while (at > 0 && sortedParts[at - 1].Blocks.Count < part.Blocks.Count) at--;
                sortedParts.Insert(at, part);
            }
            return sortedParts;
        }

        /// <summary>
        /// One line on what the game's blocks of a type have: "The game's 20 CargoContainer
        /// blocks: 12 are always available as starting blocks of Group 24 (Small Cargo
        /// Container, ...). 8 need Group 5 (Armory, ...)."
        /// </summary>
        public static string KindText(World world, string type)
        {
            List<KindPart> parts = Kind(world, type);
            int all = 0;
            foreach (KindPart part in parts) all += part.Blocks.Count;
            if (all == 0) return "The game has no " + type + " blocks that a player can build.";
            World game = new World(world.Game, world.Research, null);
            List<string> says = new List<string>();
            foreach (KindPart part in parts)
            {
                int n = part.Blocks.Count;
                string names = " (" + game.Names(part.Blocks, 3) + ")";
                if (part.Groups.Length > 0)
                {
                    List<string> labels = new List<string>();
                    foreach (string g in part.Groups) labels.Add("Group " + g);
                    says.Add(n + (n == 1 ? " needs " : " need ") + string.Join(" or ", labels.ToArray()) + names);
                }
                else if (part.StartOf.Count > 0)
                {
                    List<string> labels = new List<string>();
                    foreach (string g in part.StartOf) labels.Add("Group " + g);
                    says.Add(n + (n == 1 ? " is always available as a starting block of " : " are always available as starting blocks of ")
                        + string.Join(" and ", labels.ToArray()) + names);
                }
                else
                {
                    says.Add(n + (n == 1 ? " is" : " are") + " always available" + names);
                }
            }
            return "The game's " + (all == 1 ? "one " + type + " block" : all + " " + type + " blocks") + ": "
                + string.Join(". ", says.ToArray()) + ".";
        }
    }
}
