using System;
using System.Collections.Generic;

namespace VariantGroupEditor.Core
{
    public enum RowState
    {
        /// <summary>In the mod's group.</summary>
        In,
        /// <summary>In the game's group, not in the mod's, and nobody decided about it yet.</summary>
        New,
        /// <summary>In the game's group and left out of the mod's on purpose.</summary>
        LeftOut,
        /// <summary>Not in the group, offered for it: a block of the mod that is in none of its groups, or one just taken out.</summary>
        Off
    }

    public enum RowSource { Game, Mod, Unknown }

    public sealed class SheetRow
    {
        public BlockId Id;
        public RowState State;
        public RowSource Source;
        /// <summary>A block of the game's group that this group replaces.</summary>
        public bool OfGameGroup;
        /// <summary>The other group of the game that has this block, or "".</summary>
        public string OtherGroup = "";
        public bool Ticked { get { return State == RowState.In; } }
    }

    /// <summary>
    /// What the editor's block list shows for one group of a mod, and what a tick, a move or
    /// a button does to it. No window in here, so it can be checked without one.
    /// </summary>
    public sealed class GroupSheet
    {
        public readonly List<SheetRow> Rows = new List<SheetRow>();
        public string Subtype = "";
        public bool ReplacesGameGroup;
        List<BlockId> gameBlocks = new List<BlockId>();
        BlockCatalog gameCatalog, modCatalog;
        Dictionary<string, BlockId?[]> pairs;

        public static GroupSheet Build(SbcGroup group, GameData game, ModData mod)
        {
            GroupSheet sheet = new GroupSheet();
            sheet.Subtype = group.Subtype;
            SbcGroup theirs = game != null ? game.Find(group.Subtype) : null;
            sheet.ReplacesGameGroup = theirs != null;
            if (theirs != null) sheet.gameBlocks = new List<BlockId>(theirs.Blocks);
            BlockCatalog modBlocks = mod != null ? mod.Catalog : null;
            sheet.gameCatalog = game != null ? game.Catalog : null;
            sheet.modCatalog = modBlocks;

            foreach (BlockId id in group.Blocks) sheet.Rows.Add(sheet.Row(id, RowState.In, game, modBlocks));

            // The game's blocks the mod's group lacks, each where the game has it.
            List<BlockId> ids = new List<BlockId>(group.Blocks);
            foreach (BlockId id in sheet.gameBlocks)
            {
                if (ids.Contains(id)) continue;
                int at = GroupCompare.InsertIndex(ids, sheet.gameBlocks, id);
                ids.Insert(at, id);
                RowState state = group.LeftOut.Contains(id) ? RowState.LeftOut : RowState.New;
                sheet.Rows.Insert(at, sheet.Row(id, state, game, modBlocks));
            }

            // The mod's own blocks that are in none of its groups.
            if (mod != null)
            {
                List<BlockId> grouped = new List<BlockId>();
                foreach (ModGroup mg in mod.Groups()) grouped.AddRange(mg.Group.Blocks);
                foreach (BlockInfo info in mod.Catalog.InOrder)
                {
                    if (grouped.Contains(info.Id) || ids.Contains(info.Id)) continue;
                    ids.Add(info.Id);
                    sheet.Rows.Add(sheet.Row(info.Id, RowState.Off, game, modBlocks));
                }
            }
            return sheet;
        }

        SheetRow Row(BlockId id, RowState state, GameData game, BlockCatalog modBlocks)
        {
            SheetRow row = new SheetRow();
            row.Id = id;
            row.State = state;
            row.OfGameGroup = gameBlocks.Contains(id);
            if (modBlocks != null && modBlocks.Has(id)) row.Source = RowSource.Mod;
            else if (game != null && game.Catalog.Has(id)) row.Source = RowSource.Game;
            else row.Source = RowSource.Unknown;
            string other;
            if (game != null && game.GroupOf.TryGetValue(id, out other) && other != Subtype) row.OtherGroup = other;
            return row;
        }

        public int NewCount
        {
            get
            {
                int n = 0;
                foreach (SheetRow row in Rows) if (row.State == RowState.New) n++;
                return n;
            }
        }

        /// <summary>A tick was set or taken away.</summary>
        public void SetTicked(int index, bool ticked)
        {
            SheetRow row = Rows[index];
            if (ticked) row.State = RowState.In;
            else if (row.State == RowState.In) row.State = row.OfGameGroup ? RowState.LeftOut : RowState.Off;
        }

        /// <summary>"I do not want this block of the game's group": it stops being counted as new.</summary>
        public void LeaveOut(int index)
        {
            SheetRow row = Rows[index];
            if (row.OfGameGroup && row.State != RowState.In) row.State = RowState.LeftOut;
        }

        public int AddAllNew()
        {
            int n = 0;
            foreach (SheetRow row in Rows)
            {
                if (row.State != RowState.New) continue;
                row.State = RowState.In;
                n++;
            }
            return n;
        }

        /// <summary>Moves a row one place up (-1) or down (+1). Gives back where it is now.</summary>
        public int Move(int index, int step)
        {
            int to = index + step;
            if (index < 0 || index >= Rows.Count || to < 0 || to >= Rows.Count) return index;
            SheetRow row = Rows[index];
            Rows[index] = Rows[to];
            Rows[to] = row;
            return to;
        }

        /// <summary>The picked rows, each once, lowest first, without numbers that are no row.</summary>
        List<int> Picked(IEnumerable<int> rows)
        {
            List<int> picked = new List<int>();
            foreach (int i in rows)
            {
                if (i >= 0 && i < Rows.Count && !picked.Contains(i)) picked.Add(i);
            }
            picked.Sort();
            return picked;
        }

        /// <summary>
        /// Moves the picked rows one place up (-1) or down (+1), together. A row at the end
        /// stays, and so does one that is held up by a picked row that stays. Gives back
        /// where the picked rows are now.
        /// </summary>
        public List<int> MoveBy(IEnumerable<int> rows, int step)
        {
            List<int> picked = Picked(rows);
            if (step < 0)
            {
                for (int k = 0; k < picked.Count; k++)
                {
                    int i = picked[k];
                    if (i == 0 || picked.Contains(i - 1)) continue;
                    Move(i, -1);
                    picked[k] = i - 1;
                }
            }
            else if (step > 0)
            {
                for (int k = picked.Count - 1; k >= 0; k--)
                {
                    int i = picked[k];
                    if (i == Rows.Count - 1 || picked.Contains(i + 1)) continue;
                    Move(i, 1);
                    picked[k] = i + 1;
                }
            }
            return picked;
        }

        /// <summary>True when <see cref="MoveBy"/> would move at least one of the picked rows.</summary>
        public bool CanMoveBy(IEnumerable<int> rows, int step)
        {
            List<int> picked = Picked(rows);
            foreach (int i in picked)
            {
                int to = i + (step < 0 ? -1 : 1);
                if (to >= 0 && to < Rows.Count && !picked.Contains(to)) return true;
            }
            return false;
        }

        /// <summary>
        /// Takes the picked rows out and puts them, in their order, in front of the row that
        /// is at <paramref name="before"/> now (the number of rows: at the end). This is what a
        /// drop does. Gives back where the picked rows are now.
        /// </summary>
        public List<int> MoveTo(IEnumerable<int> rows, int before)
        {
            List<int> picked = Picked(rows);
            if (before < 0) before = 0;
            if (before > Rows.Count) before = Rows.Count;
            List<SheetRow> moving = new List<SheetRow>();
            int target = before;
            foreach (int i in picked)
            {
                moving.Add(Rows[i]);
                if (i < before) target--;
            }
            for (int k = picked.Count - 1; k >= 0; k--) Rows.RemoveAt(picked[k]);
            Rows.InsertRange(target, moving);
            List<int> now = new List<int>();
            for (int k = 0; k < moving.Count; k++) now.Add(target + k);
            return now;
        }

        public List<int> MoveToTop(IEnumerable<int> rows) { return MoveTo(rows, 0); }

        /// <summary>
        /// Puts the picked rows last in the group: behind the last ticked row. What follows
        /// there are rows without a tick, which are not in the group, so their order means
        /// nothing. Picked rows without a tick go to the end of the list.
        /// </summary>
        public List<int> MoveToBottom(IEnumerable<int> rows)
        {
            List<int> picked = Picked(rows);
            int lastTicked = -1;
            bool allTicked = true;
            for (int i = 0; i < Rows.Count; i++)
            {
                if (picked.Contains(i)) { if (!Rows[i].Ticked) allTicked = false; }
                else if (Rows[i].Ticked) lastTicked = i;
            }
            if (!allTicked) return MoveTo(picked, Rows.Count);
            if (lastTicked < 0) return MoveTo(picked, picked.Count > 0 ? picked[0] : 0);
            return MoveTo(picked, lastTicked + 1);
        }

        /// <summary>Puts another block into the group, behind the last block that is in it. Gives back its row.</summary>
        public int Add(BlockId id, GameData game, ModData mod)
        {
            for (int i = 0; i < Rows.Count; i++)
            {
                if (!Rows[i].Id.Equals(id)) continue;
                Rows[i].State = RowState.In;
                return i;
            }
            int at = 0;
            for (int i = 0; i < Rows.Count; i++)
            {
                if (Rows[i].State == RowState.In) at = i + 1;
            }
            Rows.Insert(at, Row(id, RowState.In, game, mod != null ? mod.Catalog : null));
            return at;
        }

        public bool Has(BlockId id)
        {
            foreach (SheetRow row in Rows) if (row.Id.Equals(id)) return true;
            return false;
        }

        /// <summary>The group's blocks as they would be saved.</summary>
        public List<BlockId> Blocks()
        {
            List<BlockId> blocks = new List<BlockId>();
            foreach (SheetRow row in Rows) if (row.State == RowState.In) blocks.Add(row.Id);
            return blocks;
        }

        public List<BlockId> LeftOut()
        {
            List<BlockId> blocks = new List<BlockId>();
            foreach (SheetRow row in Rows) if (row.State == RowState.LeftOut) blocks.Add(row.Id);
            return blocks;
        }

        /// <summary>True when saving would change the file.</summary>
        public bool Changed(SbcGroup original)
        {
            if (!SbcDocument.Same(Blocks(), original.Blocks)) return true;
            List<BlockId> left = LeftOut();
            if (left.Count != original.LeftOut.Count) return true;
            foreach (BlockId id in left) if (!original.LeftOut.Contains(id)) return true;
            return false;
        }

        /// <summary>The first ticked row, or -1.</summary>
        public int FirstTicked()
        {
            for (int i = 0; i < Rows.Count; i++) if (Rows[i].State == RowState.In) return i;
            return -1;
        }

        /// <summary>What the game makes of the ticked blocks: its order, and the block its block list (G menu) shows for all of them.</summary>
        public GameOrderResult InGame()
        {
            if (pairs == null) pairs = GameOrder.Pairs(gameCatalog, modCatalog);
            return GameOrder.Of(Blocks(), gameCatalog, modCatalog, pairs);
        }

        /// <summary>
        /// The row of the block the game shows in its block list for the whole group, or -1.
        /// Not always the first ticked row: see <see cref="GameOrder"/>.
        /// </summary>
        public int KeyRow()
        {
            GameOrderResult g = InGame();
            if (!g.HasKey) return -1;
            for (int i = 0; i < Rows.Count; i++) if (Rows[i].State == RowState.In && Rows[i].Id.Equals(g.Key)) return i;
            return -1;
        }
    }
}
