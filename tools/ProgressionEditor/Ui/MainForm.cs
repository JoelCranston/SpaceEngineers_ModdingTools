using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using ProgressionEditor.Core;
using VariantGroupEditor.Core;

namespace ProgressionEditor.Ui
{
    /// <summary>
    /// The window: mods and their research groups on the left, the blocks of the picked mod
    /// or group on the right. It looks and behaves like the Variant Group Editor's on
    /// purpose. It only shows and asks: what a tick or a button means is the sheets'
    /// business (ProgressionSheet, MemberSheet), what is written is ProgressionSaver's.
    /// </summary>
    sealed class MainForm : Form
    {
        internal const string Title = "Progression Editor";

        internal static readonly Color NewBack = Color.FromArgb(255, 243, 196);
        internal static readonly Color NewText = Color.FromArgb(150, 80, 0);
        internal static readonly Color OffText = Color.FromArgb(130, 130, 130);
        internal static readonly Color BadText = Color.FromArgb(190, 30, 30);

        readonly StartOptions options;
        EditorSettings settings;
        GameData game = new GameData();
        GameResearch research = new GameResearch();
        List<ModResearch> mods = new List<ModResearch>();

        TreeView tree;
        Panel emptyPage, modPage, groupPage, gamePage, gameGroupPage;
        Label emptyText;
        ToolStripStatusLabel status;

        // A mod's page: its blocks and what unlocks each.
        Label modTitle, modInfo, modAlert, modKind, modHint;
        Button addGroup;
        ListView blockList;
        Button useSuggestions, unlockedBy, alwaysAvailable, likeIt, saveBlocks, undoBlocks;

        // A research group's page: its members.
        Label groupTitle, groupInfo, groupAlert, groupHint;
        Button deleteGroup;
        ListView memberList;
        Button addNew, addOther, saveMembers, undoMembers;

        // The game's own progression, to look things up: all blocks, and one group.
        Label gameInfo, gameGroupTitle, gameGroupInfo;
        BlocksPanel gameBlocks;
        GroupDetails gameGroupDetails;

        /// <summary>What the tree's line for the game carries, and a line for one of the game's groups.</summary>
        static readonly object GameRoot = new object();
        sealed class GameGroup { public string Subtype; }

        readonly ToolTip kindTip = new ToolTip();

        ModResearch currentMod;
        ProgressionSheet sheet;
        string currentGroup;
        MemberSheet members;
        bool filling;

        public MainForm(StartOptions options)
        {
            this.options = options;
            Text = Title;
            Font = SystemFonts.MessageBoxFont;
            AutoScaleMode = AutoScaleMode.Font;
            StartPosition = FormStartPosition.CenterScreen;
            Rectangle screen = Screen.PrimaryScreen.WorkingArea;
            ClientSize = new Size(Math.Min(Em(96), screen.Width * 9 / 10), Math.Min(Em(48), screen.Height * 85 / 100));
            MinimumSize = new Size(Math.Min(Em(60), screen.Width / 2), Math.Min(Em(32), screen.Height / 2));
            Build();
            Shown += delegate { Start(); };
            FormClosing += delegate(object s, FormClosingEventArgs e) { if (!LeavePage()) e.Cancel = true; };
        }

        /// <summary>A length in units of the font's height, so the layout follows the screen's scaling.</summary>
        int Em(double n) { return (int)Math.Round(n * Font.Height); }

        // ---------------------------------------------------------------- building the window

        void Build()
        {
            ToolStrip bar = new ToolStrip();
            bar.GripStyle = ToolStripGripStyle.Hidden;
            bar.Padding = new Padding(Em(0.3));
            bar.Items.Add(BarButton("Check all mods", "Looks through every mod for blocks without progression and for research groups that lack blocks of the game's group", delegate { CheckAll(); }));
            bar.Items.Add(new ToolStripSeparator());
            bar.Items.Add(BarButton("Scan again", "Reads the game's and the mods' files again", delegate { if (LeavePage()) Scan(); }));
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
            tree.BeforeSelect += delegate(object s, TreeViewCancelEventArgs e) { if (!filling && !LeavePage()) e.Cancel = true; };
            tree.AfterSelect += delegate { if (!filling) ShowSelected(); };
            split.Panel1.Controls.Add(tree);

            emptyPage = BuildEmptyPage();
            modPage = BuildModPage();
            groupPage = BuildGroupPage();
            gamePage = BuildGamePage();
            gameGroupPage = BuildGameGroupPage();
            split.Panel2.Controls.Add(gameGroupPage);
            split.Panel2.Controls.Add(gamePage);
            split.Panel2.Controls.Add(groupPage);
            split.Panel2.Controls.Add(modPage);
            split.Panel2.Controls.Add(emptyPage);

            Controls.Add(split);
            Controls.Add(statusBar);
            Controls.Add(bar);
            Load += delegate { split.SplitterDistance = Em(22); };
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

        TableLayoutPanel NewPage()
        {
            TableLayoutPanel page = new TableLayoutPanel();
            page.Dock = DockStyle.Fill;
            page.ColumnCount = 1;
            page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            page.Padding = new Padding(Em(0.8), Em(0.6), Em(0.8), Em(0.4));
            return page;
        }

        /// <summary>A page's first row: its title, and at the right a button.</summary>
        Label PageHead(TableLayoutPanel page, string buttonText, EventHandler click, out Button button)
        {
            TableLayoutPanel head = new TableLayoutPanel();
            head.ColumnCount = 2;
            head.RowCount = 1;
            head.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            head.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            head.AutoSize = true;
            head.Dock = DockStyle.Fill;
            head.Margin = new Padding(0);
            Label title = new Label();
            title.AutoSize = true;
            title.Dock = DockStyle.Fill;
            title.Margin = new Padding(0, 0, 0, Em(0.3));
            title.Font = new Font(Font.FontFamily, Font.Size * 1.35f, FontStyle.Bold);
            head.Controls.Add(title, 0, 0);
            button = PageButton(head, buttonText, click);
            button.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            button.Margin = new Padding(Em(0.5), 0, 0, Em(0.3));
            AddRow(page, head);
            return title;
        }

        ListView PageList(TableLayoutPanel page, params string[] columns)
        {
            ListView list = new ListView();
            list.Dock = DockStyle.Fill;
            list.View = View.Details;
            list.CheckBoxes = true;
            list.FullRowSelect = true;
            list.HideSelection = false;
            list.MultiSelect = true;
            list.ShowItemToolTips = true;
            list.HeaderStyle = ColumnHeaderStyle.Nonclickable;
            foreach (string column in columns) list.Columns.Add(column);
            list.Margin = new Padding(0, Em(0.5), 0, Em(0.3));
            AddRow(page, list);
            return list;
        }

        FlowLayoutPanel PageButtons(TableLayoutPanel page)
        {
            FlowLayoutPanel buttons = new FlowLayoutPanel();
            buttons.Dock = DockStyle.Fill;
            buttons.AutoSize = true;
            buttons.WrapContents = true;
            buttons.Margin = new Padding(0, Em(0.3), 0, 0);
            AddRow(page, buttons);
            return buttons;
        }

        void Gap(FlowLayoutPanel buttons)
        {
            Label gap = new Label();
            gap.AutoSize = false;
            gap.Width = Em(1);
            gap.Height = 1;
            buttons.Controls.Add(gap);
        }

        static void PageRows(TableLayoutPanel page)
        {
            // Head, two or three lines of text, the list, a hint, the buttons.
            page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            page.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        }

        Panel BuildModPage()
        {
            TableLayoutPanel page = NewPage();
            modTitle = PageHead(page, "Add group...", delegate { AddGroup(); }, out addGroup);
            modInfo = PageLabel(page);
            modAlert = PageLabel(page);
            modAlert.ForeColor = NewText;
            modAlert.Font = new Font(Font, FontStyle.Bold);

            blockList = PageList(page, "Block", "Size", "Type / Subtype", "Unlocked by building", "Note");
            blockList.Resize += delegate { FitColumns(blockList, 19, 6, 20, 31, 24); };
            blockList.ItemCheck += delegate(object s, ItemCheckEventArgs e) { if (!filling && ReadOnly) e.NewValue = e.CurrentValue; };
            blockList.ItemChecked += delegate(object s, ItemCheckedEventArgs e) { BlockTicked(e.Item); };
            blockList.SelectedIndexChanged += delegate { if (!filling) UpdateBlockButtons(); };

            // What the game's blocks of the selected block's type have. Two lines high whatever it says, so the list keeps its height.
            modKind = new Label();
            modKind.AutoSize = false;
            modKind.AutoEllipsis = true;
            modKind.Dock = DockStyle.Fill;
            modKind.Height = Em(2.1);
            modKind.Margin = new Padding(0, 0, 0, Em(0.3));
            AddRow(page, modKind);
            kindTip.SetToolTip(modKind, "");

            modHint = PageLabel(page);
            modHint.ForeColor = OffText;
            modHint.Text = "A tick means the block has to be unlocked: in a survival world with progression switched on, a player can only "
                + "build it after building, by hand, one block of a group named under \"Unlocked by building\". Without a tick it is "
                + "always available. Marked rows have no progression although the game's blocks of their kind do: tick them to take "
                + "the suggestion, select rows and use \"Unlocked by...\" to choose yourself, or use \"Always available\" to leave a "
                + "block without on purpose, so it is not reported again.";

            FlowLayoutPanel buttons = PageButtons(page);
            useSuggestions = PageButton(buttons, "Use suggestions", delegate { ShowBlockRows(sheet.UseSuggestions()); });
            unlockedBy = PageButton(buttons, "Unlocked by...", delegate { PickGroups(SelectedRows(blockList)); });
            alwaysAvailable = PageButton(buttons, "Always available", delegate { MakeFree(); });
            likeIt = PageButton(buttons, "Game's blocks of this type...", delegate { ShowKind(); });
            Gap(buttons);
            saveBlocks = PageButton(buttons, "Save", delegate { SaveBlocks(); });
            undoBlocks = PageButton(buttons, "Undo", delegate { ShowMod(currentMod); });
            // Head, two or three lines of text, the list, the line on the game's blocks, a hint, the buttons.
            page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            page.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            return page;
        }

        Panel BuildGroupPage()
        {
            TableLayoutPanel page = NewPage();
            groupTitle = PageHead(page, "Delete group...", delegate { DeleteGroup(); }, out deleteGroup);
            groupInfo = PageLabel(page);
            groupAlert = PageLabel(page);
            groupAlert.ForeColor = NewText;
            groupAlert.Font = new Font(Font, FontStyle.Bold);

            memberList = PageList(page, "Block", "Size", "Type / Subtype", "From", "Note");
            memberList.Resize += delegate { FitColumns(memberList, 22, 7, 31, 15, 25); };
            memberList.ItemCheck += delegate(object s, ItemCheckEventArgs e) { if (!filling && ReadOnly) e.NewValue = e.CurrentValue; };
            memberList.ItemChecked += delegate(object s, ItemCheckedEventArgs e) { MemberTicked(e.Item); };

            groupHint = PageLabel(page);
            groupHint.ForeColor = OffText;
            groupHint.Text = "Building any one of the ticked blocks, by hand, unlocks every block that names this group. Tick the mod's "
                + "blocks that are to count. Untick a block of the game to leave it out on purpose: it is then no longer reported as new.";

            FlowLayoutPanel buttons = PageButtons(page);
            addNew = PageButton(buttons, "Add all new", delegate { members.AddAllNew(); ShowMemberRows(null); });
            addOther = PageButton(buttons, "Add block...", delegate { AddOther(); });
            Gap(buttons);
            saveMembers = PageButton(buttons, "Save", delegate { SaveMembers(); });
            undoMembers = PageButton(buttons, "Undo", delegate { ShowGroup(currentMod, currentGroup); });
            PageRows(page);
            return page;
        }

        Label PageTitle(TableLayoutPanel page)
        {
            Label title = new Label();
            title.AutoSize = true;
            title.Dock = DockStyle.Fill;
            title.Margin = new Padding(0, 0, 0, Em(0.3));
            title.Font = new Font(Font.FontFamily, Font.Size * 1.35f, FontStyle.Bold);
            AddRow(page, title);
            return title;
        }

        /// <summary>The game's line in the tree: every block of the game with what unlocks it and what it unlocks.</summary>
        Panel BuildGamePage()
        {
            TableLayoutPanel page = NewPage();
            PageTitle(page).Text = "The game's progression";
            gameInfo = PageLabel(page);
            gameBlocks = new BlocksPanel(Font);
            gameBlocks.Margin = new Padding(0, Em(0.3), 0, 0);
            AddRow(page, gameBlocks);
            page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            page.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            return page;
        }

        /// <summary>One of the game's groups: its blocks and the blocks it unlocks. Nothing to change.</summary>
        Panel BuildGameGroupPage()
        {
            TableLayoutPanel page = NewPage();
            gameGroupTitle = PageTitle(page);
            gameGroupInfo = PageLabel(page);
            gameGroupDetails = new GroupDetails(Font, false, false);
            gameGroupDetails.Margin = new Padding(0, Em(0.3), 0, 0);
            AddRow(page, gameGroupDetails);
            page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            page.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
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
        /// moves up into a row that was sized for another.
        /// </summary>
        internal static void AddRow(TableLayoutPanel page, Control control)
        {
            int row = page.Controls.Count;
            page.Controls.Add(control, 0, row);
            page.RowCount = row + 1;
        }

        Label PageLabel(TableLayoutPanel page)
        {
            Label label = new Label();
            label.AutoSize = true;
            label.Dock = DockStyle.Fill;
            label.Margin = new Padding(0, 0, 0, Em(0.3));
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
            gamePage.Visible = page == gamePage;
            gameGroupPage.Visible = page == gameGroupPage;
        }

        bool ReadOnly { get { return currentMod != null && currentMod.ReadOnly; } }

        // ---------------------------------------------------------------- start and scan

        void Start()
        {
            settings = options.NoSettings ? new EditorSettings() : EditorSettings.Load();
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
                string keepMod = currentMod != null ? currentMod.Mod.Folder : null;
                string keepGroup = currentGroup;
                object keepTag = tree.SelectedNode != null ? tree.SelectedNode.Tag : null;

                bool found = GameData.LooksLikeContent(settings.GameContent);
                game = found ? GameData.Load(settings.GameContent) : new GameData();
                research = found ? GameResearch.Load(settings.GameContent) : new GameResearch();
                mods = new List<ModResearch>();
                foreach (string folder in settings.ModFolders)
                {
                    foreach (ModData mod in ModData.Scan(folder))
                    {
                        bool have = false;
                        foreach (ModResearch m in mods) if (string.Equals(m.Mod.Folder, mod.Folder, StringComparison.OrdinalIgnoreCase)) have = true;
                        if (!have) mods.Add(ModResearch.Load(mod));
                    }
                }

                Forget();
                FillTree();
                bool shown = keepMod != null ? Select(keepMod, keepGroup)
                    : keepTag == GameRoot ? SelectGame(null)
                    : keepTag is GameGroup && SelectGame(((GameGroup)keepTag).Subtype);
                if (!shown) ShowSelected();
                Status(null);
            }
            finally
            {
                Cursor = Cursors.Default;
            }
        }

        /// <summary>Nothing is shown any more, so nothing is left to ask about.</summary>
        void Forget()
        {
            currentMod = null;
            currentGroup = null;
            sheet = null;
            members = null;
            Text = Title;
        }

        void Status(string text)
        {
            if (text == null)
            {
                if (research.Entries.Count == 0) text = "The game's files were not found. Set the game folder: what unlocks a block is taken from the game's own progression.";
                else text = "Game: " + research.Entries.Count + " blocks with progression in " + research.Groups.Count + " groups, "
                          + game.Catalog.Blocks.Count + " blocks, from " + game.ContentFolder + "      Mods: " + mods.Count;
            }
            status.Text = text;
        }

        // ---------------------------------------------------------------- the tree

        void FillTree()
        {
            filling = true;
            tree.BeginUpdate();
            tree.Nodes.Clear();
            foreach (ModResearch mod in mods)
            {
                TreeNode node = new TreeNode();
                node.Tag = mod;
                tree.Nodes.Add(node);
                NameNode(node);
                if (node.Nodes.Count > 0) node.Expand();
            }
            // Below the mods: the first line is what the tree selects by itself.
            if (research.Groups.Count > 0) tree.Nodes.Add(GameNode());
            tree.EndUpdate();
            filling = false;
        }

        /// <summary>
        /// The game's own progression, to look things up: a line for the game and below it
        /// the game's groups, each under the group that comes before it. It starts closed,
        /// so the mods stay in view.
        /// </summary>
        TreeNode GameNode()
        {
            World world = new World(game, research, null);
            TreeNode root = new TreeNode("The game's progression");
            root.Tag = GameRoot;
            root.ToolTipText = "Every block of the game with what unlocks it, and the game's groups. To look things up: nothing here can be changed.";
            List<TreeNode> at = new List<TreeNode>();
            foreach (KeyValuePair<string, int> line in world.Tree())
            {
                GameGroup tag = new GameGroup();
                tag.Subtype = line.Key;
                TreeNode node = new TreeNode("Group " + line.Key + "   " + world.GroupName(line.Key).Replace("Group " + line.Key, ""));
                node.Tag = tag;
                int unlocks = world.UnlockCount(line.Key);
                node.ToolTipText = world.Names(world.Members(line.Key) ?? new List<BlockId>(), 12)
                    + ". Unlocks " + (unlocks == 1 ? "1 block." : unlocks + " blocks.");
                int depth = Math.Min(line.Value, at.Count);
                (depth == 0 ? root : at[depth - 1]).Nodes.Add(node);
                if (at.Count > depth) at.RemoveRange(depth, at.Count - depth);
                at.Add(node);
            }
            return root;
        }

        /// <summary>
        /// Sets a mod's line and makes its groups' lines: the name, how many blocks have no
        /// progression where it is proposed, and how many blocks of the game are new to a group.
        /// </summary>
        void NameNode(TreeNode node)
        {
            ModResearch mod = (ModResearch)node.Tag;
            World world = new World(game, research, mod);
            bool open = node.Nodes.Count == 0 || node.IsExpanded;
            node.Nodes.Clear();
            int news = 0;
            foreach (ModGroupRef r in mod.Groups())
            {
                string subtype = r.Group.Subtype;
                bool theirs = research.Groups.ContainsKey(subtype);
                int missing = mod.ReadOnly ? 0 : ResearchChecker.Missing(r.Group, research).Count;
                news += missing;
                TreeNode child = new TreeNode();
                child.Tag = subtype;
                child.Text = "Group " + subtype + (missing > 0 ? "   (" + missing + " new)" : "") + "   " + world.GroupName(subtype).Replace("Group " + subtype, "");
                child.ForeColor = missing > 0 ? NewText : tree.ForeColor;
                child.ToolTipText = (theirs ? "Replaces the game's group of this name" : "A group of the mod's own")
                    + ". Unlocks " + world.UnlockCount(subtype) + " blocks.";
                node.Nodes.Add(child);
            }
            int without = mod.ReadOnly || research.Entries.Count == 0 ? 0 : ProgressionSheet.Build(mod, game, research).SuggestedCount;
            string count = without > 0 && news > 0 ? "   (" + without + " without, " + news + " new)"
                         : without > 0 ? "   (" + without + " without)"
                         : news > 0 ? "   (" + news + " new)" : "";
            node.Text = mod.Name + (mod.ReadOnly ? "   (Workshop)" : count);
            node.ForeColor = mod.ReadOnly ? OffText : without + news > 0 ? NewText : tree.ForeColor;
            node.ToolTipText = mod.Mod.Folder;
            if (open && node.Nodes.Count > 0) node.Expand();
        }

        TreeNode NodeOf(ModResearch mod)
        {
            foreach (TreeNode node in tree.Nodes) if (node.Tag == mod) return node;
            return null;
        }

        /// <summary>Makes a mod's lines in the tree again after a save, and selects the mod or one of its groups.</summary>
        void Renew(ModResearch mod, string subtype)
        {
            TreeNode node = NodeOf(mod);
            if (node == null) return;
            filling = true;
            NameNode(node);
            filling = false;
            Select(mod.Mod.Folder, subtype);
        }

        bool Select(string modFolder, string subtype)
        {
            foreach (TreeNode node in tree.Nodes)
            {
                ModResearch mod = node.Tag as ModResearch;
                if (mod == null || !string.Equals(mod.Mod.Folder, modFolder, StringComparison.OrdinalIgnoreCase)) continue;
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
            foreach (ModResearch mod in mods)
            {
                if (string.Equals(mod.Name, parts[0], StringComparison.OrdinalIgnoreCase))
                {
                    Select(mod.Mod.Folder, parts.Length > 1 ? parts[1] : null);
                    return;
                }
            }
            if (string.Equals(parts[0], "Game", StringComparison.OrdinalIgnoreCase)) SelectGame(parts.Length > 1 ? parts[1] : null);
        }

        /// <summary>Selects the game's line in the tree, or the line of one of its groups.</summary>
        bool SelectGame(string subtype)
        {
            foreach (TreeNode node in tree.Nodes)
            {
                if (node.Tag != GameRoot) continue;
                TreeNode pick = subtype == null ? node : FindGameGroup(node, subtype);
                if (pick == null) return false;
                filling = true;
                tree.SelectedNode = pick;
                pick.EnsureVisible();
                filling = false;
                ShowSelected();
                return true;
            }
            return false;
        }

        static TreeNode FindGameGroup(TreeNode below, string subtype)
        {
            foreach (TreeNode node in below.Nodes)
            {
                GameGroup tag = node.Tag as GameGroup;
                if (tag != null && tag.Subtype == subtype) return node;
                TreeNode deeper = FindGameGroup(node, subtype);
                if (deeper != null) return deeper;
            }
            return null;
        }

        void ShowSelected()
        {
            TreeNode node = tree.SelectedNode;
            if (node == null)
            {
                Forget();
                emptyText.Text = mods.Count == 0
                    ? "No mods found yet.\n\nUse \"Mod folders...\" to add a folder that holds your mods, or the folder of one mod."
                    : "Pick a mod on the left to see its blocks and what unlocks each of them.\n\n"
                      + "The game's progression (the Progression tab of the G screen, in survival worlds with progression switched on) "
                      + "keeps a block locked until the player has built certain other blocks. A mod's blocks are only part of it when "
                      + "the mod says so in its files, and many mods do not. This program writes those entries.\n\n"
                      + "\"Check all mods\" looks through all mods for blocks without progression where the game's blocks of their "
                      + "kind have it, and for research groups that lack blocks a game update added.\n\n"
                      + "\"The game's progression\", the last line on the left, is for looking things up: every block of the game with "
                      + "what unlocks it, and each of the game's groups with its blocks and the blocks it unlocks.";
                ShowPage(emptyPage);
                return;
            }
            if (node.Tag is ModResearch) ShowMod((ModResearch)node.Tag);
            else if (node.Tag == GameRoot) ShowGame();
            else if (node.Tag is GameGroup) ShowGameGroup(((GameGroup)node.Tag).Subtype);
            else ShowGroup((ModResearch)node.Parent.Tag, (string)node.Tag);
        }

        // ---------------------------------------------------------------- the game's pages

        void ShowGame()
        {
            Forget();
            World world = new World(game, research, null);
            int starts = 0;
            foreach (BlockInfo info in game.Catalog.InOrder) if (info.Public && research.IsStart(info.Id)) starts++;
            gameInfo.Text = game.ContentFolder + "\n"
                + research.Entries.Count + " blocks have to be unlocked, by " + research.Groups.Count + " groups. "
                + starts + " blocks are always available because the progression starts with them: each is in a group, so building it "
                + "unlocks others. The other blocks are always available and unlock nothing.\n"
                + "This is for looking things up, nothing here can be changed. The groups are below this line in the tree, each under "
                + "the group that comes before it.";
            ShowPage(gamePage);
            gameBlocks.Show(Browse.Blocks(world), "blocks of the game");
        }

        void ShowGameGroup(string subtype)
        {
            Forget();
            World world = new World(game, research, null);
            gameGroupTitle.Text = "Group " + subtype + " of the game";
            List<string> after = new List<string>(), before = new List<string>();
            foreach (string parent in world.Parents(subtype)) after.Add(world.GroupLabel(parent));
            foreach (string other in world.GroupList())
            {
                if (world.Parents(other).Contains(subtype)) before.Add("Group " + other);
            }
            gameGroupInfo.Text =
                (after.Count == 0 ? "The progression starts here: the blocks of this group are always available."
                                  : "Comes after " + string.Join(" and ", after.ToArray()) + ".")
                + (before.Count == 0 ? "" : "  Leads on to " + string.Join(", ", before.ToArray()) + ".")
                + "\nTo have a block of a mod unlocked by this group, tick the block on the mod's page and pick this group under "
                + "\"Unlocked by...\". To have a mod's block count like one of this group's, use \"Add group...\" on the mod's page.";
            ShowPage(gameGroupPage);
            gameGroupDetails.Show(world, subtype);
        }

        // ---------------------------------------------------------------- a mod's page

        void ShowMod(ModResearch mod)
        {
            currentMod = mod;
            currentGroup = null;
            members = null;
            sheet = ProgressionSheet.Build(mod, game, research);

            modTitle.Text = mod.Name;
            int own = mod.Mod.Catalog.Blocks.Count, locked = 0;
            foreach (BlockRow row in sheet.Rows) if (row.InMod && row.Ticked) locked++;
            string text = mod.Mod.Folder + "\n"
                + (own == 0 ? "This mod has no blocks of its own." : own == 1 ? "One block of its own." : own + " blocks of its own.")
                + (own > 0 ? "  " + (locked == 0 ? "None has to be unlocked." : locked == own ? "All have to be unlocked." : locked + " have to be unlocked.") : "");
            if (mod.ReadOnly) text += "\nThis mod comes from the Workshop. It is shown and not changed: Steam writes over its files. Copy the mod into your Mods folder to change it.";
            else if (research.Entries.Count == 0) text += "\nThe game's files were not found, so nothing can be proposed and the groups have no names. Set the game folder.";
            foreach (string p in mod.Problems) text += "\n" + p;
            foreach (string p in mod.Mod.Problems) text += "\n" + p;
            foreach (string p in mod.Mod.Catalog.Problems) text += "\n" + p;
            modInfo.Text = text;
            addGroup.Enabled = !mod.ReadOnly;
            ShowPage(modPage);
            blockList.Items.Clear();
            ShowBlockRows(new List<int>());
        }

        static List<int> SelectedRows(ListView list)
        {
            List<int> rows = new List<int>();
            foreach (int i in list.SelectedIndices) rows.Add(i);
            return rows;
        }

        /// <summary>
        /// Makes a list's rows when their number changed, has them painted and selects the
        /// given rows (null: leave the selection alone), so a click does not make the
        /// list jump back to its top.
        /// </summary>
        void ShowRows(ListView list, int count, IList<int> select, Action paint)
        {
            filling = true;
            list.BeginUpdate();
            if (list.Items.Count != count)
            {
                list.Items.Clear();
                for (int i = 0; i < count; i++)
                {
                    ListViewItem item = new ListViewItem(new[] { "", "", "", "", "" });
                    item.UseItemStyleForSubItems = true;
                    list.Items.Add(item);
                }
            }
            paint();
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
        }

        void ShowBlockRows(IList<int> select)
        {
            ShowRows(blockList, sheet.Rows.Count, select, PaintBlockRows);
            UpdateBlockButtons();
        }

        /// <summary>Sets every row's texts, tick and colours from the sheet, without making rows.</summary>
        void PaintBlockRows()
        {
            bool was = filling;
            filling = true;
            World world = sheet.World;
            for (int i = 0; i < sheet.Rows.Count; i++)
            {
                BlockRow row = sheet.Rows[i];
                ListViewItem item = blockList.Items[i];
                BlockInfo info = world.Info(row.Id);
                string name = world.NameOf(row.Id);
                BlockState state = row.State;
                string note = sheet.Note(row);
                bool bad = sheet.Problem(row) != null;
                bool elsewhere = !row.InMod && !row.InGame;

                if (item.Checked != row.Ticked) item.Checked = row.Ticked;
                item.SubItems[0].Text = name.Length > 0 ? name : elsewhere ? "(not in this mod)" : "(no name)";
                item.SubItems[1].Text = info != null ? info.CubeSize : "";
                item.SubItems[2].Text = row.Id.ToString();
                item.SubItems[3].Text = sheet.UnlockedBy(row);
                item.SubItems[4].Text = note;
                item.ToolTipText = note;
                item.BackColor = state == BlockState.Suggested ? NewBack : blockList.BackColor;
                item.ForeColor = state == BlockState.Suggested ? NewText
                    : bad ? BadText
                    : !row.Ticked || elsewhere ? OffText
                    : blockList.ForeColor;
            }
            filling = was;
        }

        void UpdateBlockButtons()
        {
            if (sheet == null || currentMod == null) return;
            bool can = !currentMod.ReadOnly;
            int open = can ? sheet.SuggestedCount : 0;
            modAlert.Visible = open > 0;
            modAlert.Text = open == 1 ? "1 block has no progression, and the game's blocks of its kind have to be unlocked."
                                      : open + " blocks have no progression, and the game's blocks of their kind have to be unlocked.";
            useSuggestions.Enabled = open > 0;
            useSuggestions.Text = open > 0 ? "Use suggestions (" + open + ")" : "Use suggestions";

            bool any = false, canFree = false;
            foreach (int i in blockList.SelectedIndices)
            {
                any = true;
                BlockState state = sheet.Rows[i].State;
                if (state == BlockState.Locked || state == BlockState.Suggested) canFree = true;
            }
            unlockedBy.Enabled = can && any;
            alwaysAvailable.Enabled = can && canFree;
            ShowKindLine();

            bool changed = sheet.Changed;
            saveBlocks.Enabled = can && changed;
            undoBlocks.Enabled = changed;
            Text = Title + (changed ? " *" : "");
        }

        /// <summary>The type of the selected rows, when they all have the same. Else null.</summary>
        string SelectedType()
        {
            string type = null;
            foreach (int i in blockList.SelectedIndices)
            {
                string t = sheet.Rows[i].Id.Type;
                if (type != null && type != t) return null;
                type = t;
            }
            return type;
        }

        /// <summary>The line below the list: what the game's blocks of the selected block's type have.</summary>
        void ShowKindLine()
        {
            string type = sheet == null || research.Entries.Count == 0 ? null : SelectedType();
            likeIt.Enabled = type != null;
            string text = type == null ? "" : Browse.KindText(sheet.World, type);
            if (modKind.Text == text) return;
            modKind.Text = text;
            kindTip.SetToolTip(modKind, text);
        }

        void ShowKind()
        {
            string type = sheet == null ? null : SelectedType();
            if (type == null) return;
            using (KindForm form = new KindForm(sheet.World, type)) form.ShowDialog(this);
        }

        void BlockTicked(ListViewItem item)
        {
            if (filling || sheet == null) return;
            int row = item.Index;
            if (!item.Checked) sheet.Untick(row);
            else if (!sheet.Tick(row))
            {
                // Nothing to go by for this block: ask.
                PickGroups(new List<int>(new[] { row }));
                return;
            }
            PaintBlockRows();
            UpdateBlockButtons();
        }

        /// <summary>Asks which groups unlock the given rows, starting from what the first of them has.</summary>
        void PickGroups(List<int> rows)
        {
            if (sheet == null || rows.Count == 0) return;
            if (ReadOnly) { PaintBlockRows(); return; }
            BlockRow first = sheet.Rows[rows[0]];
            string[] start = first.Ticked ? first.Groups : first.Suggestion.Has ? first.Suggestion.Groups : BlockRow.None;
            string forWhat = rows.Count == 1 ? Named(first.Id) : "the " + rows.Count + " selected blocks";
            using (GroupPicker picker = new GroupPicker(sheet.World, start, forWhat))
            {
                if (picker.ShowDialog(this) == DialogResult.OK) sheet.Set(rows, picker.Picked);
            }
            PaintBlockRows();
            UpdateBlockButtons();
        }

        void MakeFree()
        {
            foreach (int i in blockList.SelectedIndices) sheet.Untick(i);
            PaintBlockRows();
            UpdateBlockButtons();
        }

        string Named(BlockId id)
        {
            string name = new World(game, research, currentMod).NameOf(id);
            return name.Length > 0 ? "\"" + name + "\"" : id.ToString();
        }

        bool SaveBlocks()
        {
            ModResearch mod = currentMod;
            List<BlockChange> changes = sheet.Changes();
            int bad = 0;
            foreach (BlockRow row in sheet.Rows) if (row.Changed && sheet.Problem(row) != null) bad++;
            if (bad > 0)
            {
                string ask = (bad == 1 ? "One changed block names" : bad + " changed blocks name")
                    + " a group that does not work, see the red rows. Save like this?";
                if (MessageBox.Show(this, ask, Title, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return false;
            }
            string problem = ProgressionSaver.SaveBlocks(mod, changes, EditorSettings.BackupFolder, DateTime.Now);
            if (problem != null) { Tell(problem); return false; }
            mod.Reload();
            sheet = null;
            Renew(mod, null);
            Status("Saved " + (changes.Count == 1 ? "1 block" : changes.Count + " blocks") + " of " + mod.Name
                + ". The files as they were are in the Backups folder. The game reads them when a world is loaded.");
            return true;
        }

        void AddGroup()
        {
            if (currentMod == null || ReadOnly || !LeavePage()) return;
            ModResearch mod = currentMod;
            World world = new World(game, research, mod);
            using (AddGroupForm form = new AddGroupForm(world, FreeName(mod)))
            {
                if (form.ShowDialog(this) != DialogResult.OK) return;
                string problem = ProgressionSaver.AddGroup(mod, form.Subtype, form.Members, EditorSettings.BackupFolder, DateTime.Now);
                if (problem != null) { Tell(problem); return; }
                mod.Reload();
                sheet = null;
                Renew(mod, form.Subtype);
                Status("Added group " + form.Subtype + " to " + mod.Name + ".");
            }
        }

        /// <summary>A name for a new group that neither the game nor the mod has: the mod's name, then with a number.</summary>
        string FreeName(ModResearch mod)
        {
            string stem = "";
            foreach (char c in mod.Name) if (char.IsLetterOrDigit(c) || c == '_') stem += c;
            if (stem.Length == 0) stem = "Group";
            string name = stem;
            for (int n = 2; research.Groups.ContainsKey(name) || mod.FindGroup(name) != null; n++) name = stem + n;
            return name;
        }

        // ---------------------------------------------------------------- a group's page

        void ShowGroup(ModResearch mod, string subtype)
        {
            ModGroupRef target = subtype != null ? mod.FindGroup(subtype) : null;
            if (target == null) { ShowMod(mod); return; }
            currentMod = mod;
            currentGroup = subtype;
            sheet = null;
            members = MemberSheet.Build(target.Group, mod, game, research);
            World world = new World(game, research, mod);

            groupTitle.Text = mod.Name + "  /  Group " + subtype;
            string text;
            if (research.Groups.ContainsKey(subtype))
            {
                text = "Replaces the game's group " + subtype + ". The game takes the mod's list in place of its own, so a block of the "
                     + "game without a tick here no longer unlocks anything through this group.";
            }
            else if (research.Groups.Count == 0)
            {
                text = "The game's files were not found, so this group cannot be compared with the game's.";
            }
            else
            {
                text = "A group of the mod's own: the game has none of this name.";
            }
            List<BlockId> unlocked = world.Unlocked(subtype);
            text += unlocked.Count == 0
                ? "\nNo block names this group yet. On the mod's page, select blocks and use \"Unlocked by...\" to have it unlock them."
                : "\nUnlocks " + (unlocked.Count == 1 ? "1 block: " : unlocked.Count + " blocks: ") + world.Names(unlocked, 8) + ".";
            if (mod.ReadOnly) text += "\nThis mod comes from the Workshop. It is shown and not changed.";
            groupInfo.Text = text + "\n" + target.File.Path;
            deleteGroup.Enabled = !mod.ReadOnly;
            ShowPage(groupPage);
            memberList.Items.Clear();
            ShowMemberRows(new List<int>());
        }

        void ShowMemberRows(IList<int> select)
        {
            ShowRows(memberList, members.Rows.Count, select, PaintMemberRows);
            UpdateMemberButtons();
        }

        void PaintMemberRows()
        {
            bool was = filling;
            filling = true;
            BlockCatalog modBlocks = currentMod.Mod.Catalog;
            for (int i = 0; i < members.Rows.Count; i++)
            {
                MemberRow row = members.Rows[i];
                ListViewItem item = memberList.Items[i];
                BlockInfo info = modBlocks.Get(row.Id) ?? game.Catalog.Get(row.Id);
                string name = BlockCatalog.NameOf(row.Id, modBlocks, game.Catalog);
                bool unknown = !row.InMod && !row.InGame;
                string from = row.InMod ? "This mod" : row.InGame ? "Game" : "Not found";
                if (!row.InMod && row.InGame && info != null && info.Dlc.Length > 0) from += ", " + info.Dlc;

                string note = row.State == MemberState.New ? "New in the game's group"
                    : row.State == MemberState.LeftOut ? "Left out on purpose"
                    : row.State == MemberState.Off ? (row.InMod ? "In none of the mod's groups" : "Taken out")
                    : unknown ? "No block of this name: it unlocks nothing"
                    : info != null && !info.Public ? "Not public: players cannot build it"
                    : "";

                if (item.Checked != row.Ticked) item.Checked = row.Ticked;
                item.SubItems[0].Text = name.Length > 0 ? name : "(no name)";
                item.SubItems[1].Text = info != null ? info.CubeSize : "";
                item.SubItems[2].Text = row.Id.ToString();
                item.SubItems[3].Text = from;
                item.SubItems[4].Text = note;
                item.BackColor = row.State == MemberState.New ? NewBack : memberList.BackColor;
                item.ForeColor = row.State == MemberState.New ? NewText
                    : !row.Ticked ? OffText
                    : unknown ? BadText
                    : memberList.ForeColor;
            }
            filling = was;
        }

        ResearchGroup ShownGroup()
        {
            ModGroupRef target = currentMod != null && currentGroup != null ? currentMod.FindGroup(currentGroup) : null;
            return target != null ? target.Group : null;
        }

        void UpdateMemberButtons()
        {
            ResearchGroup group = ShownGroup();
            if (members == null || group == null) return;
            bool can = !currentMod.ReadOnly;
            int news = can ? members.NewCount : 0;
            groupAlert.Visible = news > 0;
            groupAlert.Text = news == 1 ? "1 block of the game's group is not in the mod's group."
                                        : news + " blocks of the game's group are not in the mod's group.";
            addNew.Enabled = news > 0;
            addNew.Text = news > 0 ? "Add all new (" + news + ")" : "Add all new";
            addOther.Enabled = can;

            bool changed = members.Changed(group);
            saveMembers.Enabled = can && changed;
            undoMembers.Enabled = changed;
            Text = Title + (changed ? " *" : "");
        }

        void MemberTicked(ListViewItem item)
        {
            if (filling || members == null) return;
            members.SetTicked(item.Index, item.Checked);
            PaintMemberRows();
            UpdateMemberButtons();
        }

        void AddOther()
        {
            using (BlockPicker picker = new BlockPicker(game, currentMod.Mod, members))
            {
                if (picker.ShowDialog(this) != DialogResult.OK) return;
                foreach (BlockId id in picker.Picked) members.Add(id);
                // A later block may have pushed an earlier one down, so look the rows up afterwards.
                List<int> added = new List<int>();
                for (int i = 0; i < members.Rows.Count; i++)
                {
                    if (picker.Picked.Contains(members.Rows[i].Id)) added.Add(i);
                }
                ShowMemberRows(added);
            }
        }

        bool SaveMembers()
        {
            ModResearch mod = currentMod;
            string subtype = currentGroup;
            List<BlockId> blocks = members.Members();
            if (blocks.Count == 0)
            {
                string ask = "No block is ticked. The game skips a group without blocks: a block that names no other group is then always available. Save it like this?";
                if (MessageBox.Show(this, ask, Title, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return false;
            }
            string problem = ProgressionSaver.SaveMembers(mod, subtype, blocks, members.LeftOut(), EditorSettings.BackupFolder, DateTime.Now);
            if (problem != null) { Tell(problem); return false; }
            mod.Reload();
            members = null;
            Renew(mod, subtype);
            Status("Saved " + mod.Name + " / group " + subtype + ". The file as it was is in the Backups folder. The game reads it when a world is loaded.");
            return true;
        }

        /// <summary>Takes the shown group out of the mod's file, after asking.</summary>
        void DeleteGroup()
        {
            ResearchGroup group = ShownGroup();
            if (group == null || ReadOnly) return;
            ModResearch mod = currentMod;
            string subtype = currentGroup;
            ModGroupRef target = mod.FindGroup(subtype);
            int named = 0;
            foreach (BlockId id in mod.EntryIds()) if (Array.IndexOf(mod.EntryOf(id), subtype) >= 0) named++;
            string then = research.Groups.ContainsKey(subtype)
                ? "The game then uses its own group of this name again."
                : named == 0 ? "No block of the mod names it."
                : (named == 1 ? "One block of the mod names" : named + " blocks of the mod name")
                    + " it as what unlocks them. The game skips a group that does not exist, so a block that names no other group is then always available.";
            string ask = "Delete group " + subtype + " from " + mod.Name + "?\n\n" + then
                + "\n\nA copy of the file is saved first, see Backups.\n" + target.File.Path;
            if (MessageBox.Show(this, ask, Title, MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                    MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            string problem = ProgressionSaver.RemoveGroup(mod, subtype, EditorSettings.BackupFolder, DateTime.Now);
            if (problem != null) { Tell(problem); return; }
            // Nothing of the group is left to ask about when the tree moves on.
            members = null;
            currentGroup = null;
            mod.Reload();
            Renew(mod, null);
            Status("Deleted group " + subtype + " from " + mod.Name + ".");
        }

        // ---------------------------------------------------------------- leaving a page

        /// <summary>Asks about unsaved changes before another page is shown or the window closes. False: stay here.</summary>
        bool LeavePage()
        {
            if (currentMod == null) return true;
            bool blocksChanged = sheet != null && sheet.Changed;
            ResearchGroup group = ShownGroup();
            bool membersChanged = members != null && group != null && members.Changed(group);
            if (!blocksChanged && !membersChanged) return true;
            string what = blocksChanged ? currentMod.Name : currentMod.Name + " / group " + currentGroup;
            DialogResult answer = MessageBox.Show(this, "Save the changes to " + what + "?", Title,
                MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            if (answer == DialogResult.Cancel) return false;
            if (answer == DialogResult.Yes) return blocksChanged ? SaveBlocks() : SaveMembers();
            sheet = null;
            members = null;
            Text = Title;
            return true;
        }

        void Tell(string text)
        {
            MessageBox.Show(this, text, Title, MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        // ---------------------------------------------------------------- the bar's buttons

        void CheckAll()
        {
            if (!LeavePage()) return;
            if (research.Entries.Count == 0) { Tell("The game's files were not found. Set the game folder first."); return; }
            Scan();
            List<ResearchFinding> findings = ResearchChecker.Findings(mods, game, research);
            int looked = 0;
            foreach (ModResearch mod in mods) if (!mod.ReadOnly) looked++;
            if (findings.Count == 0)
            {
                Tell("Nothing to do: every block has progression where the game's blocks of its kind have it, or is left without on "
                    + "purpose, and every research group that replaces one of the game's has all of its blocks.\n\n"
                    + "Looked through " + looked + (looked == 1 ? " mod." : " mods.")
                    + (looked < mods.Count ? " Mods from the Workshop are not looked at: they are not changed." : ""));
                return;
            }
            using (CheckAllForm form = new CheckAllForm(findings, game, research))
            {
                if (form.ShowDialog(this) != DialogResult.OK) return;
                int blocks = 0, groups = 0;
                string problems = "";
                DateTime now = DateTime.Now;
                foreach (ResearchFinding f in form.Picked)
                {
                    // Another finding of the same mod may have been saved a moment ago: read the files again.
                    ModResearch mod = f.Mod;
                    mod.Reload();
                    string problem;
                    if (f.Group == null)
                    {
                        ProgressionSheet fresh = ProgressionSheet.Build(mod, game, research);
                        int n = fresh.UseSuggestions().Count;
                        problem = ProgressionSaver.SaveBlocks(mod, fresh.Changes(), EditorSettings.BackupFolder, now);
                        if (problem == null) blocks += n;
                    }
                    else
                    {
                        ModGroupRef target = mod.FindGroup(f.Group);
                        if (target == null) continue;
                        MemberSheet fresh = MemberSheet.Build(target.Group, mod, game, research);
                        fresh.AddAllNew();
                        problem = ProgressionSaver.SaveMembers(mod, f.Group, fresh.Members(), fresh.LeftOut(), EditorSettings.BackupFolder, now);
                        if (problem == null) groups++;
                    }
                    if (problem != null) problems += "\n\n" + mod.Name + (f.Group != null ? " / group " + f.Group : "") + ": " + problem;
                }
                Scan();
                string done = "";
                if (blocks > 0) done += (blocks == 1 ? "1 block was" : blocks + " blocks were") + " given progression. ";
                if (groups > 0) done += (groups == 1 ? "1 group was" : groups + " groups were") + " brought up to date. ";
                if (done.Length == 0) done = "Nothing was changed. ";
                Tell(done + "The files as they were are in the Backups folder." + problems);
            }
        }

        void EditModFolders()
        {
            if (!LeavePage()) return;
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
            if (!LeavePage()) return;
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
                Directory.CreateDirectory(EditorSettings.BackupFolder);
                Process.Start(EditorSettings.BackupFolder);
            }
            catch (Exception e)
            {
                Tell("Could not open " + EditorSettings.BackupFolder + "\n" + e.Message);
            }
        }
    }
}
