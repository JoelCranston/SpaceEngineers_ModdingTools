using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using VariantGroupEditor.Core;

namespace VariantGroupEditor.Ui
{
    /// <summary>
    /// The window: mods and their groups on the left, the blocks of the picked group on the
    /// right. It only shows and asks: what a tick or a button means is GroupSheet's business,
    /// what is written is Saver's.
    /// </summary>
    sealed class MainForm : Form
    {
        static readonly Color NewBack = Color.FromArgb(255, 243, 196);
        static readonly Color NewText = Color.FromArgb(150, 80, 0);
        static readonly Color OffText = Color.FromArgb(130, 130, 130);
        static readonly Color BadText = Color.FromArgb(190, 30, 30);

        readonly StartOptions options;
        Settings settings;
        GameData game = new GameData();
        List<ModData> mods = new List<ModData>();

        TreeView tree;
        Panel emptyPage, modPage, groupPage;
        Label emptyText;
        Label groupTitle, groupInfo, groupAlert, groupKey, groupHint;
        Button deleteGroup;
        ListView list;
        Button addNew, leaveOut, moveTop, moveUp, moveDown, moveBottom, addOther, save, undo;
        Label modTitle, modInfo;
        ComboBox gameGroups;
        Button replaceGroup, ownGroup;
        TextBox ownName;
        ToolStripStatusLabel status;

        ModData currentMod;
        ModGroup current;
        GroupSheet sheet;
        bool filling;

        public MainForm(StartOptions options)
        {
            this.options = options;
            Text = "Variant Group Editor";
            Font = SystemFonts.MessageBoxFont;
            AutoScaleMode = AutoScaleMode.Font;
            StartPosition = FormStartPosition.CenterScreen;
            Rectangle screen = Screen.PrimaryScreen.WorkingArea;
            ClientSize = new Size(Math.Min(Em(86), screen.Width * 9 / 10), Math.Min(Em(46), screen.Height * 85 / 100));
            MinimumSize = new Size(Math.Min(Em(60), screen.Width / 2), Math.Min(Em(32), screen.Height / 2));
            Build();
            Shown += delegate { Start(); };
            FormClosing += delegate(object s, FormClosingEventArgs e) { if (!LeaveGroup()) e.Cancel = true; };
        }

        /// <summary>A length in units of the font's height, so the layout follows the screen's scaling.</summary>
        int Em(double n) { return (int)Math.Round(n * Font.Height); }

        // ---------------------------------------------------------------- building the window

        void Build()
        {
            ToolStrip bar = new ToolStrip();
            bar.GripStyle = ToolStripGripStyle.Hidden;
            bar.Padding = new Padding(Em(0.3));
            bar.Items.Add(BarButton("Check all mods", "Looks through every mod for groups that lack blocks of the game's group", delegate { CheckAll(); }));
            bar.Items.Add(new ToolStripSeparator());
            bar.Items.Add(BarButton("Scan again", "Reads the game's and the mods' files again", delegate { if (LeaveGroup()) Scan(); }));
            bar.Items.Add(BarButton("Mod folders...", "Which folders are looked through for mods", delegate { EditModFolders(); }));
            bar.Items.Add(BarButton("Game folder...", "Where the game's Content folder is", delegate { PickGameFolder(); }));
            bar.Items.Add(new ToolStripSeparator());
            bar.Items.Add(BarButton("Backups", "Opens the folder with the copies made before each save", delegate { OpenBackups(); }));

            StatusStrip statusBar = new StatusStrip();
            status = new ToolStripStatusLabel("");
            status.Spring = true;
            status.TextAlign = ContentAlignment.MiddleLeft;
            statusBar.Items.Add(status);

            SplitContainer split = new SplitContainer();
            split.Dock = DockStyle.Fill;
            split.FixedPanel = FixedPanel.Panel1;
            split.SplitterWidth = Em(0.4);

            tree = new TreeView();
            tree.Dock = DockStyle.Fill;
            tree.HideSelection = false;
            tree.ShowNodeToolTips = true;
            tree.BorderStyle = BorderStyle.None;
            tree.BeforeSelect += delegate(object s, TreeViewCancelEventArgs e) { if (!filling && !LeaveGroup()) e.Cancel = true; };
            tree.AfterSelect += delegate { if (!filling) ShowSelected(); };
            split.Panel1.Controls.Add(tree);

            emptyPage = BuildEmptyPage();
            modPage = BuildModPage();
            groupPage = BuildGroupPage();
            split.Panel2.Controls.Add(groupPage);
            split.Panel2.Controls.Add(modPage);
            split.Panel2.Controls.Add(emptyPage);

            Controls.Add(split);
            Controls.Add(statusBar);
            Controls.Add(bar);
            Load += delegate { split.SplitterDistance = Em(20); };
            ShowPage(emptyPage);
        }

        static ToolStripButton BarButton(string text, string tip, EventHandler click)
        {
            ToolStripButton b = new ToolStripButton(text);
            b.DisplayStyle = ToolStripItemDisplayStyle.Text;
            b.ToolTipText = tip;
            b.Click += click;
            return b;
        }

        Panel BuildEmptyPage()
        {
            Panel page = new Panel();
            page.Dock = DockStyle.Fill;
            page.Padding = new Padding(Em(1.5));
            emptyText = new Label();
            emptyText.Dock = DockStyle.Fill;
            emptyText.ForeColor = OffText;
            page.Controls.Add(emptyText);
            return page;
        }

        Panel BuildGroupPage()
        {
            TableLayoutPanel page = new TableLayoutPanel();
            page.Dock = DockStyle.Fill;
            page.ColumnCount = 1;
            page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            page.Padding = new Padding(Em(0.8), Em(0.6), Em(0.8), Em(0.4));

            // The group's name, and at its right the button that takes the group out of the mod.
            TableLayoutPanel head = new TableLayoutPanel();
            head.ColumnCount = 2;
            head.RowCount = 1;
            head.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            head.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            head.AutoSize = true;
            head.Dock = DockStyle.Fill;
            head.Margin = new Padding(0);
            groupTitle = new Label();
            groupTitle.AutoSize = true;
            groupTitle.Dock = DockStyle.Fill;
            groupTitle.Margin = new Padding(0, 0, 0, Em(0.3));
            groupTitle.Font = new Font(Font.FontFamily, Font.Size * 1.35f, FontStyle.Bold);
            head.Controls.Add(groupTitle, 0, 0);
            deleteGroup = PageButton(head, "Delete group...", delegate { DeleteGroup(); });
            deleteGroup.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            deleteGroup.Margin = new Padding(Em(0.5), 0, 0, Em(0.3));
            AddRow(page, head);

            groupInfo = PageLabel(page, false);
            groupAlert = PageLabel(page, false);
            groupAlert.ForeColor = NewText;
            groupAlert.Font = new Font(Font, FontStyle.Bold);

            list = new ListView();
            list.Dock = DockStyle.Fill;
            list.View = View.Details;
            list.CheckBoxes = true;
            list.FullRowSelect = true;
            list.HideSelection = false;
            list.MultiSelect = true;
            list.HeaderStyle = ColumnHeaderStyle.Nonclickable;
            list.Columns.Add("Block");
            list.Columns.Add("Size");
            list.Columns.Add("Type / Subtype");
            list.Columns.Add("From");
            list.Columns.Add("Note");
            list.Resize += delegate { FitColumns(list, 22, 7, 31, 15, 25); };
            list.Margin = new Padding(0, Em(0.5), 0, Em(0.3));
            list.ItemChecked += delegate(object s, ItemCheckedEventArgs e) { RowTicked(e.Item); };
            list.SelectedIndexChanged += delegate { if (!filling) UpdateButtons(); };
            list.AllowDrop = true;
            list.ItemDrag += delegate(object s, ItemDragEventArgs e) { StartDrag(e); };
            list.DragEnter += delegate(object s, DragEventArgs e) { DragOverList(e); };
            list.DragOver += delegate(object s, DragEventArgs e) { DragOverList(e); };
            list.DragLeave += delegate { DropLine(-1); };
            list.DragDrop += delegate(object s, DragEventArgs e) { DropOnList(e); };
            AddRow(page, list);

            groupKey = PageLabel(page, false);
            groupKey.Visible = false;

            groupHint = PageLabel(page, false);
            groupHint.ForeColor = OffText;
            groupHint.Text = "The game's block list (G) shows one block for the whole group, see the Note column; the others are reached "
                + "with the mouse wheel. It is the first block in the list that exists as a large and a small block, or the first block "
                + "when none does. Drag rows or use the Move buttons to change the order. Untick a block of the game to leave it out "
                + "on purpose: it is then no longer reported as new.";

            FlowLayoutPanel buttons = new FlowLayoutPanel();
            buttons.Dock = DockStyle.Fill;
            buttons.AutoSize = true;
            buttons.WrapContents = true;
            buttons.Margin = new Padding(0, Em(0.3), 0, 0);
            addNew = PageButton(buttons, "Add all new", delegate { sheet.AddAllNew(); ShowRows(null); });
            leaveOut = PageButton(buttons, "Leave out", delegate { LeaveOutSelected(); });
            moveTop = PageButton(buttons, "Move to top", delegate { MoveSelected(-2); });
            moveUp = PageButton(buttons, "Move up", delegate { MoveSelected(-1); });
            moveDown = PageButton(buttons, "Move down", delegate { MoveSelected(1); });
            moveBottom = PageButton(buttons, "Move to bottom", delegate { MoveSelected(2); });
            addOther = PageButton(buttons, "Add block...", delegate { AddOther(); });
            Label gap = new Label();
            gap.AutoSize = false;
            gap.Width = Em(1);
            gap.Height = 1;
            buttons.Controls.Add(gap);
            save = PageButton(buttons, "Save", delegate { SaveGroup(); });
            undo = PageButton(buttons, "Undo", delegate { ShowGroup(currentMod, current.Group.Subtype); });
            AddRow(page, buttons);

            page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            page.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            return page;
        }

        Panel BuildModPage()
        {
            TableLayoutPanel page = new TableLayoutPanel();
            page.Dock = DockStyle.Fill;
            page.ColumnCount = 1;
            page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            page.Padding = new Padding(Em(0.8), Em(0.6), Em(0.8), Em(0.4));

            modTitle = PageLabel(page, true);
            modInfo = PageLabel(page, false);

            Label a = PageLabel(page, false);
            a.Margin = new Padding(0, Em(1.5), 0, Em(0.3));
            a.Text = "Put this mod's blocks into a group of the game. The mod gets a copy of the game's group, "
                + "which then replaces the game's, and you tick the mod's blocks into it:";
            FlowLayoutPanel rowA = new FlowLayoutPanel();
            rowA.AutoSize = true;
            rowA.Dock = DockStyle.Fill;
            gameGroups = new ComboBox();
            gameGroups.DropDownStyle = ComboBoxStyle.DropDownList;
            gameGroups.Width = Em(28);
            gameGroups.MaxDropDownItems = 24;
            rowA.Controls.Add(gameGroups);
            replaceGroup = PageButton(rowA, "Copy this group into the mod", delegate { CopyGameGroup(); });
            AddRow(page, rowA);

            Label b = PageLabel(page, false);
            b.Margin = new Padding(0, Em(1.5), 0, Em(0.3));
            b.Text = "Or give the mod a group of its own. The game's updates cannot change it, but its blocks "
                + "do not share the mouse wheel with any of the game's. Name of the new group:";
            FlowLayoutPanel rowB = new FlowLayoutPanel();
            rowB.AutoSize = true;
            rowB.Dock = DockStyle.Fill;
            ownName = new TextBox();
            ownName.Width = Em(28);
            rowB.Controls.Add(ownName);
            ownGroup = PageButton(rowB, "Make this group", delegate { MakeOwnGroup(); });
            AddRow(page, rowB);

            for (int i = 0; i < 6; i++) page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            page.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            AddRow(page, new Label());
            return page;
        }

        /// <summary>Shares a list's width among its columns, in percent, so no column is off the edge.</summary>
        internal static void FitColumns(ListView view, params int[] percent)
        {
            int width = view.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 2;
            if (width < 100) return;
            for (int i = 0; i < percent.Length && i < view.Columns.Count; i++)
            {
                int w = width * percent[i] / 100;
                if (view.Columns[i].Width != w) view.Columns[i].Width = w;
            }
        }

        /// <summary>
        /// Puts a control into the next row of a page, by number. Without the number a table
        /// gives the row of a hidden control to the one after it, and every control below
        /// moves up into a row that was sized for another: the block list ended up in the
        /// small row of the "blocks are new" line when that line was hidden.
        /// </summary>
        internal static void AddRow(TableLayoutPanel page, Control control)
        {
            int row = page.Controls.Count;
            page.Controls.Add(control, 0, row);
            page.RowCount = row + 1;
        }

        Label PageLabel(TableLayoutPanel page, bool title)
        {
            Label label = new Label();
            label.AutoSize = true;
            label.Dock = DockStyle.Fill;
            label.Margin = new Padding(0, 0, 0, Em(0.3));
            if (title) label.Font = new Font(Font.FontFamily, Font.Size * 1.35f, FontStyle.Bold);
            AddRow(page, label);
            // A label in a table only wraps when it is told how wide it may get.
            page.SizeChanged += delegate
            {
                label.MaximumSize = new Size(Math.Max(Em(10), page.ClientSize.Width - page.Padding.Horizontal), 0);
            };
            return label;
        }

        Button PageButton(Control parent, string text, EventHandler click)
        {
            Button b = new Button();
            b.Text = text;
            b.AutoSize = true;
            b.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            b.Padding = new Padding(Em(0.3), Em(0.15), Em(0.3), Em(0.15));
            b.Margin = new Padding(0, 0, Em(0.4), Em(0.3));
            b.Click += click;
            parent.Controls.Add(b);
            return b;
        }

        void ShowPage(Control page)
        {
            emptyPage.Visible = page == emptyPage;
            modPage.Visible = page == modPage;
            groupPage.Visible = page == groupPage;
        }

        // ---------------------------------------------------------------- start and scan

        void Start()
        {
            settings = options.NoSettings ? new Settings() : Settings.Load();
            if (options.Game != null) settings.GameContent = NormalGameFolder(options.Game) ?? options.Game;
            if (options.Mods.Count > 0)
            {
                settings.ModFolders.Clear();
                foreach (string m in options.Mods) settings.AddModFolder(m);
            }
            if (!GameData.LooksLikeContent(settings.GameContent)) settings.GameContent = FindGame() ?? settings.GameContent;
            if (settings.ModFolders.Count == 0)
            {
                string local = Path.Combine(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SpaceEngineers"), "Mods");
                if (Directory.Exists(local)) settings.AddModFolder(local);
                // The program may have been put into the folder that holds the mods.
                try
                {
                    string here = Application.StartupPath;
                    if (!ModData.LooksLikeMod(here) && ModData.Scan(here).Count > 0) settings.AddModFolder(here);
                }
                catch (Exception) { }
            }
            if (options.Game == null && options.Mods.Count == 0) Remember();
            Scan();
            if (options.Select != null) SelectByName(options.Select);
            if (options.Check) CheckAll();
        }

        void Remember()
        {
            if (!options.NoSettings) settings.Save();
        }

        static string FindGame()
        {
            string steam = null, vdf = null;
            try
            {
                steam = Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
                if (steam != null)
                {
                    string file = Path.Combine(Path.Combine(steam, "steamapps"), "libraryfolders.vdf");
                    if (File.Exists(file)) vdf = File.ReadAllText(file);
                }
            }
            catch (Exception) { }
            foreach (string folder in SteamFinder.Candidates(steam, vdf))
            {
                try { if (GameData.LooksLikeContent(folder)) return folder; }
                catch (Exception) { }
            }
            return null;
        }

        /// <summary>Takes the Content folder, the game's folder above it or the Data folder below it.</summary>
        static string NormalGameFolder(string picked)
        {
            if (string.IsNullOrEmpty(picked)) return null;
            if (GameData.LooksLikeContent(picked)) return picked;
            string below = Folders.Sub(picked, "Content");
            if (below != null && GameData.LooksLikeContent(below)) return below;
            string above = Path.GetDirectoryName(picked.TrimEnd('\\', '/'));
            if (above != null && GameData.LooksLikeContent(above)) return above;
            return null;
        }

        void Scan()
        {
            Cursor = Cursors.WaitCursor;
            try
            {
                string keepMod = currentMod != null ? currentMod.Folder : null;
                string keepGroup = current != null ? current.Group.Subtype : null;

                game = GameData.LooksLikeContent(settings.GameContent) ? GameData.Load(settings.GameContent) : new GameData();
                mods = new List<ModData>();
                foreach (string folder in settings.ModFolders)
                {
                    foreach (ModData mod in ModData.Scan(folder))
                    {
                        bool have = false;
                        foreach (ModData m in mods) if (string.Equals(m.Folder, mod.Folder, StringComparison.OrdinalIgnoreCase)) have = true;
                        if (!have) mods.Add(mod);
                    }
                }

                gameGroups.Items.Clear();
                List<string> names = new List<string>();
                foreach (SbcGroup g in game.Groups) names.Add(GroupItem(g));
                names.Sort(StringComparer.OrdinalIgnoreCase);
                gameGroups.Items.AddRange(names.ToArray());

                currentMod = null;
                current = null;
                sheet = null;
                FillTree();
                if (keepMod == null || !Select(keepMod, keepGroup)) ShowSelected();
                Status(null);
            }
            finally
            {
                Cursor = Cursors.Default;
            }
        }

        string GroupItem(SbcGroup g)
        {
            string name = BlockCatalog.Text(g.DisplayName, null, game.Catalog);
            return string.IsNullOrEmpty(name) || name == g.DisplayName ? g.Subtype : name + "   (" + g.Subtype + ")";
        }

        void Status(string text)
        {
            if (text == null)
            {
                if (game.Groups.Count == 0) text = "The game's files were not found. Set the game folder to compare with the game's groups.";
                else text = "Game: " + game.Groups.Count + " groups, " + game.Catalog.Blocks.Count + " blocks, from " + game.ContentFolder
                          + "      Mods: " + mods.Count;
            }
            status.Text = text;
        }

        // ---------------------------------------------------------------- the tree

        void FillTree()
        {
            filling = true;
            tree.BeginUpdate();
            tree.Nodes.Clear();
            foreach (ModData mod in mods)
            {
                TreeNode node = new TreeNode();
                node.Tag = mod;
                node.ToolTipText = mod.Folder;
                tree.Nodes.Add(node);
                foreach (ModGroup mg in mod.Groups())
                {
                    TreeNode child = new TreeNode();
                    child.Tag = mg.Group.Subtype;
                    node.Nodes.Add(child);
                }
                NameNode(node);
                if (node.Nodes.Count > 0) node.Expand();
            }
            tree.EndUpdate();
            filling = false;
        }

        /// <summary>Sets a mod's line and its groups' lines: name, and how many blocks of the game are new.</summary>
        void NameNode(TreeNode node)
        {
            ModData mod = (ModData)node.Tag;
            int total = 0;
            foreach (TreeNode child in node.Nodes)
            {
                string subtype = (string)child.Tag;
                ModGroup mg = mod.Find(subtype);
                SbcGroup theirs = game.Find(subtype);
                int missing = mg != null && theirs != null ? GroupCompare.Missing(mg.Group.Blocks, theirs.Blocks, mg.Group.LeftOut).Count : 0;
                total += missing;
                child.Text = subtype + (missing > 0 ? "   (" + missing + " new)" : "");
                child.ForeColor = missing > 0 ? NewText : tree.ForeColor;
                child.ToolTipText = theirs != null ? "Replaces the game's group of this name" : "A group of the mod's own";
            }
            node.Text = mod.Name + (total > 0 ? "   (" + total + " new)" : "");
            node.ForeColor = total > 0 ? NewText : (node.Nodes.Count == 0 ? OffText : tree.ForeColor);
        }

        bool Select(string modFolder, string subtype)
        {
            foreach (TreeNode node in tree.Nodes)
            {
                ModData mod = (ModData)node.Tag;
                if (!string.Equals(mod.Folder, modFolder, StringComparison.OrdinalIgnoreCase)) continue;
                TreeNode pick = node;
                foreach (TreeNode child in node.Nodes)
                {
                    if ((string)child.Tag == subtype) pick = child;
                }
                filling = true;
                tree.SelectedNode = pick;
                filling = false;
                ShowSelected();
                return true;
            }
            return false;
        }

        void SelectByName(string modAndGroup)
        {
            string[] parts = modAndGroup.Split(new[] { '/' }, 2);
            foreach (ModData mod in mods)
            {
                if (string.Equals(mod.Name, parts[0], StringComparison.OrdinalIgnoreCase))
                {
                    Select(mod.Folder, parts.Length > 1 ? parts[1] : null);
                    return;
                }
            }
        }

        void ShowSelected()
        {
            TreeNode node = tree.SelectedNode;
            if (node == null)
            {
                currentMod = null;
                current = null;
                sheet = null;
                emptyText.Text = mods.Count == 0
                    ? "No mods found yet.\n\nUse \"Mod folders...\" to add a folder that holds your mods, or the folder of one mod."
                    : "Pick a mod or one of its groups on the left.\n\n\"Check all mods\" looks through all of them for groups "
                      + "that lack blocks of the game's group of the same name, which happens when a game update adds blocks.";
                ShowPage(emptyPage);
                return;
            }
            if (node.Tag is ModData) ShowMod((ModData)node.Tag);
            else ShowGroup((ModData)node.Parent.Tag, (string)node.Tag);
        }

        // ---------------------------------------------------------------- a mod's page

        void ShowMod(ModData mod)
        {
            currentMod = mod;
            current = null;
            sheet = null;
            modTitle.Text = mod.Name;
            int groups = mod.Groups().Count;
            string text = mod.Folder + "\n" + (groups == 0 ? "This mod has no block variant groups." : groups == 1 ? "One block variant group." : groups + " block variant groups.")
                + "  Own blocks: " + mod.Catalog.Blocks.Count + ".";
            foreach (string p in mod.Problems) text += "\n" + p;
            foreach (string p in mod.Catalog.Problems) text += "\n" + p;
            modInfo.Text = text;
            replaceGroup.Enabled = gameGroups.Items.Count > 0;
            ShowPage(modPage);
        }

        void CopyGameGroup()
        {
            string picked = gameGroups.SelectedItem as string;
            if (picked == null) { Tell("Pick a group of the game first."); return; }
            SbcGroup theirs = null;
            foreach (SbcGroup g in game.Groups) if (GroupItem(g) == picked) theirs = g;
            if (theirs == null) return;
            AddGroup(theirs.Subtype, theirs.Icon, theirs.DisplayName, theirs.Description, theirs.Blocks);
        }

        void MakeOwnGroup()
        {
            string name = ownName.Text.Trim();
            if (name.Length == 0) { Tell("Type a name for the group first. The name is for the files, players do not see it."); return; }
            if (game.Find(name) != null) { Tell("The game has a group of this name. Use the upper button to take that one over, or pick another name."); return; }
            AddGroup(name, null, null, null, null);
        }

        void AddGroup(string subtype, string icon, string name, string description, IList<BlockId> blocks)
        {
            ModData mod = currentMod;
            string problem = Saver.AddGroup(mod, subtype, icon, name, description, blocks, Settings.BackupFolder, DateTime.Now);
            if (problem != null) { Tell(problem); return; }
            mod.Reload();
            ownName.Text = "";
            FillTree();
            Select(mod.Folder, subtype);
            Status("Added " + subtype + " to " + mod.Name + ".");
        }

        /// <summary>Takes the shown group out of the mod's file, after asking.</summary>
        void DeleteGroup()
        {
            if (current == null || currentMod == null) return;
            ModData mod = currentMod;
            string subtype = current.Group.Subtype;
            string then = game.Find(subtype) != null
                ? "The game then uses its own group of this name again."
                : "Its blocks are then in no group of the mod.";
            string ask = "Delete the group " + subtype + " from " + mod.Name + "?\n\n" + then
                + "\n\nA copy of the file is saved first, see Backups.\n" + current.File.Path;
            if (MessageBox.Show(this, ask, "Variant Group Editor", MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                    MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            string problem = Saver.RemoveGroup(current, Settings.BackupFolder, DateTime.Now);
            if (problem != null) { Tell(problem); return; }
            // Nothing of the group is left to ask about when the tree moves on.
            current = null;
            sheet = null;
            Text = "Variant Group Editor";
            mod.Reload();
            FillTree();
            Select(mod.Folder, null);
            Status("Deleted " + subtype + " from " + mod.Name + ".");
        }

        // ---------------------------------------------------------------- a group's page

        void ShowGroup(ModData mod, string subtype)
        {
            currentMod = mod;
            current = mod.Find(subtype);
            if (current == null) { ShowMod(mod); return; }
            sheet = GroupSheet.Build(current.Group, game, mod);

            groupTitle.Text = mod.Name + "  /  " + subtype;
            SbcGroup theirs = game.Find(subtype);
            string text;
            if (theirs != null)
            {
                string name = BlockCatalog.Text(theirs.DisplayName, null, game.Catalog);
                text = "Replaces the game's group" + (name.Length > 0 && name != theirs.DisplayName ? " \"" + name + "\"" : "")
                     + ". The game takes the mod's list in place of its own, so a block of the game without a tick here drops out of the group.";
            }
            else if (game.Groups.Count == 0)
            {
                text = "The game's files were not found, so this group cannot be compared with the game's.";
            }
            else
            {
                text = "A group of the mod's own: the game has none of this name.";
            }
            groupInfo.Text = text + "\n" + current.File.Path;
            ShowPage(groupPage);
            list.Items.Clear();
            ShowRows(new List<int>());
        }

        /// <summary>
        /// Shows the sheet in the block list and selects the given rows (null: leave the
        /// selection alone). Rows are only made anew when their number changed, so a move
        /// does not make the list jump back to its top.
        /// </summary>
        void ShowRows(IList<int> select)
        {
            filling = true;
            list.BeginUpdate();
            if (list.Items.Count != sheet.Rows.Count)
            {
                list.Items.Clear();
                for (int i = 0; i < sheet.Rows.Count; i++)
                {
                    ListViewItem item = new ListViewItem(new[] { "", "", "", "", "" });
                    item.UseItemStyleForSubItems = true;
                    list.Items.Add(item);
                }
            }
            PaintRows();
            if (select != null)
            {
                for (int i = 0; i < list.Items.Count; i++)
                {
                    bool on = select.Contains(i);
                    if (list.Items[i].Selected != on) list.Items[i].Selected = on;
                }
                int first = -1, last = -1;
                foreach (int i in select)
                {
                    if (i < 0 || i >= list.Items.Count) continue;
                    if (first < 0 || i < first) first = i;
                    if (i > last) last = i;
                }
                if (first >= 0)
                {
                    list.Items[first].Focused = true;
                    list.EnsureVisible(last);
                    list.EnsureVisible(first);
                }
            }
            list.EndUpdate();
            filling = false;
            UpdateButtons();
        }

        List<int> Selected()
        {
            List<int> rows = new List<int>();
            foreach (int i in list.SelectedIndices) rows.Add(i);
            return rows;
        }

        /// <summary>Sets every row's texts, tick and colours from the sheet, without making rows.</summary>
        void PaintRows()
        {
            bool was = filling;
            filling = true;
            GameOrderResult inGame = sheet.InGame();
            int first = sheet.KeyRow();
            ShowKeyBlock(inGame);
            List<BlockId> twice = GroupCompare.Twice(sheet.Blocks());
            BlockCatalog modBlocks = currentMod.Catalog;
            for (int i = 0; i < sheet.Rows.Count; i++)
            {
                SheetRow row = sheet.Rows[i];
                ListViewItem item = list.Items[i];
                BlockInfo info = modBlocks.Get(row.Id) ?? game.Catalog.Get(row.Id);

                string name = BlockCatalog.NameOf(row.Id, modBlocks, game.Catalog);
                string from = row.Source == RowSource.Mod ? "This mod" : row.Source == RowSource.Game ? "Game" : "Not found";
                if (row.Source == RowSource.Game && info != null && info.Dlc.Length > 0) from += ", " + info.Dlc;

                string note = "";
                if (row.State == RowState.New) note = "New in the game's group";
                else if (row.State == RowState.LeftOut) note = "Left out on purpose";
                else if (row.State == RowState.Off) note = row.Source == RowSource.Mod ? "In none of the mod's groups" : "Taken out";
                else
                {
                    if (i == first) note = "Shown in the block list (G)";
                    if (row.Source == RowSource.Unknown) note = Join(note, "No block of this name: the game skips it");
                    if (twice.Contains(row.Id)) note = Join(note, "Listed twice");
                    if (row.OtherGroup.Length > 0) note = Join(note, "Also in the game's " + row.OtherGroup);
                }

                if (item.Checked != row.Ticked) item.Checked = row.Ticked;
                item.SubItems[0].Text = name.Length > 0 ? name : "(no name)";
                item.SubItems[1].Text = info != null ? info.CubeSize : "";
                item.SubItems[2].Text = row.Id.ToString();
                item.SubItems[3].Text = from;
                item.SubItems[4].Text = note;
                item.BackColor = row.State == RowState.New ? NewBack : list.BackColor;
                item.ForeColor = row.State == RowState.New ? NewText
                    : !row.Ticked ? OffText
                    : row.Source == RowSource.Unknown ? BadText
                    : list.ForeColor;
            }
            filling = was;
        }

        /// <summary>
        /// Says so when the game does not show the block at the top of the list for the group:
        /// it puts the first block that exists in both sizes in front.
        /// </summary>
        void ShowKeyBlock(GameOrderResult inGame)
        {
            bool tell = inGame.HasKey && inGame.Moved;
            if (tell)
            {
                groupKey.Text = "In the game " + Named(inGame.Key) + " is the block shown in the block list (G), not " + Named(inGame.First)
                    + " from the top of this list. The game puts the first block that exists as a large and a small block in front of "
                    + "the others, and " + Named(inGame.First) + " exists in one size only.";
            }
            if (groupKey.Visible != tell) groupKey.Visible = tell;
        }

        string Named(BlockId id)
        {
            string name = BlockCatalog.NameOf(id, currentMod.Catalog, game.Catalog);
            return name.Length > 0 ? "\"" + name + "\"" : id.ToString();
        }

        static string Join(string a, string b) { return a.Length == 0 ? b : a + "; " + b; }

        void RowTicked(ListViewItem item)
        {
            if (filling || sheet == null) return;
            sheet.SetTicked(item.Index, item.Checked);
            PaintRows();
            UpdateButtons();
        }

        void UpdateButtons()
        {
            if (sheet == null || current == null) return;
            int news = sheet.NewCount;
            groupAlert.Visible = news > 0;
            groupAlert.Text = news == 1 ? "1 block of the game's group is not in the mod's group."
                                        : news + " blocks of the game's group are not in the mod's group.";
            addNew.Enabled = news > 0;
            addNew.Text = news > 0 ? "Add all new (" + news + ")" : "Add all new";

            bool canLeave = false;
            foreach (int i in list.SelectedIndices) if (sheet.Rows[i].State == RowState.New) canLeave = true;
            leaveOut.Enabled = canLeave;
            List<int> picked = Selected();
            moveUp.Enabled = sheet.CanMoveBy(picked, -1);
            moveDown.Enabled = sheet.CanMoveBy(picked, 1);
            moveTop.Enabled = picked.Count > 0;
            moveBottom.Enabled = picked.Count > 0;

            bool changed = sheet.Changed(current.Group);
            save.Enabled = changed;
            undo.Enabled = changed;
            Text = "Variant Group Editor" + (changed ? " *" : "");
        }

        void LeaveOutSelected()
        {
            foreach (int i in list.SelectedIndices) sheet.LeaveOut(i);
            PaintRows();
            UpdateButtons();
        }

        /// <summary>Moves the selected rows: -1 one up, 1 one down, -2 to the top, 2 to the bottom.</summary>
        void MoveSelected(int step)
        {
            if (sheet == null) return;
            List<int> picked = Selected();
            if (picked.Count == 0) return;
            List<int> now = step == -2 ? sheet.MoveToTop(picked)
                          : step == 2 ? sheet.MoveToBottom(picked)
                          : sheet.MoveBy(picked, step);
            ShowRows(now);
            list.Focus();
        }

        /// <summary>
        /// Alt with the arrow keys moves the selected rows, Alt with Home and End takes them to the top and bottom.
        /// Read here and not in the list's KeyDown: the list keeps the arrow keys to itself.
        /// </summary>
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            int step = keyData == (Keys.Alt | Keys.Up) ? -1
                     : keyData == (Keys.Alt | Keys.Down) ? 1
                     : keyData == (Keys.Alt | Keys.Home) ? -2
                     : keyData == (Keys.Alt | Keys.End) ? 2 : 0;
            if (step != 0 && list != null && list.Focused && sheet != null)
            {
                MoveSelected(step);
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        // ---------------------------------------------------------------- dragging rows

        const string DragFormat = "VariantGroupEditor.Rows";
        int dropAt = -1;
        int lastScroll;

        void StartDrag(ItemDragEventArgs e)
        {
            if (e.Button != MouseButtons.Left || sheet == null || list.SelectedIndices.Count == 0) return;
            list.DoDragDrop(new DataObject(DragFormat, "rows"), DragDropEffects.Move);
            DropLine(-1);
        }

        void DragOverList(DragEventArgs e)
        {
            // Only rows of this list: a file dragged in from elsewhere is refused.
            if (sheet == null || !e.Data.GetDataPresent(DragFormat))
            {
                e.Effect = DragDropEffects.None;
                return;
            }
            e.Effect = DragDropEffects.Move;
            Point p = list.PointToClient(new Point(e.X, e.Y));
            ScrollWhileDragging(p);
            DropLine(DropIndex(p));
        }

        void DropOnList(DragEventArgs e)
        {
            DropLine(-1);
            if (sheet == null || !e.Data.GetDataPresent(DragFormat)) return;
            int at = DropIndex(list.PointToClient(new Point(e.X, e.Y)));
            ShowRows(sheet.MoveTo(Selected(), at));
            list.Focus();
        }

        /// <summary>The row in front of which a drop at this point lands: the upper half of a row means before it, the lower half after it.</summary>
        int DropIndex(Point p)
        {
            int n = list.Items.Count;
            if (n == 0) return 0;
            int first = list.TopItem != null ? list.TopItem.Index : 0;
            for (int i = first; i < n; i++)
            {
                Rectangle r = list.GetItemRect(i);
                if (p.Y < r.Top + r.Height / 2) return i;
                if (r.Top > list.ClientSize.Height) return i;
            }
            return n;
        }

        Rectangle LineRect(int at)
        {
            int n = list.Items.Count;
            if (n == 0) return Rectangle.Empty;
            int y = at < n ? list.GetItemRect(at).Top : list.GetItemRect(n - 1).Bottom;
            return new Rectangle(0, y - 1, list.ClientSize.Width, 3);
        }

        /// <summary>Draws the line that shows where a drop would land, and takes the last one away. -1: no line.</summary>
        void DropLine(int at)
        {
            if (at == dropAt) return;
            if (dropAt >= 0)
            {
                list.Invalidate(LineRect(dropAt));
                list.Update();
            }
            dropAt = at;
            if (at < 0) return;
            using (Graphics g = list.CreateGraphics())
            using (Brush brush = new SolidBrush(SystemColors.Highlight))
            {
                g.FillRectangle(brush, LineRect(at));
            }
        }

        /// <summary>Scrolls the list by a row while the pointer is held at its upper or lower edge.</summary>
        void ScrollWhileDragging(Point p)
        {
            int n = list.Items.Count;
            if (n == 0 || list.TopItem == null) return;
            int now = Environment.TickCount;
            if (unchecked(now - lastScroll) < 70) return;
            int top = list.TopItem.Index;
            Rectangle r = list.GetItemRect(top);
            int to = -1;
            if (p.Y < r.Top + r.Height / 2)
            {
                to = top - 1;
            }
            else if (p.Y > list.ClientSize.Height - r.Height)
            {
                int last = top;
                while (last + 1 < n && list.GetItemRect(last + 1).Bottom <= list.ClientSize.Height) last++;
                to = last + 1;
            }
            if (to < 0 || to >= n) return;
            lastScroll = now;
            DropLine(-1);
            list.EnsureVisible(to);
        }

        void AddOther()
        {
            using (BlockPicker picker = new BlockPicker(game, currentMod, sheet))
            {
                if (picker.ShowDialog(this) != DialogResult.OK) return;
                int last = -1;
                List<int> added = new List<int>();
                foreach (BlockId id in picker.Picked) last = sheet.Add(id, game, currentMod);
                // A later block may have pushed an earlier one down, so look the rows up again.
                for (int i = 0; i < sheet.Rows.Count; i++)
                {
                    if (picker.Picked.Contains(sheet.Rows[i].Id)) added.Add(i);
                }
                ShowRows(added);
            }
        }

        bool SaveGroup()
        {
            ModData mod = currentMod;
            string subtype = current.Group.Subtype;
            List<BlockId> blocks = sheet.Blocks();
            if (blocks.Count == 0)
            {
                if (MessageBox.Show(this, "No block is ticked. The game drops a group without blocks. Save it like this?", Text,
                        MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return false;
            }
            string problem = Saver.SetBlocks(current, blocks, sheet.LeftOut(), Settings.BackupFolder, DateTime.Now);
            if (problem != null) { Tell(problem); return false; }
            mod.Reload();
            foreach (TreeNode node in tree.Nodes) if (node.Tag == mod) NameNode(node);
            ShowGroup(mod, subtype);
            Status("Saved " + mod.Name + " / " + subtype + ". The file as it was is in the Backups folder. The game reads it when a world is loaded.");
            return true;
        }

        /// <summary>Asks about unsaved changes before another group is shown or the window closes. False: stay here.</summary>
        bool LeaveGroup()
        {
            if (sheet == null || current == null || !sheet.Changed(current.Group)) return true;
            DialogResult answer = MessageBox.Show(this,
                "Save the changes to " + currentMod.Name + " / " + current.Group.Subtype + "?", Text,
                MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            if (answer == DialogResult.Cancel) return false;
            if (answer == DialogResult.Yes) return SaveGroup();
            sheet = null;
            Text = "Variant Group Editor";
            return true;
        }

        void Tell(string text)
        {
            MessageBox.Show(this, text, "Variant Group Editor", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        // ---------------------------------------------------------------- the bar's buttons

        void CheckAll()
        {
            if (!LeaveGroup()) return;
            if (game.Groups.Count == 0) { Tell("The game's files were not found. Set the game folder first."); return; }
            Scan();
            List<Finding> findings = Checker.Findings(mods, game);
            if (findings.Count == 0)
            {
                Tell("Nothing to do: every group that replaces one of the game's has all of the game's blocks, or leaves them out on purpose.\n\n"
                    + "Looked through " + mods.Count + (mods.Count == 1 ? " mod." : " mods."));
                return;
            }
            using (CheckAllForm form = new CheckAllForm(findings, game))
            {
                if (form.ShowDialog(this) != DialogResult.OK) return;
                int done = 0;
                string problems = "";
                DateTime now = DateTime.Now;
                foreach (Finding f in form.Picked)
                {
                    SbcGroup theirs = game.Find(f.Target.Group.Subtype);
                    // Another group of the same file may have been saved a moment ago: read the file again.
                    f.Target.Mod.Reload();
                    ModGroup fresh = f.Target.Mod.Find(f.Target.Group.Subtype);
                    if (fresh == null || theirs == null) continue;
                    List<BlockId> merged = GroupCompare.Merge(fresh.Group.Blocks, theirs.Blocks, fresh.Group.LeftOut);
                    string problem = Saver.SetBlocks(fresh, merged, fresh.Group.LeftOut, Settings.BackupFolder, now);
                    if (problem == null) done++;
                    else problems += "\n\n" + f.Target.Mod.Name + " / " + f.Target.Group.Subtype + ": " + problem;
                }
                Scan();
                Tell((done == 1 ? "1 group was brought up to date." : done + " groups were brought up to date.")
                    + " The files as they were are in the Backups folder." + problems);
            }
        }

        void EditModFolders()
        {
            if (!LeaveGroup()) return;
            using (FoldersForm form = new FoldersForm(settings.ModFolders))
            {
                form.ShowDialog(this);
                settings.ModFolders.Clear();
                foreach (string folder in form.Folders) settings.AddModFolder(folder);
            }
            Remember();
            Scan();
        }

        void PickGameFolder()
        {
            if (!LeaveGroup()) return;
            using (FolderBrowserDialog dialog = new FolderBrowserDialog())
            {
                dialog.Description = "Pick the game's Content folder (...\\steamapps\\common\\SpaceEngineers\\Content)";
                dialog.ShowNewFolderButton = false;
                if (Directory.Exists(settings.GameContent)) dialog.SelectedPath = settings.GameContent;
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                string folder = NormalGameFolder(dialog.SelectedPath);
                if (folder == null)
                {
                    Tell("That folder does not hold the game's files: there is no Data\\BlockVariantGroups.sbc in it.");
                    return;
                }
                settings.GameContent = folder;
            }
            Remember();
            Scan();
        }

        void OpenBackups()
        {
            try
            {
                Directory.CreateDirectory(Settings.BackupFolder);
                Process.Start(Settings.BackupFolder);
            }
            catch (Exception e)
            {
                Tell("Could not open " + Settings.BackupFolder + "\n" + e.Message);
            }
        }
    }
}
