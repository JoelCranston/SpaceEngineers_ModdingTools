using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using BlueprintClassEditor.Core;
using VariantGroupEditor.Core;

namespace BlueprintClassEditor.Ui
{
    /// <summary>
    /// The window: mods on the left, the blocks and item blueprints of the picked mod on the
    /// right, each with the blueprint classes it is in. It looks and behaves like the Variant
    /// Group Editor's and the Progression Editor's on purpose. It only shows and asks: what a
    /// tick or a button means is the sheet's business (ClassSheet), what is written is
    /// ClassSaver's.
    /// </summary>
    sealed class MainForm : Form
    {
        internal const string Title = "Blueprint Class Editor";

        internal static readonly Color NewBack = Color.FromArgb(255, 243, 196);
        internal static readonly Color NewText = Color.FromArgb(150, 80, 0);
        internal static readonly Color OffText = Color.FromArgb(130, 130, 130);
        internal static readonly Color BadText = Color.FromArgb(190, 30, 30);

        readonly StartOptions options;
        EditorSettings settings;
        GameData game = new GameData();
        GameClasses classes = new GameClasses();
        Suggester suggester;
        List<ModClasses> mods = new List<ModClasses>();

        TreeView tree;
        Panel emptyPage, modPage, gamePage, classPage;
        Label emptyText;
        ToolStripStatusLabel status;

        // A mod's page: its blocks and item blueprints, and the classes each is in.
        Label modTitle, modInfo, modAlert, modKind, modHint;
        PathBox modPath;
        Button filesButton;
        ListView rowList;
        Button useSuggestions, pickClasses, onPurpose, save, undo;

        // The game's own classes, to look things up: all of them, and what is in one.
        PathBox gamePath;
        Label gameInfo, classTitle, classInfo;
        ListView classList;
        MembersPanel classMembers;

        /// <summary>What the tree's line for the game carries, and a line for one of its classes.</summary>
        static readonly object GameRoot = new object();
        sealed class GameClass { public string Subtype; }

        readonly ToolTip kindTip = new ToolTip();

        ModClasses currentMod;
        ClassSheet sheet;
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
            bar.Items.Add(BarButton("Check all mods", "Looks through every mod for blocks and items that are in no blueprint class", delegate { CheckAll(); }));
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
            gamePage = BuildGamePage();
            classPage = BuildClassPage();
            split.Panel2.Controls.Add(classPage);
            split.Panel2.Controls.Add(gamePage);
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

        /// <summary>A folder's whole path in a row of its own, where it can be selected and copied.</summary>
        PathBox PagePath(TableLayoutPanel page)
        {
            PathBox box = new PathBox(Font.Height);
            AddRow(page, box);
            return box;
        }

        ListView PageList(TableLayoutPanel page, bool ticks, params string[] columns)
        {
            ListView list = new ListView();
            list.Dock = DockStyle.Fill;
            list.View = View.Details;
            list.CheckBoxes = ticks;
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

        Panel BuildModPage()
        {
            TableLayoutPanel page = NewPage();
            modTitle = PageHead(page, "Files...", delegate { ShowFiles(); }, out filesButton);
            modPath = PagePath(page);
            modInfo = PageLabel(page);
            modAlert = PageLabel(page);
            modAlert.ForeColor = NewText;
            modAlert.Font = new Font(Font, FontStyle.Bold);

            rowList = PageList(page, true, "Block or item", "Kind", "Type / Subtype", "Blueprint class", "Note");
            rowList.Resize += delegate { FitColumns(rowList, 21, 10, 24, 14, 31); };
            rowList.ItemCheck += delegate(object s, ItemCheckEventArgs e) { if (!filling && ReadOnly) e.NewValue = e.CurrentValue; };
            rowList.ItemChecked += delegate(object s, ItemCheckedEventArgs e) { RowTicked(e.Item); };
            rowList.SelectedIndexChanged += delegate { if (!filling) UpdateButtons(); };

            // What the selected rows' classes are. Two lines high whatever it says, so the list keeps its height.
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
            modHint.Text = "A tick means the block or item is in a blueprint class: the assembler, or whichever block offers that class, "
                + "lists it on the class's tab and can make it. Marked rows are in none although the game's blocks of their kind are: "
                + "tick them to take the suggestion, select rows and use \"Classes...\" to choose yourself, or use \"No class on "
                + "purpose\" to leave one without, so it is not reported again. Taking a tick off removes the mod's entry.";

            FlowLayoutPanel buttons = PageButtons(page);
            useSuggestions = PageButton(buttons, "Use suggestions", delegate { ShowSheetRows(sheet.UseSuggestions()); });
            pickClasses = PageButton(buttons, "Classes...", delegate { PickClasses(SelectedRows(rowList)); });
            onPurpose = PageButton(buttons, "No class on purpose", delegate { MakeWithout(); });
            Gap(buttons);
            save = PageButton(buttons, "Save", delegate { SaveSheet(); });
            undo = PageButton(buttons, "Undo", delegate { ShowMod(currentMod); });
            // Head, the folder, two lines of text, the list, the line on the classes, a hint, the buttons.
            page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            page.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            return page;
        }

        /// <summary>The game's line in the tree: every blueprint class with its tab and the blocks that offer it.</summary>
        Panel BuildGamePage()
        {
            TableLayoutPanel page = NewPage();
            PageTitle(page).Text = "The game's blueprint classes";
            gamePath = PagePath(page);
            gameInfo = PageLabel(page);
            classList = PageList(page, false, "Class", "Tab", "Offered by", "Blocks", "Items");
            classList.MultiSelect = false;
            classList.Resize += delegate { FitColumns(classList, 20, 16, 46, 9, 9); };
            classList.ItemActivate += delegate
            {
                if (classList.SelectedItems.Count > 0) SelectGame((string)classList.SelectedItems[0].Tag);
            };
            page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            page.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            return page;
        }

        /// <summary>One of the game's classes: what is in it. Nothing to change.</summary>
        Panel BuildClassPage()
        {
            TableLayoutPanel page = NewPage();
            classTitle = PageTitle(page);
            classInfo = PageLabel(page);
            classMembers = new MembersPanel(Font);
            classMembers.Margin = new Padding(0, Em(0.3), 0, 0);
            AddRow(page, classMembers);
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
            gamePage.Visible = page == gamePage;
            classPage.Visible = page == classPage;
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
                object keepTag = tree.SelectedNode != null ? tree.SelectedNode.Tag : null;

                bool found = GameData.LooksLikeContent(settings.GameContent);
                game = found ? GameData.Load(settings.GameContent) : new GameData();
                classes = found ? GameClasses.Load(settings.GameContent) : new GameClasses();
                suggester = new Suggester(game, classes);
                mods = new List<ModClasses>();
                foreach (string folder in settings.ModFolders)
                {
                    foreach (ModData mod in ModData.Scan(folder))
                    {
                        bool have = false;
                        foreach (ModClasses m in mods) if (string.Equals(m.Mod.Folder, mod.Folder, StringComparison.OrdinalIgnoreCase)) have = true;
                        if (!have) mods.Add(ModClasses.Load(mod));
                    }
                }

                Forget();
                FillTree();
                bool shown = keepMod != null ? Select(keepMod)
                    : keepTag == GameRoot ? SelectGame(null)
                    : keepTag is GameClass && SelectGame(((GameClass)keepTag).Subtype);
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
            sheet = null;
            Text = Title;
        }

        void Status(string text)
        {
            if (text == null)
            {
                if (!classes.Found) text = "The game's files were not found. Set the game folder: the class for a block is taken from the game's own entries.";
                else text = "Game: " + classes.Classes.Count + " blueprint classes with " + classes.EntryCount + " entries, "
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
            foreach (ModClasses mod in mods)
            {
                TreeNode node = new TreeNode();
                node.Tag = mod;
                tree.Nodes.Add(node);
                NameNode(node);
            }
            // Below the mods: the first line is what the tree selects by itself.
            if (classes.Found) tree.Nodes.Add(GameNode());
            tree.EndUpdate();
            filling = false;
        }

        /// <summary>The game's own classes, to look things up. The line starts closed, so the mods stay in view.</summary>
        TreeNode GameNode()
        {
            World world = new World(game, classes, null);
            TreeNode root = new TreeNode("The game's blueprint classes");
            root.Tag = GameRoot;
            root.ToolTipText = "Every blueprint class of the game with its tab, the blocks that offer it and what is in it. To look things up: nothing here can be changed.";
            foreach (ClassLine line in Browse.Classes(world))
            {
                GameClass tag = new GameClass();
                tag.Subtype = line.Subtype;
                TreeNode node = new TreeNode(line.Subtype + (line.Tab.Length > 0 ? "   " + line.Tab : ""));
                node.Tag = tag;
                node.ToolTipText = world.ClassLabel(line.Subtype);
                if (line.UsedBy.Length == 0) node.ForeColor = OffText;
                root.Nodes.Add(node);
            }
            return root;
        }

        /// <summary>Sets a mod's line: the name and how many of its blocks and items are in no class.</summary>
        void NameNode(TreeNode node)
        {
            ModClasses mod = (ModClasses)node.Tag;
            int without = mod.ReadOnly || !classes.Found ? 0 : ClassSheet.Build(mod, game, classes, suggester).MissingCount;
            node.Text = mod.Name + (mod.ReadOnly ? "   (Workshop)" : without > 0 ? "   (" + without + " without)" : "");
            node.ForeColor = mod.ReadOnly ? OffText : without > 0 ? NewText : tree.ForeColor;
            node.ToolTipText = mod.Mod.Folder;
        }

        TreeNode NodeOf(ModClasses mod)
        {
            foreach (TreeNode node in tree.Nodes) if (node.Tag == mod) return node;
            return null;
        }

        /// <summary>Makes a mod's line in the tree again after a save, and shows the mod.</summary>
        void Renew(ModClasses mod)
        {
            TreeNode node = NodeOf(mod);
            if (node == null) return;
            filling = true;
            NameNode(node);
            filling = false;
            Select(mod.Mod.Folder);
        }

        bool Select(string modFolder)
        {
            foreach (TreeNode node in tree.Nodes)
            {
                ModClasses mod = node.Tag as ModClasses;
                if (mod == null || !string.Equals(mod.Mod.Folder, modFolder, StringComparison.OrdinalIgnoreCase)) continue;
                filling = true;
                tree.SelectedNode = node;
                filling = false;
                ShowSelected();
                return true;
            }
            return false;
        }

        void SelectByName(string name)
        {
            string[] parts = name.Split(new[] { '/' }, 2);
            foreach (ModClasses mod in mods)
            {
                if (string.Equals(mod.Name, parts[0], StringComparison.OrdinalIgnoreCase))
                {
                    Select(mod.Mod.Folder);
                    return;
                }
            }
            if (string.Equals(parts[0], "Game", StringComparison.OrdinalIgnoreCase)) SelectGame(parts.Length > 1 ? parts[1] : null);
        }

        /// <summary>Selects the game's line in the tree, or the line of one of its classes.</summary>
        bool SelectGame(string subtype)
        {
            foreach (TreeNode node in tree.Nodes)
            {
                if (node.Tag != GameRoot) continue;
                TreeNode pick = node;
                if (subtype != null)
                {
                    pick = null;
                    foreach (TreeNode child in node.Nodes)
                    {
                        if (((GameClass)child.Tag).Subtype == subtype) pick = child;
                    }
                    if (pick == null) return false;
                }
                if (!filling && !LeavePage()) return true;
                filling = true;
                tree.SelectedNode = pick;
                pick.EnsureVisible();
                filling = false;
                ShowSelected();
                return true;
            }
            return false;
        }

        void ShowSelected()
        {
            TreeNode node = tree.SelectedNode;
            if (node == null)
            {
                Forget();
                emptyText.Text = mods.Count == 0
                    ? "No mods found yet.\n\nUse \"Mod folders...\" to add a folder that holds your mods, or the folder of one mod."
                    : "Pick a mod on the left to see its blocks and the blueprint class each is in.\n\n"
                      + "An assembler lists what it can make on tabs, and each tab is a blueprint class: Large Blocks, Small Blocks, "
                      + "Components and so on. The game makes a blueprint for every block by itself, but a block is only on a tab "
                      + "when an entry in the game's or a mod's files puts its blueprint into a class. Many mods leave those "
                      + "entries out, and their blocks can then not be queued in an assembler. This program writes them.\n\n"
                      + "\"Check all mods\" looks through all mods for blocks and items without an entry.\n\n"
                      + "\"The game's blueprint classes\", the last line on the left, is for looking things up: every class with "
                      + "its tab, the blocks that offer it and what the game has in it.";
                ShowPage(emptyPage);
                return;
            }
            if (node.Tag is ModClasses) ShowMod((ModClasses)node.Tag);
            else if (node.Tag == GameRoot) ShowGame();
            else if (node.Tag is GameClass) ShowClass(((GameClass)node.Tag).Subtype);
        }

        // ---------------------------------------------------------------- the game's pages

        void ShowGame()
        {
            Forget();
            World world = new World(game, classes, null);
            gamePath.Text = game.ContentFolder;
            gameInfo.Text = classes.Classes.Count + " blueprint classes with " + classes.EntryCount + " entries. A block that makes "
                + "things names the classes it offers and shows a tab for each. The game puts every block of its own into Large "
                + "Blocks or Small Blocks by the block's size, and items into the classes of the blocks that can make them.\n"
                + "This is for looking things up, nothing here can be changed. Open a line (double click, or the lines below this "
                + "one in the tree) to see what is in a class.";
            classList.BeginUpdate();
            classList.Items.Clear();
            foreach (ClassLine line in Browse.Classes(world))
            {
                ListViewItem item = new ListViewItem(new[]
                {
                    line.Subtype,
                    line.Tab,
                    line.UsedBy.Length > 0 ? line.UsedBy : "No block: it is on no tab",
                    line.Blocks > 0 ? line.Blocks.ToString() : "",
                    line.Items > 0 ? line.Items.ToString() : ""
                });
                item.Tag = line.Subtype;
                item.ToolTipText = world.ClassLabel(line.Subtype);
                if (line.UsedBy.Length == 0) item.ForeColor = OffText;
                classList.Items.Add(item);
            }
            classList.EndUpdate();
            ShowPage(gamePage);
            FitColumns(classList, 20, 16, 46, 9, 9);
        }

        void ShowClass(string subtype)
        {
            Forget();
            World world = new World(game, classes, null);
            string tab = world.TabName(subtype);
            classTitle.Text = subtype + (tab.Length > 0 ? "   (" + tab + ")" : "");
            string users = world.UserNames(subtype, 12);
            classInfo.Text = (users.Length > 0 ? "Offered by " + users + "." : "No block of the game offers this class, so what is in it is on no tab.")
                + "\nTo put a block or an item of a mod into this class, select it on the mod's page and use \"Classes...\".";
            ShowPage(classPage);
            classMembers.Show(Browse.Members(world, subtype));
        }

        // ---------------------------------------------------------------- a mod's page

        void ShowMod(ModClasses mod)
        {
            currentMod = mod;
            sheet = ClassSheet.Build(mod, game, classes, suggester ?? new Suggester(game, classes));

            modTitle.Text = mod.Name;
            modPath.Text = mod.Mod.Folder;
            int blocks = 0, items = 0, inClass = 0, entries = 0;
            foreach (ClassRow row in sheet.Rows)
            {
                if (!row.InMod) continue;
                if (row.IsBlock) blocks++;
                else items++;
                if (row.Ticked) inClass++;
            }
            foreach (ClassDocument doc in mod.Files) entries += doc.Entries.Count;
            string text = (blocks == 0 ? "No blocks" : blocks == 1 ? "One block" : blocks + " blocks")
                + (items == 0 ? "" : items == 1 ? " and one item blueprint" : " and " + items + " item blueprints") + " of its own";
            if (blocks + items > 0) text += ", " + (inClass == 0 ? "none" : inClass == blocks + items ? "all" : inClass.ToString()) + " in a blueprint class";
            text += ".  " + (entries == 0 ? "The mod has no entries." : entries == 1 ? "The mod has 1 entry." : "The mod has " + entries + " entries.");
            if (mod.ReadOnly) text += "\nThis mod comes from the Workshop. It is shown and not changed: Steam writes over its files. Copy the mod into your Mods folder to change it.";
            else if (!classes.Found) text += "\nThe game's files were not found, so nothing can be proposed and the classes have no names. Set the game folder.";
            foreach (string p in mod.Problems) text += "\n" + p;
            foreach (string p in mod.Mod.Problems) text += "\n" + p;
            foreach (string p in mod.Mod.Catalog.Problems) text += "\n" + p;
            modInfo.Text = text;
            ShowPage(modPage);
            rowList.Items.Clear();
            ShowSheetRows(new List<int>());
        }

        static List<int> SelectedRows(ListView list)
        {
            List<int> rows = new List<int>();
            foreach (int i in list.SelectedIndices) rows.Add(i);
            return rows;
        }

        /// <summary>
        /// Makes the list's rows when their number changed, has them painted and selects the
        /// given rows (null: leave the selection alone), so a click does not make the
        /// list jump back to its top.
        /// </summary>
        void ShowSheetRows(IList<int> select)
        {
            ListView list = rowList;
            int count = sheet.Rows.Count;
            filling = true;
            list.BeginUpdate();
            if (list.Items.Count != count)
            {
                list.Items.Clear();
                ListViewItem[] items = new ListViewItem[count];
                for (int i = 0; i < count; i++)
                {
                    items[i] = new ListViewItem(new[] { "", "", "", "", "" });
                    items[i].UseItemStyleForSubItems = true;
                }
                list.Items.AddRange(items);
            }
            PaintRows();
            filling = true;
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

        /// <summary>Sets every row's texts, tick and colours from the sheet, without making rows.</summary>
        void PaintRows()
        {
            bool was = filling;
            filling = true;
            World world = sheet.World;
            for (int i = 0; i < sheet.Rows.Count; i++)
            {
                ClassRow row = sheet.Rows[i];
                ListViewItem item = rowList.Items[i];
                string name = world.NameOf(row.Key);
                ClassState state = row.State;
                string note = sheet.Note(row);
                bool bad = sheet.Problem(row) != null || (state == ClassState.Has && !row.Exists);
                bool off = state == ClassState.NotPublic || state == ClassState.OnPurpose || state == ClassState.Plain;

                if (item.Checked != row.Ticked) item.Checked = row.Ticked;
                item.SubItems[0].Text = name.Length > 0 ? name : !row.Exists ? "(nothing of this name)" : "(no name)";
                item.SubItems[1].Text = world.KindOf(row.Key);
                item.SubItems[2].Text = row.Key;
                item.SubItems[3].Text = sheet.ClassText(row);
                item.SubItems[4].Text = note;
                item.ToolTipText = note;
                item.BackColor = state == ClassState.Missing ? NewBack : rowList.BackColor;
                item.ForeColor = state == ClassState.Missing ? NewText
                    : bad ? BadText
                    : off ? OffText
                    : rowList.ForeColor;
            }
            filling = was;
        }

        void UpdateButtons()
        {
            if (sheet == null || currentMod == null) return;
            bool can = !currentMod.ReadOnly;
            int blocks = 0, items = 0;
            if (can)
            {
                foreach (ClassRow row in sheet.Rows)
                {
                    if (row.State != ClassState.Missing) continue;
                    if (row.IsBlock) blocks++;
                    else items++;
                }
            }
            int open = blocks + items;
            string what = (blocks == 1 ? "1 block" : blocks > 1 ? blocks + " blocks" : "")
                + (blocks > 0 && items > 0 ? " and " : "")
                + (items == 1 ? "1 item" : items > 1 ? items + " items" : "");
            modAlert.Visible = open > 0;
            modAlert.Text = open == 1 ? what + " is in no blueprint class, so no assembler lists it."
                                      : what + " are in no blueprint class, so no assembler lists them.";
            useSuggestions.Enabled = open > 0;
            useSuggestions.Text = open > 0 ? "Use suggestions (" + open + ")" : "Use suggestions";

            bool any = false, canDrop = false;
            foreach (int i in rowList.SelectedIndices)
            {
                any = true;
                ClassRow row = sheet.Rows[i];
                if (row.State == ClassState.Missing || row.Classes.Length > 0) canDrop = true;
            }
            pickClasses.Enabled = can && any;
            onPurpose.Enabled = can && canDrop;
            filesButton.Enabled = true;
            ShowKindLine();

            bool changed = sheet.Changed;
            save.Enabled = can && changed;
            undo.Enabled = changed;
            Text = Title + (changed ? " *" : "");
        }

        /// <summary>The line below the list: what is proposed for the selected row, and what the selected rows' classes are.</summary>
        void ShowKindLine()
        {
            string text = "";
            if (sheet != null && classes.Found)
            {
                List<int> rows = SelectedRows(rowList);
                List<string> named = new List<string>();
                foreach (int i in rows)
                {
                    ClassRow row = sheet.Rows[i];
                    string[] has = row.Classes.Length > 0 ? row.Classes : row.GameClasses.Length > 0 ? row.GameClasses : row.Suggestion.Classes;
                    foreach (string cls in has) if (!named.Contains(cls) && named.Count < 4) named.Add(cls);
                }
                if (rows.Count == 1)
                {
                    ClassRow row = sheet.Rows[rows[0]];
                    if (row.Classes.Length == 0 && row.GameClasses.Length == 0 && row.Suggestion.Has)
                        text = "Proposed: " + Suggester.Join(row.Suggestion.Classes) + ". " + row.Suggestion.Why + "  ";
                }
                text += Browse.Describe(sheet.World, named);
            }
            if (modKind.Text == text) return;
            modKind.Text = text;
            kindTip.SetToolTip(modKind, text);
        }

        void RowTicked(ListViewItem item)
        {
            if (filling || sheet == null) return;
            int row = item.Index;
            if (item.Checked)
            {
                if (!sheet.Tick(row))
                {
                    // Nothing to go by for this one: ask.
                    PickClasses(new List<int>(new[] { row }));
                    return;
                }
            }
            else if (sheet.CanUntick(row)) sheet.Untick(row);
            else if (sheet.Rows[row].Ticked) Status("This tick stands for the game's own entry, which stays. A mod's entry on top of it is not needed.");
            PaintRows();
            UpdateButtons();
        }

        /// <summary>Asks which classes the given rows are to be in, starting from what the first of them has.</summary>
        void PickClasses(List<int> rows)
        {
            if (sheet == null || rows.Count == 0) return;
            if (ReadOnly) { PaintRows(); return; }
            ClassRow first = sheet.Rows[rows[0]];
            string[] start = first.Classes.Length > 0 ? first.Classes : first.Suggestion.Classes;
            string forWhat = rows.Count == 1 ? Named(first.Key) : "the " + rows.Count + " selected rows";
            using (ClassPicker picker = new ClassPicker(sheet.World, start, rows.Count == 1 ? first.Suggestion : null, forWhat))
            {
                if (picker.ShowDialog(this) == DialogResult.OK) sheet.Set(rows, picker.Picked);
            }
            PaintRows();
            UpdateButtons();
        }

        void MakeWithout()
        {
            foreach (int i in rowList.SelectedIndices)
            {
                ClassRow row = sheet.Rows[i];
                if (row.State == ClassState.Missing || row.Classes.Length > 0) sheet.Untick(i);
            }
            PaintRows();
            UpdateButtons();
        }

        string Named(string key)
        {
            string name = sheet.World.NameOf(key);
            return name.Length > 0 ? "\"" + name + "\"" : key;
        }

        void ShowFiles()
        {
            if (currentMod == null) return;
            using (FilesForm form = new FilesForm(currentMod)) form.ShowDialog(this);
        }

        bool SaveSheet()
        {
            ModClasses mod = currentMod;
            List<KeyChange> changes = sheet.Changes();
            int bad = 0;
            foreach (ClassRow row in sheet.Rows) if (row.Changed && sheet.Problem(row) != null) bad++;
            if (bad > 0)
            {
                string ask = (bad == 1 ? "One changed row names" : bad + " changed rows name")
                    + " a class that does not exist, see the red rows. Save like this?";
                if (MessageBox.Show(this, ask, Title, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return false;
            }
            string problem = ClassSaver.Save(mod, changes, EditorSettings.BackupFolder, DateTime.Now);
            if (problem != null) { Tell(problem); return false; }
            mod.Reload();
            sheet = null;
            Renew(mod);
            Status("Saved " + (changes.Count == 1 ? "1 row" : changes.Count + " rows") + " of " + mod.Name
                + ". A copy of every file that was changed is in the Backups folder. The game reads the files when a world is loaded.");
            return true;
        }

        // ---------------------------------------------------------------- leaving a page

        /// <summary>Asks about unsaved changes before another page is shown or the window closes. False: stay here.</summary>
        bool LeavePage()
        {
            if (currentMod == null || sheet == null || !sheet.Changed) return true;
            DialogResult answer = MessageBox.Show(this, "Save the changes to " + currentMod.Name + "?", Title,
                MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            if (answer == DialogResult.Cancel) return false;
            if (answer == DialogResult.Yes) return SaveSheet();
            sheet = null;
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
            if (!classes.Found) { Tell("The game's files were not found. Set the game folder first."); return; }
            Scan();
            List<ClassFinding> findings = ClassChecker.Findings(mods, game, classes);
            int looked = 0;
            foreach (ModClasses mod in mods) if (!mod.ReadOnly) looked++;
            if (findings.Count == 0)
            {
                Tell("Nothing to do: every block and item of your mods is in a blueprint class, or is left without on purpose.\n\n"
                    + "Looked through " + looked + (looked == 1 ? " mod." : " mods.")
                    + (looked < mods.Count ? " Mods from the Workshop are not looked at: they are not changed." : ""));
                return;
            }
            using (CheckAllForm form = new CheckAllForm(findings, game, classes))
            {
                if (form.ShowDialog(this) != DialogResult.OK) return;
                int done = 0;
                string problems = "";
                DateTime now = DateTime.Now;
                foreach (ClassFinding f in form.Picked)
                {
                    ModClasses mod = f.Mod;
                    mod.Reload();
                    ClassSheet fresh = ClassSheet.Build(mod, game, classes, suggester);
                    int n = fresh.UseSuggestions().Count;
                    string problem = ClassSaver.Save(mod, fresh.Changes(), EditorSettings.BackupFolder, now);
                    if (problem == null) done += n;
                    else problems += "\n\n" + mod.Name + ": " + problem;
                }
                Scan();
                Tell((done == 0 ? "Nothing was changed. " : done == 1 ? "1 entry was written. " : done + " entries were written. ")
                    + "A copy of every file that was changed is in the Backups folder." + problems);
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
