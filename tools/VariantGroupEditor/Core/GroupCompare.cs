using System;
using System.Collections.Generic;

namespace VariantGroupEditor.Core
{
    /// <summary>
    /// Compares a mod's group with the game's group of the same name. A mod's group replaces
    /// the game's whole group (the game keeps one group per name, the last one read), so
    /// every block the game's group has and the mod's lacks drops out of the group.
    /// </summary>
    public static class GroupCompare
    {
        /// <summary>The game's blocks that the mod's group lacks and that are not left out on purpose, in the game's order.</summary>
        public static List<BlockId> Missing(IList<BlockId> mod, IList<BlockId> game, IList<BlockId> leftOut)
        {
            List<BlockId> missing = new List<BlockId>();
            foreach (BlockId id in game)
            {
                if (mod.Contains(id) || missing.Contains(id)) continue;
                if (leftOut != null && leftOut.Contains(id)) continue;
                missing.Add(id);
            }
            return missing;
        }

        /// <summary>
        /// Where a block of the game's group goes in the mod's list: behind the nearest block
        /// that stands before it in the game's group, else in front of the nearest one that
        /// stands behind it, else at the start.
        /// </summary>
        public static int InsertIndex(IList<BlockId> current, IList<BlockId> game, BlockId add)
        {
            int at = game.IndexOf(add);
            if (at < 0) return current.Count;
            for (int k = at - 1; k >= 0; k--)
            {
                int pos = current.IndexOf(game[k]);
                if (pos >= 0) return pos + 1;
            }
            for (int k = at + 1; k < game.Count; k++)
            {
                int pos = current.IndexOf(game[k]);
                if (pos >= 0) return pos;
            }
            return 0;
        }

        /// <summary>The mod's list with the missing game blocks put in, each at its place in the game's order.</summary>
        public static List<BlockId> Merge(IList<BlockId> mod, IList<BlockId> game, IList<BlockId> leftOut)
        {
            List<BlockId> merged = new List<BlockId>(mod);
            foreach (BlockId id in Missing(mod, game, leftOut))
            {
                merged.Insert(InsertIndex(merged, game, id), id);
            }
            return merged;
        }

        /// <summary>Blocks a list names more than once.</summary>
        public static List<BlockId> Twice(IList<BlockId> blocks)
        {
            List<BlockId> seen = new List<BlockId>(), twice = new List<BlockId>();
            foreach (BlockId id in blocks)
            {
                if (seen.Contains(id)) { if (!twice.Contains(id)) twice.Add(id); }
                else seen.Add(id);
            }
            return twice;
        }
    }

    /// <summary>One line of the "check all mods" list: a mod's group that lacks blocks of the game's group.</summary>
    public sealed class Finding
    {
        public ModGroup Target;
        public List<BlockId> Missing = new List<BlockId>();
    }

    public static class Checker
    {
        /// <summary>Every group of these mods that replaces a group of the game and lacks some of its blocks.</summary>
        public static List<Finding> Findings(IEnumerable<ModData> mods, GameData game)
        {
            List<Finding> found = new List<Finding>();
            foreach (ModData mod in mods)
            {
                foreach (ModGroup mg in mod.Groups())
                {
                    SbcGroup theirs = game.Find(mg.Group.Subtype);
                    if (theirs == null) continue;
                    List<BlockId> missing = GroupCompare.Missing(mg.Group.Blocks, theirs.Blocks, mg.Group.LeftOut);
                    if (missing.Count == 0) continue;
                    Finding f = new Finding();
                    f.Target = mg;
                    f.Missing = missing;
                    found.Add(f);
                }
            }
            return found;
        }
    }
}
