using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using BlueprintClassEditor.Core;

namespace BlueprintClassEditor.Ui
{
    /// <summary>A line with "Find:" and a box to type into, for the list below it.</summary>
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
    /// A line of text that can be selected and copied, for a folder or a file: it looks
    /// like a label and is a box that cannot be typed into.
    /// </summary>
    sealed class PathBox : TextBox
    {
        public PathBox(int em)
        {
            ReadOnly = true;
            BorderStyle = BorderStyle.None;
            BackColor = SystemColors.Control;
            TabStop = false;
            Dock = DockStyle.Fill;
            Margin = new Padding(0, 0, 0, em / 3);
        }
    }

    /// <summary>What the game has in one blueprint class, with a box to find a block or an item in it. Nothing to change.</summary>
    sealed class MembersPanel : TableLayoutPanel
    {
        static readonly int[] Percent = { 30, 14, 36, 20 };
        readonly Label caption = new Label();
        readonly ListView list = new ListView();
        readonly FindRow find;
        List<MemberLine> lines = new List<MemberLine>();

        public MembersPanel(Font font)
        {
            int em = font.Height;
            Dock = DockStyle.Fill;
            Margin = new Padding(0);
            find = new FindRow(em, "part of a name, type or subtype. All words have to fit.");
            find.Box.TextChanged += delegate { Refill(); };

            list.View = View.Details;
            list.FullRowSelect = true;
            list.HideSelection = false;
            list.MultiSelect = true;
            list.ShowItemToolTips = true;
            list.HeaderStyle = ColumnHeaderStyle.Nonclickable;
            list.Dock = DockStyle.Fill;
            list.Columns.Add("Block or item");
            list.Columns.Add("Kind");
            list.Columns.Add("Entry (Type / Subtype)");
            list.Columns.Add("From");
            list.Margin = new Padding(0, 0, 0, em / 4);
            list.Resize += delegate { MainForm.FitColumns(list, Percent); };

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

        /// <summary>Shows a class. The text in the Find box stays, so the same block can be looked for in one class after another.</summary>
        public void Show(List<MemberLine> lines)
        {
            this.lines = lines;
            Refill();
        }

        void Refill()
        {
            string filter = find.Box.Text.Trim();
            List<ListViewItem> items = new List<ListViewItem>();
            foreach (MemberLine line in lines)
            {
                if (!Browse.Fits(line, filter)) continue;
                ListViewItem item = new ListViewItem(new[] { line.Name.Length > 0 ? line.Name : "(no name)", line.Kind, line.Key, line.From });
                item.ToolTipText = line.Key;
                if (line.Kind.Length == 0 || line.From.IndexOf("not public", StringComparison.Ordinal) >= 0) item.ForeColor = MainForm.OffText;
                items.Add(item);
            }
            list.BeginUpdate();
            list.Items.Clear();
            list.Items.AddRange(items.ToArray());
            list.EndUpdate();
            MainForm.FitColumns(list, Percent);
            caption.Text = filter.Length == 0 ? lines.Count + (lines.Count == 1 ? " entry of the game" : " entries of the game")
                : items.Count + " of " + lines.Count + " entries of the game with \"" + filter + "\"";
        }
    }
}
