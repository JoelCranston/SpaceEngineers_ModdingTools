using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using ProgressionEditor.Core;
using VariantGroupEditor.Core;

namespace ProgressionEditor.Ui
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
            // Not larger than the screen, whatever its scaling.
            Rectangle screen = Screen.PrimaryScreen.WorkingArea;
            ClientSize = new Size(Math.Min(Em(widthEm), screen.Width * 9 / 10), Math.Min(Em(heightEm), screen.Height * 85 / 100));
            MinimumSize = new Size(Math.Min(Em(40), screen.Width / 2), Math.Min(Em(20), screen.Height / 2));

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
            AddControl(label);
            Body.SizeChanged += delegate
            {
                label.MaximumSize = new Size(Math.Max(Em(10), Body.ClientSize.Width - Body.Padding.Horizontal), 0);
            };
            return label;
        }

        /// <summary>A control in a row of its own that is as high as the control needs.</summary>
        protected void AddControl(Control control)
        {
            MainForm.AddRow(Body, control);
            Body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        }

        protected void AddFill(Control control)
        {
            control.Dock = DockStyle.Fill;
            MainForm.AddRow(Body, control);
            Body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        }
    }

    /// <summary>
    /// "Unlocked by...": the research groups in the order of the game's progression, to
    /// tick the ones whose blocks unlock the picked blocks.
    /// </summary>
    sealed class GroupPicker : DialogBase
    {
        readonly ListView list = new ListView();
        readonly GroupDetails details;
        public readonly List<string> Picked = new List<string>();

        public GroupPicker(World world, IList<string> current, string forWhat) : base("Unlocked by", 100, 46)
        {
            AddText("Tick what has to be built before " + forWhat + " can be built. One block of one ticked line is enough, built by the "
                + "player or by someone of the player's faction. With no tick the block is always available. The lines are in the order "
                + "of the game's progression: a line set in comes after the one above it. Select a line to see below it which blocks "
                + "are in the group and which blocks it unlocks.");

            list.View = View.Details;
            list.CheckBoxes = true;
            list.FullRowSelect = true;
            list.HideSelection = false;
            list.MultiSelect = false;
            list.ShowItemToolTips = true;
            list.HeaderStyle = ColumnHeaderStyle.Nonclickable;
            list.Columns.Add("Build one of these blocks");
            list.Columns.Add("Group");
            list.Columns.Add("Comes after");
            list.Columns.Add("Unlocks");
            list.Resize += delegate { MainForm.FitColumns(list, 46, 12, 30, 12); };

            List<string> shown = new List<string>();
            foreach (KeyValuePair<string, int> line in world.Tree())
            {
                string group = line.Key;
                shown.Add(group);
                List<BlockId> members = world.Members(group) ?? new List<BlockId>();
                List<string> after = new List<string>();
                foreach (string parent in world.Parents(group)) after.Add(world.GroupName(parent));
                int unlocks = world.UnlockCount(group);
                ListViewItem item = new ListViewItem(new[]
                {
                    new string(' ', line.Value * 5) + world.GroupName(group),
                    group,
                    string.Join("; ", after.ToArray()),
                    unlocks == 1 ? "1 block" : unlocks + " blocks"
                });
                item.Tag = group;
                item.Checked = current.Contains(group);
                item.ToolTipText = world.Names(members, 40);
                string problem = world.GroupProblem(group);
                if (problem != null)
                {
                    item.ForeColor = MainForm.BadText;
                    item.SubItems[2].Text = problem;
                }
                else if (world.Mod != null && world.Mod.FindGroup(group) != null && !world.Research.Groups.ContainsKey(group))
                {
                    item.SubItems[1].Text = group + " (the mod's)";
                }
                list.Items.Add(item);
            }
            // A group the block names that nobody has: shown, so it can be unticked.
            foreach (string group in current)
            {
                if (shown.Contains(group)) continue;
                ListViewItem item = new ListViewItem(new[] { "Group " + group, group, "Does not exist: the game skips it", "" });
                item.Tag = group;
                item.Checked = true;
                item.ForeColor = MainForm.BadText;
                list.Items.Add(item);
            }
            AddFill(list);

            details = new GroupDetails(Font, true, world.Mod != null);
            details.Margin = new Padding(0, Em(0.4), 0, 0);
            AddFill(details);
            list.SelectedIndexChanged += delegate
            {
                // Between two lines the list has none selected for a moment: keep what is shown.
                if (list.SelectedItems.Count > 0) details.Show(world, (string)list.SelectedItems[0].Tag);
            };

            Button cancel = AddButton("Cancel", null);
            cancel.DialogResult = DialogResult.Cancel;
            Button ok = AddButton("OK", delegate
            {
                Picked.Clear();
                foreach (ListViewItem item in list.Items) if (item.Checked) Picked.Add((string)item.Tag);
                DialogResult = DialogResult.OK;
            });
            AcceptButton = ok;
            CancelButton = cancel;
            // Enter in the Find box is not "OK".
            details.FindBox.Enter += delegate { AcceptButton = null; };
            details.FindBox.Leave += delegate { AcceptButton = ok; };
            Shown += delegate
            {
                ListViewItem first = list.Items.Count > 0 ? list.Items[0] : null;
                foreach (ListViewItem item in list.Items)
                {
                    if (!item.Checked) continue;
                    first = item;
                    break;
                }
                if (first != null)
                {
                    first.Selected = true;
                    first.Focused = true;
                    first.EnsureVisible();
                }
                list.Focus();
            };
        }
    }

    /// <summary>"Add group...": a group of the mod's own, or a copy of one of the game's.</summary>
    sealed class AddGroupForm : DialogBase
    {
        readonly RadioButton own = new RadioButton(), copy = new RadioButton();
        readonly TextBox name = new TextBox();
        readonly ComboBox gameGroups = new ComboBox();
        readonly List<string> offered = new List<string>();
        readonly World world;

        /// <summary>The new group's name in the files.</summary>
        public string Subtype = "";
        /// <summary>The members to start with: the game's for a copy, none for a group of the mod's own.</summary>
        public List<BlockId> Members = new List<BlockId>();

        public AddGroupForm(World world, string proposedName) : base("Add group", 62, 26)
        {
            this.world = world;
            AddText("A research group is a list of blocks. Building any one of them unlocks every block that names the group "
                + "under \"Unlocked by building\".");

            own.Text = "A group of the mod's own";
            own.AutoSize = true;
            own.Checked = true;
            own.Margin = new Padding(0, Em(0.5), 0, 0);
            AddControl(own);
            Label a = AddText("For progression inside the mod: tick the mod's blocks into it, then have it unlock other blocks. "
                + "Name of the group, for the files only:");
            a.Margin = new Padding(Em(1.4), 0, 0, Em(0.3));
            name.Width = Em(26);
            name.Text = proposedName;
            name.Margin = new Padding(Em(1.4), 0, 0, Em(0.8));
            AddControl(name);

            copy.Text = "A copy of a group of the game";
            copy.AutoSize = true;
            copy.Margin = new Padding(0, Em(0.5), 0, 0);
            AddControl(copy);
            Label b = AddText("To tick the mod's blocks into it: building one of them then counts like building one of the game's. "
                + "The copy replaces the game's group, so it has to follow the game's updates. \"Check all mods\" looks after that.");
            b.Margin = new Padding(Em(1.4), 0, 0, Em(0.3));
            gameGroups.DropDownStyle = ComboBoxStyle.DropDownList;
            gameGroups.Width = Em(40);
            gameGroups.MaxDropDownItems = 26;
            gameGroups.Margin = new Padding(Em(1.4), 0, 0, Em(0.8));
            foreach (KeyValuePair<string, int> line in new World(world.Game, world.Research, null).Tree())
            {
                if (world.Mod.FindGroup(line.Key) != null) continue;
                offered.Add(line.Key);
                gameGroups.Items.Add(world.GroupLabel(line.Key));
            }
            if (gameGroups.Items.Count > 0) gameGroups.SelectedIndex = 0;
            else copy.Enabled = false;
            AddControl(gameGroups);
            AddFill(new Label());

            name.Enter += delegate { own.Checked = true; };
            gameGroups.Enter += delegate { copy.Checked = true; };
            // Two radio buttons in a table are not one group by themselves.
            own.CheckedChanged += delegate { if (own.Checked) copy.Checked = false; };
            copy.CheckedChanged += delegate { if (copy.Checked) own.Checked = false; };

            Button cancel = AddButton("Cancel", null);
            cancel.DialogResult = DialogResult.Cancel;
            Button ok = AddButton("Add group", delegate { Accept(); });
            AcceptButton = ok;
            CancelButton = cancel;
        }

        void Accept()
        {
            if (copy.Checked)
            {
                if (gameGroups.SelectedIndex < 0) return;
                Subtype = offered[gameGroups.SelectedIndex];
                Members = new List<BlockId>(world.Research.Groups[Subtype]);
                DialogResult = DialogResult.OK;
                return;
            }
            string wanted = name.Text.Trim();
            string problem = wanted.Length == 0 ? "Type a name for the group first. The name is for the files, players do not see it."
                : world.Research.Groups.ContainsKey(wanted) ? "The game has a group of this name. Pick another name, or take a copy of the game's group."
                : world.Mod.FindGroup(wanted) != null ? "The mod already has a group of this name."
                : null;
            if (problem != null)
            {
                MessageBox.Show(this, problem, MainForm.Title, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            Subtype = wanted;
            Members = new List<BlockId>();
            DialogResult = DialogResult.OK;
        }
    }

    /// <summary>"Check all mods": what was found, to tick and put right.</summary>
    sealed class CheckAllForm : DialogBase
    {
        readonly ListView list = new ListView();
        readonly List<ResearchFinding> findings;
        public readonly List<ResearchFinding> Picked = new List<ResearchFinding>();

        public CheckAllForm(List<ResearchFinding> findings, GameData game, GameResearch research) : base("Check all mods", 84, 30)
        {
            this.findings = findings;
            AddText("Blocks without progression: the game's blocks of their kind have to be unlocked, these do not. A tick gives each "
                + "what the game's blocks of its kind have. To choose yourself, or to keep a block always available, open the mod.\n"
                + "Groups that lack blocks: the mod's group replaces one of the game's and lacks some of its blocks, which is what a "
                + "game update leaves behind. A tick adds them.");

            list.View = View.Details;
            list.CheckBoxes = true;
            list.FullRowSelect = true;
            list.ShowItemToolTips = true;
            list.HeaderStyle = ColumnHeaderStyle.Nonclickable;
            list.Columns.Add("Mod");
            list.Columns.Add("Found");
            list.Columns.Add("Blocks");
            list.Resize += delegate { MainForm.FitColumns(list, 20, 30, 50); };
            foreach (ResearchFinding f in findings)
            {
                World world = new World(game, research, f.Mod);
                string what = f.Group == null
                    ? (f.Blocks.Count == 1 ? "1 block without progression" : f.Blocks.Count + " blocks without progression")
                    : "Group " + f.Group + " lacks " + (f.Blocks.Count == 1 ? "1 block" : f.Blocks.Count + " blocks") + " of the game's";
                ListViewItem item = new ListViewItem(new[] { f.Mod.Name, what, world.Names(f.Blocks, 8) });
                item.Checked = true;
                item.ToolTipText = world.Names(f.Blocks, 40);
                list.Items.Add(item);
            }
            AddFill(list);

            Button cancel = AddButton("Close", null);
            cancel.DialogResult = DialogResult.Cancel;
            Button ok = AddButton("Fix the ticked", delegate
            {
                Picked.Clear();
                for (int i = 0; i < list.Items.Count; i++) if (list.Items[i].Checked) Picked.Add(this.findings[i]);
                DialogResult = Picked.Count > 0 ? DialogResult.OK : DialogResult.Cancel;
            });
            AcceptButton = ok;
            CancelButton = cancel;
        }
    }

    /// <summary>Picks blocks to put into a research group: any block of the game or of the mod that is not on the list yet.</summary>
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

        public BlockPicker(GameData game, ModData mod, MemberSheet sheet) : base("Add block", 72, 34)
        {
            AddText("Type a part of a block's name or subtype. Blocks that are on the group's list already are not shown.");
            filter.Dock = DockStyle.Fill;
            filter.Margin = new Padding(0, 0, 0, Em(0.5));
            AddControl(filter);

            list.View = View.Details;
            list.FullRowSelect = true;
            list.HideSelection = false;
            list.MultiSelect = true;
            list.Columns.Add("Block");
            list.Columns.Add("Size");
            list.Columns.Add("Type / Subtype");
            list.Columns.Add("From");
            list.Resize += delegate { MainForm.FitColumns(list, 30, 8, 44, 18); };
            list.DoubleClick += delegate { Accept(); };
            AddFill(list);
            count = AddText("");
            count.ForeColor = MainForm.OffText;

            foreach (BlockInfo info in mod.Catalog.InOrder) Add(info, "This mod", mod.Catalog, game, sheet);
            foreach (BlockInfo info in game.Catalog.InOrder)
            {
                if (mod.Catalog.Has(info.Id)) continue;
                Add(info, info.Dlc.Length > 0 ? "Game, " + info.Dlc : "Game", mod.Catalog, game, sheet);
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

        void Add(BlockInfo info, string from, BlockCatalog modBlocks, GameData game, MemberSheet sheet)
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
                + "The folder of a single mod works too. Mods from the Workshop are shown and never changed: Steam writes over them.");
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
