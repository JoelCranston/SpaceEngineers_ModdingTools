using System;
using System.Collections.Generic;

namespace VariantGroupEditor.Core
{
    /// <summary>What the game makes of a group's block list when it loads.</summary>
    public sealed class GameOrderResult
    {
        /// <summary>The blocks the game keeps (those it has a definition for), in the order it puts them.</summary>
        public readonly List<BlockId> Order = new List<BlockId>();
        /// <summary>True when the group keeps a block at all.</summary>
        public bool HasKey;
        /// <summary>The block the build menu (G) shows for the whole group.</summary>
        public BlockId Key;
        /// <summary>True when the game put a block pair in front of what the list starts with.</summary>
        public bool Moved;
        /// <summary>The first block the game keeps, as the list has it.</summary>
        public BlockId First;
    }

    /// <summary>
    /// The game's own reordering of a variant group (MyBlockVariantGroup.CreateBlockStages and
    /// Postprocess), followed step by step: the first block of the list that exists as a large
    /// and a small block (same BlockPairName) is moved to the front, the large one first, and
    /// the block then in front is the one the build menu shows. Without such a pair the list
    /// stays as it is.
    /// </summary>
    public static class GameOrder
    {
        const int Large = 0, Small = 1;

        static int SizeOf(BlockInfo info)
        {
            return string.Equals(info.CubeSize, "Small", StringComparison.OrdinalIgnoreCase) ? Small : Large;
        }

        static BlockInfo Info(BlockId id, BlockCatalog game, BlockCatalog mod)
        {
            return (mod != null ? mod.Get(id) : null) ?? (game != null ? game.Get(id) : null);
        }

        /// <summary>
        /// Pair name to its large and its small block, as the game fills it: every block of the
        /// game and the mod, a mod's definition in place of the game's, a later block of the
        /// same pair and size in place of an earlier one.
        /// </summary>
        public static Dictionary<string, BlockId?[]> Pairs(BlockCatalog game, BlockCatalog mod)
        {
            Dictionary<string, BlockId?[]> pairs = new Dictionary<string, BlockId?[]>(StringComparer.Ordinal);
            if (game != null)
            {
                foreach (BlockInfo info in game.InOrder) Note(pairs, Info(info.Id, game, mod));
            }
            if (mod != null)
            {
                foreach (BlockInfo info in mod.InOrder)
                {
                    if (game == null || !game.Has(info.Id)) Note(pairs, mod.Get(info.Id));
                }
            }
            return pairs;
        }

        static void Note(Dictionary<string, BlockId?[]> pairs, BlockInfo info)
        {
            if (info == null || info.PairName.Length == 0) return;
            BlockId?[] pair;
            if (!pairs.TryGetValue(info.PairName, out pair))
            {
                pair = new BlockId?[2];
                pairs.Add(info.PairName, pair);
            }
            pair[SizeOf(info)] = info.Id;
        }

        public static GameOrderResult Of(IList<BlockId> blocks, BlockCatalog game, BlockCatalog mod)
        {
            return Of(blocks, game, mod, Pairs(game, mod));
        }

        public static GameOrderResult Of(IList<BlockId> blocks, BlockCatalog game, BlockCatalog mod, Dictionary<string, BlockId?[]> pairs)
        {
            GameOrderResult result = new GameOrderResult();
            List<BlockId> order = result.Order;
            // The game drops a block it has no definition for.
            foreach (BlockId id in blocks) if (Info(id, game, mod) != null) order.Add(id);
            if (order.Count == 0) return result;
            result.HasKey = true;
            result.First = order[0];

            BlockId?[] chosen = null;
            foreach (BlockId id in order)
            {
                BlockId?[] pair;
                string name = Info(id, game, mod).PairName;
                if (name.Length > 0 && pairs.TryGetValue(name, out pair) && pair[Large].HasValue && pair[Small].HasValue)
                {
                    chosen = pair;
                    break;
                }
            }

            if (chosen != null)
            {
                // The blocks of that pair the list already starts with stay where they are.
                int at = 0;
                while (at < order.Count && (order[at].Equals(chosen[Large].Value) || order[at].Equals(chosen[Small].Value))) at++;
                for (int size = Large; size <= Small; size++)
                {
                    BlockId block = chosen[size].Value;
                    int from = order.IndexOf(block);
                    if (from > at)
                    {
                        order.RemoveAt(from);
                        order.Insert(at, block);
                        at++;
                    }
                }
            }
            result.Key = order[0];
            result.Moved = !result.Key.Equals(result.First);
            return result;
        }
    }
}
