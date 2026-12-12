using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using VariantGroupEditor.Core;

namespace VariantGroupEditor.Ui
{
    /// <summary>Shared layout of the small windows: a content area and a row of buttons at the lower right.</summary>
    abstract class DialogBase : Form
    {
        protected readonly TableLayoutPanel Body = new TableLayoutPanel();
        protected readonly FlowLayoutPanel Buttons = new FlowLayoutPanel();

        protected DialogBase(string title, double widthEm, double heightEm)
        {
            Text = title;
            Font = SystemFonts.MessageBoxFont;
            AutoScaleMode = AutoScaleMode.Font;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MinimizeBox = false;
            MaximizeBox = false;
            ClientSize = new Size(Em(widthEm), Em(heightEm));
            MinimumSize = new Size(Em(40), Em(20));

            Body.Dock = DockStyle.Fill;
            Body.ColumnCount = 1;
            Body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            Body.Padding = new Padding(Em(0.8));

            Buttons.Dock = DockStyle.Bottom;
            Buttons.FlowDirection = FlowDirection.RightToLeft;
            Buttons.AutoSize = true;
            Buttons.Padding = new Padding(Em(0.8), 0, Em(0.3), Em(0.6));

            Controls.Add(Body);
            Controls.Add(Buttons);
        }

        protected int Em(double n) { return (int)Math.Round(n * Font.Height); }

        protected Button AddButton(string text, EventHandler click)
        {
            Button b = new Button();
            b.Text = text;
            b.AutoSize = true;
            b.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            b.Padding = new Padding(Em(0.6), Em(0.15), Em(0.6), Em(0.15));
            b.Margin = new Padding(Em(0.5), 0, 0, 0);
            if (click != null) b.Click += click;
            Buttons.Controls.Add(b);
            return b;
        }

        protected Label AddText(string text)
        {
            Label label = new Label();
            label.AutoSize = true;
            label.Dock = DockStyle.Fill;
            label.Text = text;
            label.Margin = new Padding(0, 0, 0, Em(0.5));
            MainForm.AddRow(Body, label);
            Body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Body.SizeChanged += delegate
            {
                label.MaximumSize = new Size(Math.Max(Em(10), Body.ClientSize.Width - Body.Padding.Horizontal), 0);
            };
            return label;
        }

        protected void AddFill(Control control)
        {
            control.Dock = DockStyle.Fill;
            MainForm.AddRow(Body, control);
            Body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        }
    }

    /// <summary>"Check all mods": the groups that lack blocks of the game's group, to tick and bring up to date.</summary>
    sealed class CheckAllForm : DialogBase
    {
        readonly ListView list = new ListView();
        readonly List<Finding> findings;
        public readonly List<Finding> Picked = new List<Finding>();

        public CheckAllForm(List<Finding> findings, GameData game) : base("Check all mods", 78, 30)
        {
            this.findings = findings;
            AddText("These groups replace a group of the game and lack some of its blocks. That is what a game update "
                + "leaves behind when it adds blocks to a group. The ticked groups get the missing blocks, each where the game has it. "
                + "To leave a block out for good, open the group and untick it there.");

            list.View = View.Details;
            list.CheckBoxes = true;
            list.FullRowSelect = true;
            list.HeaderStyle = ColumnHeaderStyle.Nonclickable;
            list.Columns.Add("Mod");
            list.Columns.Add("Group");
            list.Columns.Add("Blocks of the game that are missing");
            list.Resize += delegate { MainForm.FitColumns(list, 20, 24, 56); };
            foreach (Finding f in findings)
            {
                List<string> names = new List<string>();
                foreach (BlockId id in f.Missing)
                {
                    BlockInfo info = game.Catalog.Get(id);
                    string name = BlockCatalog.NameOf(id, null, game.Catalog);
                    if (name.Length == 0) name = id.Subtype;
                    else if (info != null && info.CubeSize.Length > 0) name += " (" + info.CubeSize.ToLowerInvariant() + ")";
                    names.Add(name);
                }
                ListViewItem item = new ListViewItem(new[] { f.Target.Mod.Name, f.Target.Group.Subtype, string.Join(", ", names.ToArray()) });
                item.Checked = true;
                item.ToolTipText = f.Target.File.Path;
                list.Items.Add(item);
            }
            list.ShowItemToolTips = true;
            AddFill(list);

            Button cancel = AddButton("Close", null);
            cancel.DialogResult = DialogResult.Cancel;
            Button ok = AddButton("Add the missing blocks", delegate
            {
                Picked.Clear();
                for (int i = 0; i < list.Items.Count; i++) if (list.Items[i].Checked) Picked.Add(this.findings[i]);
                DialogResult = Picked.Count > 0 ? DialogResult.OK : DialogResult.Cancel;
            });
            AcceptButton = ok;
            CancelButton = cancel;
        }
    }

    /// <summary>Picks blocks to put into a group: any block of the game or of the mod that is not on the list yet.</summary>
    sealed class BlockPicker : DialogBase
    {
        const int Most = 400;

        readonly TextBox filter = new TextBox();
        readonly ListView list = new ListView();
        readonly Label count;
        readonly List<Entry> all = new List<Entry>();
        public readonly List<BlockId> Picked = new List<BlockId>();

        sealed class Entry
        {
            public BlockId Id;
            public string Name, Size, From, Search;
        }

        public BlockPicker(GameData game, ModData mod, GroupSheet sheet) : base("Add block", 72, 34)
        {
            AddText("Type a part of a block's name or subtype. Blocks that are on the group's list already are not shown.");
            filter.Dock = DockStyle.Fill;
            filter.Margin = new Padding(0, 0, 0, Em(0.5));
            MainForm.AddRow(Body, filter);
            Body.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            list.View = View.Details;
            list.FullRowSelect = true;
            list.HideSelection = false;
            list.MultiSelect = true;
            list.Columns.Add("Block");
            list.Columns.Add("Size");
            list.Columns.Add("Type / Subtype");
            list.Columns.Add("From");
            list.Resize += delegate { MainForm.FitColumns(list, 27, 8, 37, 28); };
            list.DoubleClick += delegate { Accept(); };
            AddFill(list);
            count = AddText("");
            count.ForeColor = Color.FromArgb(130, 130, 130);

            foreach (BlockInfo info in mod.Catalog.InOrder) Add(info, "This mod", mod.Catalog, game, sheet);
            foreach (BlockInfo info in game.Catalog.InOrder)
            {
                if (mod.Catalog.Has(info.Id)) continue;
                string group;
                Add(info, game.GroupOf.TryGetValue(info.Id, out group) ? "Game, group " + group : "Game, in no group", mod.Catalog, game, sheet);
            }

            Button cancel = AddButton("Cancel", null);
            cancel.DialogResult = DialogResult.Cancel;
            Button ok = AddButton("Add to the group", delegate { Accept(); });
            AcceptButton = ok;
            CancelButton = cancel;
            filter.TextChanged += delegate { Fill(); };
            Shown += delegate { filter.Focus(); };
            Fill();
        }

        void Add(BlockInfo info, string from, BlockCatalog modBlocks, GameData game, GroupSheet sheet)
        {
            if (sheet.Has(info.Id)) return;
            Entry e = new Entry();
            e.Id = info.Id;
            e.Name = BlockCatalog.Text(info.DisplayName, modBlocks, game.Catalog);
            e.Size = info.CubeSize;
            e.From = from;
            e.Search = (e.Name + " " + info.Id + " " + from).ToLowerInvariant();
            all.Add(e);
        }

        void Fill()
        {
            string[] words = filter.Text.ToLowerInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            list.BeginUpdate();
            list.Items.Clear();
            int shown = 0, fit = 0;
            foreach (Entry e in all)
            {
                bool ok = true;
                foreach (string w in words) if (e.Search.IndexOf(w, StringComparison.Ordinal) < 0) ok = false;
                if (!ok) continue;
                fit++;
                if (shown >= Most) continue;
                ListViewItem item = new ListViewItem(new[] { e.Name, e.Size, e.Id.ToString(), e.From });
                item.Tag = e;
                list.Items.Add(item);
                shown++;
            }
            list.EndUpdate();
            count.Text = fit > shown ? "Showing the first " + shown + " of " + fit + " blocks. Type more to narrow it down."
                                     : fit == 1 ? "1 block." : fit + " blocks.";
        }

        void Accept()
        {
            Picked.Clear();
            foreach (ListViewItem item in list.SelectedItems) Picked.Add(((Entry)item.Tag).Id);
            if (Picked.Count == 0) return;
            DialogResult = DialogResult.OK;
        }
    }

    /// <summary>The folders that are looked through for mods.</summary>
    sealed class FoldersForm : DialogBase
    {
        readonly ListBox list = new ListBox();

        public FoldersForm(IEnumerable<string> folders) : base("Mod folders", 62, 22)
        {
            AddText("Folders that hold mods, like the game's own Mods folder or the folder you keep your mods in. "
                + "The folder of a single mod works too. Mods from the Workshop are better left out: Steam writes over them.");
            list.IntegralHeight = false;
            foreach (string f in folders) list.Items.Add(f);
            AddFill(list);

            Button close = AddButton("Close", null);
            close.DialogResult = DialogResult.OK;
            AddButton("Remove", delegate { if (list.SelectedIndex >= 0) list.Items.RemoveAt(list.SelectedIndex); });
            AddButton("Add...", delegate
            {
                using (FolderBrowserDialog dialog = new FolderBrowserDialog())
                {
                    dialog.Description = "Pick a folder that holds mods, or one mod's folder";
                    dialog.ShowNewFolderButton = false;
                    if (dialog.ShowDialog(this) == DialogResult.OK && !list.Items.Contains(dialog.SelectedPath)) list.Items.Add(dialog.SelectedPath);
                }
            });
            AcceptButton = close;
            CancelButton = close;
        }

        public List<string> Folders
        {
            get
            {
                List<string> all = new List<string>();
                foreach (object o in list.Items) all.Add((string)o);
                return all;
            }
        }
    }
}
