using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using ProgressionEditor.Core;
using VariantGroupEditor.Core;

namespace ProgressionEditor.Ui
{
    /// <summary>What a column of a list for looking things up shows.</summary>
    enum LookColumn { Block, Size, Id, UnlockedBy, AlsoBy, Unlocks, From }

    /// <summary>A list of blocks that only shows: no ticks, nothing to change.</summary>
    sealed class LookList : ListView
    {
        readonly LookColumn[] columns;
        readonly int[] percent;

        /// <summary>The group whose list this is: the "Also unlocked by" column names the block's other groups.</summary>
        public string Besides = "";

        public LookList(LookColumn[] columns, int[] percent)
        {
            this.columns = columns;
            this.percent = percent;
            View = View.Details;
            FullRowSelect = true;
            HideSelection = false;
            MultiSelect = true;
            ShowItemToolTips = true;
            HeaderStyle = ColumnHeaderStyle.Nonclickable;
            Dock = DockStyle.Fill;
            foreach (LookColumn c in columns) Columns.Add(Head(c));
            Resize += delegate { MainForm.FitColumns(this, percent); };
        }

        static string Head(LookColumn c)
        {
            switch (c)
            {
                case LookColumn.Block: return "Block";
                case LookColumn.Size: return "Size";
                case LookColumn.Id: return "Type / Subtype";
                case LookColumn.UnlockedBy: return "Unlocked by building";
                case LookColumn.AlsoBy: return "Also unlocked by";
                case LookColumn.Unlocks: return "Building it unlocks";
                default: return "From";
            }
        }

        string Cell(LookRow row, LookColumn c)
        {
            switch (c)
            {
                case LookColumn.Block: return row.Name.Length > 0 ? row.Name : row.From.Length == 0 ? "(no such block)" : "(no name)";
                case LookColumn.Size: return row.Size;
                case LookColumn.Id: return row.Id.ToString();
                case LookColumn.UnlockedBy: return row.UnlockedBy;
                case LookColumn.AlsoBy:
                {
                    List<string> others = new List<string>();
                    foreach (string g in row.Groups ?? new string[0]) if (g != Besides) others.Add("Group " + g);
                    return string.Join(", ", others.ToArray());
                }
                case LookColumn.Unlocks: return row.Unlocks;
                default: return row.From;
            }
        }

        public void Fill(IList<LookRow> rows)
        {
            ListViewItem[] items = new ListViewItem[rows.Count];
            for (int i = 0; i < rows.Count; i++)
            {
                LookRow row = rows[i];
                string[] cells = new string[columns.Length];
                for (int c = 0; c < columns.Length; c++) cells[c] = Cell(row, columns[c]);
                ListViewItem item = new ListViewItem(cells);
                item.ToolTipText = row.Id + "\nUnlocked by building: " + row.UnlockedBy
                    + (row.Unlocks.Length > 0 ? "\nBuilding it unlocks: " + row.Unlocks : "")
                    + (row.Public ? "" : "\nNot public: players cannot build it");
                if (!row.Public || row.From.Length == 0) item.ForeColor = MainForm.OffText;
                items[i] = item;
            }
            BeginUpdate();
            Items.Clear();
            Items.AddRange(items);
            EndUpdate();
            MainForm.FitColumns(this, percent);
        }
    }

    /// <summary>A line with "Find:" and a box to type into, for the lists below it.</summary>
    sealed class FindRow : FlowLayoutPanel
    {
        public readonly TextBox Box = new TextBox();

        public FindRow(int em, string hint)
        {
            AutoSize = true;
            WrapContents = false;
            Dock = DockStyle.Fill;
            Margin = new Padding(0, 0, 0, em / 4);
            Label label = new Label();
            label.Text = "Find:";
            label.AutoSize = true;
            label.Anchor = AnchorStyles.Left;
            label.Margin = new Padding(0, 0, em / 3, 0);
            Box.Width = em * 18;
            Box.Margin = new Padding(0, 0, em / 2, 0);
            Label tip = new Label();
            tip.Text = hint;
            tip.AutoSize = true;
            tip.Anchor = AnchorStyles.Left;
            tip.ForeColor = MainForm.OffText;
            Controls.Add(label);
            Controls.Add(Box);
            Controls.Add(tip);
        }
    }

    /// <summary>
    /// A research group to look at: the blocks that are in it, and the blocks it unlocks,
    /// with a box to find a block in both. Side by side in a window, or one above the
    /// other on a page.
    /// </summary>
    sealed class GroupDetails : TableLayoutPanel
    {
        readonly Label inCaption = new Label(), outCaption = new Label();
        readonly LookList inList, outList;
        readonly FindRow find;
        List<LookRow> members = new List<LookRow>(), unlocked = new List<LookRow>();
        string group = "";
        bool exists;

        public GroupDetails(Font font, bool sideBySide, bool withFrom)
        {
            int em = font.Height;
            Dock = DockStyle.Fill;
            Margin = new Padding(0);
            find = new FindRow(em, "part of a name, type or subtype, to look for a block in this group");
            find.Box.TextChanged += delegate { Refill(); };

            if (sideBySide)
            {
                inList = new LookList(new[] { LookColumn.Block, LookColumn.Size, LookColumn.Id }, new[] { 42, 13, 45 });
                outList = withFrom
                    ? new LookList(new[] { LookColumn.Block, LookColumn.Size, LookColumn.Id, LookColumn.From }, new[] { 34, 9, 38, 19 })
                    : new LookList(new[] { LookColumn.Block, LookColumn.Size, LookColumn.Id }, new[] { 42, 11, 47 });
            }
            else
            {
                inList = new LookList(new[] { LookColumn.Block, LookColumn.Size, LookColumn.Id, LookColumn.UnlockedBy }, new[] { 24, 7, 30, 39 });
                outList = withFrom
                    ? new LookList(new[] { LookColumn.Block, LookColumn.Size, LookColumn.Id, LookColumn.AlsoBy, LookColumn.Unlocks, LookColumn.From }, new[] { 22, 7, 28, 14, 16, 13 })
                    : new LookList(new[] { LookColumn.Block, LookColumn.Size, LookColumn.Id, LookColumn.AlsoBy, LookColumn.Unlocks }, new[] { 25, 7, 34, 16, 18 });
            }
            foreach (Label caption in new[] { inCaption, outCaption })
            {
                caption.AutoSize = true;
                caption.Dock = DockStyle.Fill;
                caption.Font = new Font(font, FontStyle.Bold);
                caption.Margin = new Padding(0, em / 4, 0, em / 6);
            }
            inList.Margin = new Padding(0, 0, sideBySide ? em / 2 : 0, em / 4);
            outList.Margin = new Padding(0, 0, 0, em / 4);

            if (sideBySide)
            {
                ColumnCount = 2;
                ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));
                ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));
                RowCount = 3;
                RowStyles.Add(new RowStyle(SizeType.AutoSize));
                RowStyles.Add(new RowStyle(SizeType.AutoSize));
                RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                Controls.Add(find, 0, 0);
                SetColumnSpan(find, 2);
                Controls.Add(inCaption, 0, 1);
                Controls.Add(outCaption, 1, 1);
                Controls.Add(inList, 0, 2);
                Controls.Add(outList, 1, 2);
            }
            else
            {
                ColumnCount = 1;
                ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                RowCount = 5;
                RowStyles.Add(new RowStyle(SizeType.AutoSize));
                RowStyles.Add(new RowStyle(SizeType.AutoSize));
                RowStyles.Add(new RowStyle(SizeType.Percent, 34));
                RowStyles.Add(new RowStyle(SizeType.AutoSize));
                RowStyles.Add(new RowStyle(SizeType.Percent, 66));
                Controls.Add(find, 0, 0);
                Controls.Add(inCaption, 0, 1);
                Controls.Add(inList, 0, 2);
                Controls.Add(outCaption, 0, 3);
                Controls.Add(outList, 0, 4);
            }
        }

        /// <summary>Shows a group. The text in the Find box stays, so the same block can be looked for in one group after another.</summary>
        public void Show(World world, string group)
        {
            this.group = group ?? "";
            outList.Besides = this.group;
            exists = world.Members(group) != null;
            members = Browse.Members(world, group);
            unlocked = Browse.Unlocked(world, group);
            Refill();
        }

        public string Filter
        {
            get { return find.Box.Text; }
            set { find.Box.Text = value ?? ""; }
        }

        /// <summary>The box to type into, for a window whose Enter key means OK: not while the box has the keyboard.</summary>
        public TextBox FindBox { get { return find.Box; } }

        void Refill()
        {
            string filter = find.Box.Text.Trim();
            List<LookRow> a = Browse.Filter(members, filter), b = Browse.Filter(unlocked, filter);
            inList.Fill(a);
            outList.Fill(b);
            if (group.Length == 0)
            {
                inCaption.Text = "Select a line to see its blocks.";
                outCaption.Text = "";
                return;
            }
            inCaption.Text = !exists ? "Group " + group + " does not exist."
                : "Group " + group + ": building one of " + Count(members.Count, "this", "these") + " by hand" + Shown(a.Count, members.Count, filter);
            outCaption.Text = "unlocks " + Count(unlocked.Count, "this", "these") + Shown(b.Count, unlocked.Count, filter);
        }

        static string Count(int n, string one, string many)
        {
            return n == 0 ? "no blocks" : n == 1 ? one + " 1 block" : many + " " + n + " blocks";
        }

        internal static string Shown(int shown, int all, string filter)
        {
            return filter.Length == 0 || all == 0 ? "" : "   (" + shown + " with \"" + filter + "\")";
        }
    }

    /// <summary>A list of blocks with what unlocks each and what each unlocks, and a box to find a block in it.</summary>
    sealed class BlocksPanel : TableLayoutPanel
    {
        readonly Label caption = new Label();
        readonly LookList list;
        readonly FindRow find;
        List<LookRow> rows = new List<LookRow>();
        string what = "blocks";

        public BlocksPanel(Font font)
        {
            int em = font.Height;
            Dock = DockStyle.Fill;
            Margin = new Padding(0);
            find = new FindRow(em, "part of a name, type or subtype, \"group 5\", \"always\". All words have to fit.");
            find.Box.TextChanged += delegate { Refill(); };
            list = new LookList(
                new[] { LookColumn.Block, LookColumn.Size, LookColumn.Id, LookColumn.UnlockedBy, LookColumn.Unlocks },
                new[] { 20, 6, 25, 31, 18 });
            list.Margin = new Padding(0, 0, 0, em / 4);
            caption.AutoSize = true;
            caption.Dock = DockStyle.Fill;
            caption.ForeColor = MainForm.OffText;
            caption.Margin = new Padding(0, 0, 0, em / 6);

            ColumnCount = 1;
            ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            RowCount = 3;
            RowStyles.Add(new RowStyle(SizeType.AutoSize));
            RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Controls.Add(find, 0, 0);
            Controls.Add(list, 0, 1);
            Controls.Add(caption, 0, 2);
        }

        public void Show(List<LookRow> rows, string what)
        {
            this.rows = rows;
            this.what = what;
            Refill();
        }

        public string Filter
        {
            get { return find.Box.Text; }
            set { find.Box.Text = value ?? ""; }
        }

        public void FocusFind() { find.Box.Focus(); }

        void Refill()
        {
            string filter = find.Box.Text.Trim();
            List<LookRow> fit = Browse.Filter(rows, filter);
            list.Fill(fit);
            caption.Text = filter.Length == 0 ? rows.Count + " " + what
                : fit.Count + " of " + rows.Count + " " + what + " with \"" + filter + "\"";
        }
    }

    /// <summary>"Game's blocks of this type...": what the game's own blocks of one type have, to compare a mod's block with.</summary>
    sealed class KindForm : DialogBase
    {
        public KindForm(World world, string type) : base("The game's " + type + " blocks", 92, 34)
        {
            AddText(Browse.KindText(world, type));
            World game = new World(world.Game, world.Research, null);
            List<LookRow> rows = new List<LookRow>();
            foreach (LookRow row in Browse.Blocks(game))
            {
                if (row.Id.Type == type) rows.Add(row);
            }
            BlocksPanel panel = new BlocksPanel(Font);
            AddFill(panel);
            panel.Show(rows, type + " blocks of the game");
            Button close = AddButton("Close", null);
            close.DialogResult = DialogResult.Cancel;
            CancelButton = close;
            Shown += delegate { panel.FocusFind(); };
        }
    }
}
