using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;
using CategoryEditor.Core;
using VariantGroupEditor.Core;

namespace CategoryEditor.Ui
{
    /// <summary>
    /// The window: the build menu on the left, in the game's order, and the picked category
    /// with its blocks on the right. It only shows and asks: what a move, a new text or a new
    /// category means for the files is Workspace's business, and so is what is written.
    /// It is laid out like the Variant Group Editor's window, on purpose.
    /// </summary>
    sealed class MainForm : Form
    {
        const string Title = "Category Editor";

        static readonly Color NewBack = Color.FromArgb(255, 243, 196);
        static readonly Color NewText = Color.FromArgb(150, 80, 0);
        static readonly Color OffText = Color.FromArgb(130, 130, 130);
        static readonly Color BadText = Color.FromArgb(190, 30, 30);

        readonly StartOptions options;
        EditorSettings settings;
        Workspace space = new Workspace(null, null);
        List<WorldInfo> worlds = new List<WorldInfo>();
        WorldInfo world;
        /// <summary>Every mod of the mod folders, also in a world's view, where only some of them are part of the menu.</summary>
        List<ModSource> localMods = new List<ModSource>();
        /// <summary>Mods that are not in the shown world's list and came in with a new category.</summary>
        readonly List<ModSource> outside = new List<ModSource>();
        string savesFolder, workshopFolder;

        ToolStripComboBox views;
        ListView menu;
        Button newCategory, moveTop, moveUp, moveDown, moveBottom;
        Label title, info, alert, hint;
        ListView blocks, files;
        Button deleteCategory, rename, indent, merge, addBlocks, removeBlocks, copyBlocks, newFromBlocks, save, undo;
        int sortColumn;
        bool sortDown;
        static readonly string[] BlockColumns = { "#", "Block", "Size", "Type / Subtype", "Listed by", "Note" };
        ToolStripStatusLabel status;

        Font boldFont;

        /// <summary>The picked line: a category's name, "" for the menu's own first line, null for none.</summary>
        string current;
        bool filling, pickPending;

        sealed class ViewItem
        {
            public string Text, Folder;
            public override string ToString() { return Text; }
        }

        public MainForm(StartOptions options)
        {
            this.options = options;
            Text = Title;
            Font = SystemFonts.MessageBoxFont;
            AutoScaleMode = AutoScaleMode.Font;
            StartPosition = FormStartPosition.CenterScreen;
            Rectangle screen = Screen.PrimaryScreen.WorkingArea;
            ClientSize = new Size(Math.Min(Em(98), screen.Width * 9 / 10), Math.Min(Em(48), screen.Height * 85 / 100));
            MinimumSize = new Size(Math.Min(Em(64), screen.Width / 2), Math.Min(Em(32), screen.Height / 2));
            Build();
            Shown += delegate { Start(); };
            FormClosing += delegate(object s, FormClosingEventArgs e) { if (!LeaveChanges()) e.Cancel = true; };
        }

        /// <summary>A length in units of the font's height, so the layout follows the screen's scaling.</summary>
        int Em(double n) { return (int)Math.Round(n * Font.Height); }

        // ---------------------------------------------------------------- building the window

        void Build()
        {
            ToolStrip bar = new ToolStrip();
            bar.GripStyle = ToolStripGripStyle.Hidden;
            bar.Padding = new Padding(Em(0.3));
            bar.Items.Add(new ToolStripLabel("Menu of:"));
            views = new ToolStripComboBox();
            views.DropDownStyle = ComboBoxStyle.DropDownList;
            views.AutoSize = false;
            views.Width = Em(26);
            views.MaxDropDownItems = 30;
            views.ToolTipText = "All your local mods together, or one of your worlds with its mods in the order the game loads them";
            views.SelectedIndexChanged += delegate { ViewPicked(); };
            bar.Items.Add(views);
            bar.Items.Add(new ToolStripSeparator());
            bar.Items.Add(BarButton("Scan again", "Reads the game's, the mods' and the worlds' files again", delegate { if (LeaveChanges()) Scan(); }));
            bar.Items.Add(BarButton("Mod folders...", "Which folders are looked through for your own mods", delegate { EditModFolders(); }));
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
            split.Panel1.Controls.Add(BuildMenuSide());
            split.Panel2.Controls.Add(BuildCategoryPage());

            Controls.Add(split);
            Controls.Add(statusBar);
            Controls.Add(bar);
            Load += delegate { split.SplitterDistance = Math.Min(Em(44), ClientSize.Width * 47 / 100); };
        }

        static ToolStripButton BarButton(string text, string tip, EventHandler click)
        {
            ToolStripButton b = new ToolStripButton(text);
            b.DisplayStyle = ToolStripItemDisplayStyle.Text;
            b.ToolTipText = tip;
            b.Click += click;
            return b;
        }

        /// <summary>The left side: the menu's lines and the buttons that move a line.</summary>
        Control BuildMenuSide()
        {
            TableLayoutPanel side = new TableLayoutPanel();
            side.Dock = DockStyle.Fill;
            side.ColumnCount = 1;
            side.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            side.Padding = new Padding(Em(0.4), Em(0.6), 0, Em(0.4));

            menu = new ListView();
            menu.Dock = DockStyle.Fill;
            menu.View = View.Details;
            menu.FullRowSelect = true;
            menu.HideSelection = false;
            menu.MultiSelect = false;
            menu.ShowItemToolTips = true;
            menu.HeaderStyle = ColumnHeaderStyle.Nonclickable;
            menu.Columns.Add("Build menu (G)");
            menu.Columns.Add("From");
            menu.Columns.Add("Note");
            menu.Resize += delegate { FitColumns(menu, 42, 28, 30); };
            menu.Margin = new Padding(0, 0, 0, Em(0.3));
            menu.SelectedIndexChanged += delegate { if (!filling) MenuPicked(); };
            menu.AllowDrop = true;
            menu.ItemDrag += delegate(object s, ItemDragEventArgs e) { StartDrag(e); };
            menu.DragEnter += delegate(object s, DragEventArgs e) { DragOverMenu(e); };
            menu.DragOver += delegate(object s, DragEventArgs e) { DragOverMenu(e); };
            menu.DragLeave += delegate { DropLine(-1); };
            menu.DragDrop += delegate(object s, DragEventArgs e) { DropOnMenu(e); };
            AddRow(side, menu);
            boldFont = new Font(Font, FontStyle.Bold);

            Label legend = new Label();
            legend.AutoSize = true;
            legend.Dock = DockStyle.Fill;
            legend.ForeColor = OffText;
            legend.Margin = new Padding(0, 0, 0, Em(0.2));
            legend.Text = "Bold: a category of your own mods, which can be changed.  Grey: the game does not show it in this menu.  Indented: the text starts with blanks.";
            AddRow(side, legend);
            side.SizeChanged += delegate
            {
                legend.MaximumSize = new Size(Math.Max(Em(10), side.ClientSize.Width - side.Padding.Horizontal), 0);
            };

            FlowLayoutPanel buttons = new FlowLayoutPanel();
            buttons.Dock = DockStyle.Fill;
            buttons.AutoSize = true;
            buttons.WrapContents = true;
            buttons.Margin = new Padding(0, Em(0.3), 0, 0);
            newCategory = PageButton(buttons, "New category...", delegate { NewCategory(); });
            moveTop = PageButton(buttons, "Move to top", delegate { MoveCurrent(-2); });
            moveUp = PageButton(buttons, "Move up", delegate { MoveCurrent(-1); });
            moveDown = PageButton(buttons, "Move down", delegate { MoveCurrent(1); });
            moveBottom = PageButton(buttons, "Move to bottom", delegate { MoveCurrent(2); });
            AddRow(side, buttons);

            side.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            side.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            side.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            return side;
        }

        /// <summary>The right side: what the picked category is, its blocks and what can be done with it.</summary>
        Control BuildCategoryPage()
        {
            TableLayoutPanel page = new TableLayoutPanel();
            page.Dock = DockStyle.Fill;
            page.ColumnCount = 1;
            page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            page.Padding = new Padding(Em(0.8), Em(0.6), Em(0.8), Em(0.4));

            // The category's text, and at its right the button that takes the category out of its mod.
            TableLayoutPanel head = new TableLayoutPanel();
            head.ColumnCount = 2;
            head.RowCount = 1;
            head.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            head.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            head.AutoSize = true;
            head.Dock = DockStyle.Fill;
            head.Margin = new Padding(0);
            title = new Label();
            title.AutoSize = true;
            title.UseMnemonic = false;
            title.Dock = DockStyle.Fill;
            title.Margin = new Padding(0, 0, 0, Em(0.3));
            title.Font = new Font(Font.FontFamily, Font.Size * 1.35f, FontStyle.Bold);
            head.Controls.Add(title, 0, 0);
            deleteCategory = PageButton(head, "Delete category...", delegate { DeleteCategory(); });
            deleteCategory.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            deleteCategory.Margin = new Padding(Em(0.5), 0, 0, Em(0.3));
            AddRow(page, head);

            info = PageLabel(page);
            alert = PageLabel(page);
            alert.ForeColor = NewText;
            alert.Font = new Font(Font, FontStyle.Bold);

            // The files of the category, all of them, as rows that can be selected, copied and
            // opened: Joel could not get from a label's text to the file.
            files = new ListView();
            files.Dock = DockStyle.Fill;
            files.View = View.Details;
            files.FullRowSelect = true;
            files.HideSelection = false;
            files.MultiSelect = true;
            files.ShowItemToolTips = true;
            files.HeaderStyle = ColumnHeaderStyle.Nonclickable;
            files.Columns.Add("File   (double-click: show in folder, right-click: copy or open)");
            files.Columns.Add("From");
            files.Resize += delegate { FitColumns(files, 80, 20); };
            files.Height = Em(6.2);
            files.Margin = new Padding(0, Em(0.3), 0, 0);
            files.DoubleClick += delegate { ShowFileInFolder(); };
            ContextMenuStrip fileMenu = new ContextMenuStrip();
            ToolStripItem copyPath = fileMenu.Items.Add("Copy path", null, delegate { CopyFilePaths(); });
            ToolStripItem showFolder = fileMenu.Items.Add("Show in folder", null, delegate { ShowFileInFolder(); });
            ToolStripItem openFile = fileMenu.Items.Add("Open file", null, delegate { OpenFile(); });
            fileMenu.Opening += delegate(object sender, System.ComponentModel.CancelEventArgs e)
            {
                bool any = files.SelectedItems.Count > 0;
                copyPath.Enabled = any;
                showFolder.Enabled = any;
                openFile.Enabled = any;
                if (files.Items.Count == 0) e.Cancel = true;
            };
            files.ContextMenuStrip = fileMenu;
            AddRow(page, files);

            blocks = new ListView();
            blocks.Dock = DockStyle.Fill;
            blocks.View = View.Details;
            blocks.FullRowSelect = true;
            blocks.HideSelection = false;
            blocks.MultiSelect = true;
            // A click on a column's head sorts by it, a second click the other way round. "#"
            // is the place the game gives the block when the category is clicked.
            blocks.HeaderStyle = ColumnHeaderStyle.Clickable;
            foreach (string column in BlockColumns) blocks.Columns.Add(column);
            ShowSortMark();
            blocks.ColumnClick += delegate(object sender, ColumnClickEventArgs e)
            {
                if (e.Column == sortColumn) sortDown = !sortDown;
                else { sortColumn = e.Column; sortDown = false; }
                ShowSortMark();
                List<string> picked = PickedBlocks();
                FillBlocks(Current());
                SelectBlocks(picked);
            };
            blocks.Resize += delegate { FitColumns(blocks, 6, 24, 7, 30, 17, 16); };
            blocks.Margin = new Padding(0, Em(0.5), 0, Em(0.3));
            blocks.SelectedIndexChanged += delegate
            {
                if (filling) return;
                UpdateBlockButtons();
            };
            ContextMenuStrip blockMenu = new ContextMenuStrip();
            ToolStripItem menuCopy = blockMenu.Items.Add("Copy to another category...", null, delegate { CopyBlocks(); });
            ToolStripItem menuNew = blockMenu.Items.Add("New category from these blocks...", null, delegate { NewCategory(PickedBlocks()); });
            ToolStripItem menuRemove = blockMenu.Items.Add("Remove from this category", null, delegate { RemoveBlocks(); });
            blockMenu.Opening += delegate(object sender, System.ComponentModel.CancelEventArgs e)
            {
                menuCopy.Enabled = copyBlocks.Enabled;
                menuNew.Enabled = newFromBlocks.Enabled;
                menuRemove.Enabled = removeBlocks.Enabled;
                if (blocks.SelectedItems.Count == 0) e.Cancel = true;
            };
            blocks.ContextMenuStrip = blockMenu;
            AddRow(page, blocks);

            hint = PageLabel(page);
            hint.ForeColor = OffText;

            FlowLayoutPanel buttons = new FlowLayoutPanel();
            buttons.Dock = DockStyle.Fill;
            buttons.AutoSize = true;
            buttons.WrapContents = true;
            buttons.Margin = new Padding(0, Em(0.3), 0, 0);
            rename = PageButton(buttons, "Rename...", delegate { RenameCategory(); });
            indent = PageButton(buttons, "Indent", delegate { IndentCategory(); });
            merge = PageButton(buttons, "Merge into...", delegate { MergeCategory(); });
            addBlocks = PageButton(buttons, "Add blocks...", delegate { AddBlocks(); });
            removeBlocks = PageButton(buttons, "Remove blocks", delegate { RemoveBlocks(); });
            copyBlocks = PageButton(buttons, "Copy blocks to...", delegate { CopyBlocks(); });
            newFromBlocks = PageButton(buttons, "New category from blocks...", delegate { NewCategory(PickedBlocks()); });
            Label gap = new Label();
            gap.AutoSize = false;
            gap.Width = Em(1);
            gap.Height = 1;
            buttons.Controls.Add(gap);
            save = PageButton(buttons, "Save", delegate { SaveAll(); });
            undo = PageButton(buttons, "Undo", delegate { UndoAll(); });
            AddRow(page, buttons);

            page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            page.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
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
        /// moves up into a row that was sized for another (seen in the Variant Group Editor).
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
            label.UseMnemonic = false;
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

        // ---------------------------------------------------------------- start and scan

        void Start()
        {
            settings = options.NoSettings ? new EditorSettings() : EditorSettings.Load();
            bool first = settings.Fresh || options.NoSettings;
            if (options.Game != null) settings.GameContent = NormalGameFolder(options.Game) ?? options.Game;
            if (options.Mods.Count > 0)
            {
                settings.ModFolders.Clear();
                foreach (string m in options.Mods) settings.AddModFolder(m);
            }
            if (!ModSource.LooksLikeContent(settings.GameContent)) settings.GameContent = FindGame() ?? settings.GameContent;
            string appData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SpaceEngineers");
            if (settings.ModFolders.Count == 0)
            {
                string local = Path.Combine(appData, "Mods");
                if (Directory.Exists(local)) settings.AddModFolder(local);
            }
            savesFolder = options.Saves ?? Path.Combine(appData, "Saves");

            if (options.World != null) settings.View = options.World.TrimEnd('\\', '/');
            else if (options.Local) settings.View = EditorSettings.LocalView;
            else if (first)
            {
                // The first time: the world that was played last, which is the menu as the player knows it.
                List<WorldInfo> found = Worlds.Find(savesFolder);
                if (found.Count > 0) settings.View = found[0].Folder;
            }
            if (options.Game == null && options.Mods.Count == 0 && options.World == null && !options.Local) Remember();
            Scan();
            if (options.Select != null) SelectByText(options.Select);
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
                try { if (ModSource.LooksLikeContent(folder)) return folder; }
                catch (Exception) { }
            }
            return null;
        }

        /// <summary>Takes the Content folder, the game's folder above it or the Data folder below it.</summary>
        static string NormalGameFolder(string picked)
        {
            if (string.IsNullOrEmpty(picked)) return null;
            if (ModSource.LooksLikeContent(picked)) return picked;
            string below = Folders.Sub(picked, "Content");
            if (below != null && ModSource.LooksLikeContent(below)) return below;
            string above = Path.GetDirectoryName(picked.TrimEnd('\\', '/'));
            if (above != null && ModSource.LooksLikeContent(above)) return above;
            return null;
        }

        /// <summary>Reads everything again and shows the picked view. Changes that were not saved are gone after it.</summary>
        void Scan()
        {
            Cursor = Cursors.WaitCursor;
            try
            {
                string keep = current;
                ModSource game = ModSource.LooksLikeContent(settings.GameContent) ? ModSource.LoadGame(settings.GameContent) : null;
                workshopFolder = options.Workshop ?? ModFinder.WorkshopFolder(settings.GameContent);
                worlds = Worlds.Find(savesFolder);

                localMods = new List<ModSource>();
                foreach (string folder in settings.ModFolders)
                {
                    foreach (ModSource mod in ModFinder.Scan(folder))
                    {
                        if (FindByFolder(localMods, mod.Folder) == null) localMods.Add(mod);
                    }
                }

                world = settings.View.Length > 0 ? Worlds.Read(settings.View) : null;
                if (world == null) settings.View = EditorSettings.LocalView;
                List<ModSource> mods = new List<ModSource>();
                if (world == null)
                {
                    mods.AddRange(localMods);
                }
                else
                {
                    foreach (WorldMod wanted in world.Mods) mods.Add(ModFinder.Find(wanted, settings.ModFolders, workshopFolder));
                }
                outside.Clear();
                space = new Workspace(game, mods);
                FillViews();
                current = null;
                ShowMenu(keep);
                ShowCategory();
                Status(null);
            }
            finally
            {
                Cursor = Cursors.Default;
            }
        }

        static ModSource FindByFolder(IEnumerable<ModSource> mods, string folder)
        {
            foreach (ModSource m in mods)
            {
                if (string.Equals(m.Folder, folder, StringComparison.OrdinalIgnoreCase)) return m;
            }
            return null;
        }

        void FillViews()
        {
            filling = true;
            views.Items.Clear();
            ViewItem local = new ViewItem();
            local.Text = "All local mods";
            local.Folder = EditorSettings.LocalView;
            views.Items.Add(local);
            int pick = 0;
            bool listed = false;
            foreach (WorldInfo w in worlds)
            {
                ViewItem item = new ViewItem();
                item.Text = "World: " + w.Name + "   (" + (w.Mods.Count == 1 ? "1 mod" : w.Mods.Count + " mods") + ")";
                item.Folder = w.Folder;
                views.Items.Add(item);
                if (world != null && string.Equals(w.Folder, world.Folder, StringComparison.OrdinalIgnoreCase))
                {
                    pick = views.Items.Count - 1;
                    listed = true;
                }
            }
            if (world != null && !listed)
            {
                // A world from elsewhere than the game's Saves folder.
                ViewItem item = new ViewItem();
                item.Text = "World: " + world.Name + "   (" + world.Mods.Count + " mods)";
                item.Folder = world.Folder;
                views.Items.Add(item);
                pick = views.Items.Count - 1;
            }
            views.SelectedIndex = pick;
            filling = false;
        }

        void ViewPicked()
        {
            if (filling) return;
            ViewItem item = views.SelectedItem as ViewItem;
            if (item == null || string.Equals(item.Folder, settings.View, StringComparison.OrdinalIgnoreCase)) return;
            if (!LeaveChanges())
            {
                FillViews();
                return;
            }
            settings.View = item.Folder;
            Remember();
            Scan();
            menu.Focus();
        }

        void Status(string text)
        {
            if (text == null)
            {
                if (space.Game == null)
                {
                    text = "The game's files were not found. Set the game folder to see the game's own categories.";
                }
                else
                {
                    int missing = 0, shop = 0, own = 0;
                    foreach (ModSource m in space.Mods)
                    {
                        if (m.Kind == SourceKind.Missing) missing++;
                        else if (m.Kind == SourceKind.Workshop) shop++;
                        else own++;
                    }
                    text = "Game: " + space.Game.Folder + "      "
                         + (world != null ? "World \"" + world.Name + "\": " : "Local mods: ")
                         + own + " local" + (world != null ? ", " + shop + " from the Workshop" : "")
                         + (missing > 0 ? ", " + missing + " not on this computer" : "");
                }
            }
            // "&" would be taken as the mark of a shortcut key.
            status.Text = text.Replace("&", "&&");
        }

        // ---------------------------------------------------------------- the menu's list

        MenuCategory Current()
        {
            if (current == null) return null;
            if (current.Length == 0) return space.Menu.Count > 0 && space.Menu[0].Fixed ? space.Menu[0] : null;
            return space.Find(current);
        }

        static string Key(MenuCategory c) { return c.Fixed ? "" : c.Name; }

        /// <summary>"Game", a mod's name, or the first of several with how many more.</summary>
        internal static string From(MenuCategory c)
        {
            if (c.Fixed) return "Game";
            List<ModSource> sources = c.Sources();
            if (sources.Count == 0) return "";
            if (sources.Count == 1) return sources[0].Name;
            int more = sources.Count - 1;
            if (c.FromGame) return "Game + " + more + (more == 1 ? " mod" : " mods");
            return sources[0].Name + " + " + more + " more";
        }

        /// <summary>Fills the list from the menu and selects a line by its key (null: none).</summary>
        void ShowMenu(string select)
        {
            filling = true;
            menu.BeginUpdate();
            if (menu.Items.Count != space.Menu.Count)
            {
                menu.Items.Clear();
                for (int i = 0; i < space.Menu.Count; i++)
                {
                    ListViewItem item = new ListViewItem(new[] { "", "", "" });
                    item.UseItemStyleForSubItems = true;
                    menu.Items.Add(item);
                }
            }
            int picked = -1;
            for (int i = 0; i < space.Menu.Count; i++)
            {
                MenuCategory c = space.Menu[i];
                ListViewItem item = menu.Items[i];
                string note;
                bool changed = !c.Fixed && space.Notes.TryGetValue(c.Name, out note);
                if (changed) note = "Not saved: " + space.Notes[c.Name];
                else note = c.Hidden ?? "";
                // With its blanks in front, as the game's list shows it: that is all an indented line is.
                string text = space.Line(c);
                item.SubItems[0].Text = text.Trim().Length > 0 ? text : "(no text)";
                item.SubItems[1].Text = From(c);
                item.SubItems[2].Text = note;
                item.ToolTipText = c.Fixed ? "The menu's own first line" : "Name in the files: " + c.Name + (note.Length > 0 ? "\n" + note : "");
                item.BackColor = changed ? NewBack : menu.BackColor;
                item.ForeColor = changed ? NewText : c.Hidden != null ? OffText : menu.ForeColor;
                // Bold: a category of the player's own mods, the kind that can be changed.
                Font font = c.Editable ? boldFont : menu.Font;
                if (item.Font != font) item.Font = font;
                bool on = select != null && Key(c) == select;
                if (on) picked = i;
                if (item.Selected != on) item.Selected = on;
            }
            if (picked >= 0) menu.Items[picked].Focused = true;
            menu.EndUpdate();
            // After the update is over: a list that is being filled does not scroll.
            if (picked >= 0) menu.EnsureVisible(picked);
            filling = false;
            current = picked >= 0 ? select : null;
        }

        void MenuPicked()
        {
            if (menu.SelectedIndices.Count == 0)
            {
                // A click on another line first takes the selection off the old one. Wait and
                // see, or the page would be filled twice for every click.
                if (!pickPending)
                {
                    pickPending = true;
                    BeginInvoke(new MethodInvoker(delegate
                    {
                        pickPending = false;
                        if (!filling && menu.SelectedIndices.Count == 0 && current != null)
                        {
                            current = null;
                            ShowCategory();
                        }
                    }));
                }
                return;
            }
            string key = null;
            int i = menu.SelectedIndices[0];
            if (i < space.Menu.Count) key = Key(space.Menu[i]);
            if (key == current) return;
            current = key;
            ShowCategory();
        }

        void SelectByText(string wanted)
        {
            foreach (MenuCategory c in space.Menu)
            {
                if (c.Fixed) continue;
                if (string.Equals(c.Name, wanted, StringComparison.OrdinalIgnoreCase) || string.Equals(space.Shown(c), wanted, StringComparison.OrdinalIgnoreCase))
                {
                    ShowMenu(c.Name);
                    ShowCategory();
                    return;
                }
            }
        }

        // ---------------------------------------------------------------- a category's page

        void ShowCategory()
        {
            Cursor = Cursors.WaitCursor;
            try
            {
                MenuCategory c = Current();
                if (c == null || c.Fixed)
                {
                    title.Text = c == null ? "The build menu" : space.Shown(c);
                    info.Text = (c != null ? "The menu's own first line, with all blocks. It is no category of any file.\n\n" : "") + Overview();
                    alert.Visible = false;
                    hint.Text = "Pick a line of the menu on the left. Categories of your own mods can be moved, renamed, merged and deleted, and "
                        + "\"New category...\" makes one in a mod of yours. The game's categories and those of Workshop mods are shown but never changed.";
                    FillFiles(null);
                    FillBlocks(null);
                }
                else
                {
                    title.Text = space.Shown(c);
                    info.Text = InfoText(c);
                    string hidden = c.Hidden;
                    alert.Text = hidden == null ? "" : hidden + (c.Items.Count == 0 && c.Editable ? ". Add a block and it shows up." : ".");
                    alert.Visible = hidden != null;
                    hint.Text = c.Editable
                        ? "Drag the line on the left or use the Move buttons to put the category elsewhere in the menu. The game sorts the menu "
                          + "by the categories' names in the files, so a move gives the category a new name there. Its text in the menu stays. "
                          + "Nothing is written until you press Save."
                        : "This category is not moved, renamed or deleted here: it is the game's or a Workshop mod's. Blocks can be added to it, "
                          + "though. They are written into a mod of yours as a category of the same name, which is how the game lets a mod add to "
                          + "a category, and only those lines can be removed again.";
                    FillFiles(c);
                    FillBlocks(c);
                }
                UpdateButtons();
            }
            finally
            {
                Cursor = Cursors.Default;
            }
        }

        string Overview()
        {
            StringBuilder sb = new StringBuilder();
            if (world != null)
            {
                sb.Append("This is the menu of the world \"").Append(world.Name).Append("\": the game's categories and those of the world's ")
                  .Append(world.Mods.Count).Append(" mods, put together the way the game does it.");
            }
            else
            {
                sb.Append("This is the menu the game's categories and all mods in your mod folders make together (")
                  .Append(space.Mods.Count).Append(space.Mods.Count == 1 ? " mod" : " mods")
                  .Append("). Pick a world at the upper left to see the menu as that world has it, with its Workshop mods.");
            }
            List<string> lines = new List<string>();
            if (space.Game == null) lines.Add("The game's files were not found: use \"Game folder...\".");
            else foreach (string p in space.Game.Problems) lines.Add("Game: " + p);
            List<string> missing = new List<string>();
            foreach (ModSource m in space.Mods)
            {
                if (m.Kind == SourceKind.Missing) missing.Add(m.Name);
                foreach (string p in m.Problems) lines.Add(m.Name + ": " + p);
            }
            if (missing.Count > 0) lines.Add("Not on this computer, so not in this menu: " + Some(missing, 8) + ".");
            if (world != null && workshopFolder == null) lines.Add("Steam's Workshop folder was not found next to the game's folder, so Workshop mods are missing here.");
            for (int i = 0; i < lines.Count && i < 10; i++) sb.Append(i == 0 ? "\n\n" : "\n").Append(lines[i]);
            if (lines.Count > 10) sb.Append("\n... and ").Append(lines.Count - 10).Append(" more.");
            return sb.ToString();
        }

        static string Some(List<string> names, int most)
        {
            if (names.Count <= most) return string.Join(", ", names.ToArray());
            return string.Join(", ", names.GetRange(0, most).ToArray()) + " and " + (names.Count - most) + " more";
        }

        string InfoText(MenuCategory c)
        {
            StringBuilder sb = new StringBuilder();
            List<ModSource> sources = c.Sources();
            if (c.FromGame)
            {
                sb.Append("A category of the game. The game's categories are not changed.");
                List<string> adding = new List<string>();
                foreach (ModSource s in sources) if (s.Kind != SourceKind.Game) adding.Add(s.Name);
                if (adding.Count > 0) sb.Append("\nBlocks are added to it by: ").Append(Some(adding, 8)).Append(".");
            }
            else if (c.Editable)
            {
                List<string> names = new List<string>();
                foreach (ModSource s in sources) names.Add(s.Name);
                if (names.Count == 1) sb.Append("A category of your mod ").Append(names[0]).Append(".");
                else sb.Append("A category that your mods ").Append(Some(names, 8)).Append(" share. A change is made in all of them.");
            }
            else
            {
                List<string> names = new List<string>();
                bool own = false;
                foreach (ModSource s in sources)
                {
                    names.Add(s.Name + (s.Kind == SourceKind.Workshop ? " (Workshop)" : ""));
                    if (s.Editable) own = true;
                }
                sb.Append("A category of ").Append(Some(names, 8)).Append(". Workshop mods are never changed, only mods in your own mod folders")
                  .Append(own ? ", and a category that a Workshop mod shares in would come apart if only your part of it changed." : ".");
            }
            sb.Append("\nName in the files: ").Append(c.Name);
            if (NameOrder.ForcedRank(c.Name) >= 0) sb.Append("   (a name the game always puts at the top)");
            if (space.IsIndented(c)) sb.Append("\nIndented: its text starts with blanks. That is all a sub-category is to the game, what it lists is its own.");
            return sb.ToString();
        }

        void FillFiles(MenuCategory c)
        {
            List<FileRef> list = Workspace.FilesOf(c);
            files.BeginUpdate();
            files.Items.Clear();
            foreach (FileRef f in list)
            {
                string from = f.Source.Kind == SourceKind.Game ? "Game" : f.Source.Name + (f.Source.Kind == SourceKind.Workshop ? " (Workshop)" : "");
                ListViewItem item = new ListViewItem(new[] { f.Text, from });
                item.Tag = f;
                item.ToolTipText = f.Text;
                files.Items.Add(item);
            }
            files.EndUpdate();
            // The list is in the page at all times, shown or not: see AddRow.
            files.Visible = list.Count > 0;
            // As high as its rows need, up to four. More scroll.
            if (list.Count > 0) files.Height = Em(2.2) + Math.Min(list.Count, 4) * Math.Max(Em(1.35), files.GetItemRect(0).Height);
        }

        List<FileRef> PickedFiles()
        {
            List<FileRef> picked = new List<FileRef>();
            foreach (ListViewItem item in files.SelectedItems) picked.Add((FileRef)item.Tag);
            return picked;
        }

        void CopyFilePaths()
        {
            List<FileRef> picked = PickedFiles();
            if (picked.Count == 0) return;
            List<string> lines = new List<string>();
            // The path on the disk, so it can be pasted where a file is asked for.
            foreach (FileRef f in picked) lines.Add(f.OnDisk);
            try
            {
                Clipboard.SetText(string.Join(Environment.NewLine, lines.ToArray()));
                Status(picked.Count == 1 ? "Copied " + picked[0].OnDisk.Replace("&", "&&") : "Copied " + picked.Count + " paths.");
            }
            catch (Exception e) { Tell("Could not copy.\n" + e.Message); }
        }

        void ShowFileInFolder()
        {
            List<FileRef> picked = PickedFiles();
            if (picked.Count == 0) return;
            string path = picked[0].OnDisk;
            try
            {
                if (File.Exists(path)) Process.Start("explorer.exe", "/select,\"" + path + "\"");
                else if (Directory.Exists(Path.GetDirectoryName(path))) Process.Start(Path.GetDirectoryName(path));
                else Tell("This file is not on the disk yet. It is written when you press Save.\n" + path);
            }
            catch (Exception e) { Tell("Could not open the folder of " + path + "\n" + e.Message); }
        }

        void OpenFile()
        {
            List<FileRef> picked = PickedFiles();
            if (picked.Count == 0) return;
            FileRef f = picked[0];
            if (f.Inside != null) { ShowFileInFolder(); return; }
            try
            {
                if (File.Exists(f.OnDisk)) Process.Start(f.OnDisk);
                else Tell("This file is not on the disk yet. It is written when you press Save.\n" + f.OnDisk);
            }
            catch (Exception e) { Tell("Could not open " + f.OnDisk + "\n" + e.Message); }
        }

        sealed class BlockRow
        {
            public string Id, Name, Size, By, Note;
            public int Rank, Place;
            public bool Off;
        }

        void ShowSortMark()
        {
            for (int i = 0; i < blocks.Columns.Count && i < BlockColumns.Length; i++)
            {
                blocks.Columns[i].Text = BlockColumns[i] + (i == sortColumn ? (sortDown ? "  \u25BC" : "  \u25B2") : "");
            }
        }

        static string Key(BlockRow r, int column)
        {
            switch (column)
            {
                case 1: return r.Name;
                case 2: return r.Size;
                case 3: return r.Id;
                case 4: return r.By;
                case 5: return r.Note;
            }
            return "";
        }

        sealed class RowOrder : IComparer<BlockRow>
        {
            public int Column;
            public bool Down;
            public int Compare(BlockRow a, BlockRow b)
            {
                int c = 0;
                if (Column > 0)
                {
                    string x = Key(a, Column), y = Key(b, Column);
                    // Rows without a text come last, whichever way the column is sorted.
                    if (x.Length == 0 || y.Length == 0) c = x.Length == 0 ? (y.Length == 0 ? 0 : 1) : -1;
                    else c = string.Compare(x, y, StringComparison.CurrentCultureIgnoreCase) * (Down ? -1 : 1);
                }
                else if (a.Rank != b.Rank)
                {
                    if (a.Rank == int.MaxValue || b.Rank == int.MaxValue) c = a.Rank == int.MaxValue ? 1 : -1;
                    else c = a.Rank.CompareTo(b.Rank) * (Down ? -1 : 1);
                }
                if (c != 0) return c;
                // Then as the game has them, large before small of one name, then as listed.
                if (a.Rank != b.Rank) return a.Rank.CompareTo(b.Rank);
                if (a.Size != b.Size) return string.CompareOrdinal(a.Size, b.Size);
                return a.Place.CompareTo(b.Place);
            }
        }

        void FillBlocks(MenuCategory c)
        {
            filling = true;
            blocks.BeginUpdate();
            blocks.Items.Clear();
            if (c != null)
            {
                CategoryEntry first = c.First;
                bool blocksOnly = first != null && first.IsBlockCategory && !first.IsToolCategory && !first.IsAnimationCategory;
                List<BlockRow> rows = new List<BlockRow>(c.Items.Count);
                foreach (string id in c.Items)
                {
                    ItemInfo item = space.Describe(id, c);
                    List<string> by = new List<string>();
                    List<ModSource> listed;
                    if (c.ListedBy.TryGetValue(id, out listed)) foreach (ModSource s in listed) by.Add(s.Name);
                    BlockRow row = new BlockRow();
                    row.Id = id;
                    row.Name = item.Name.Length > 0 ? item.Name : item.DefinedBy != null ? "(no name)" : "";
                    row.Size = item.Size;
                    row.By = string.Join(", ", by.ToArray());
                    row.Note = "";
                    if (item.DefinedBy == null) row.Note = blocksOnly ? "No block of this name here" : "";
                    else if (listed != null && !listed.Contains(item.DefinedBy)) row.Note = "A block of " + (item.DefinedBy.Kind == SourceKind.Game ? "the game" : item.DefinedBy.Name);
                    row.Off = item.DefinedBy == null && blocksOnly;
                    row.Rank = space.DisplayRank(id, c);
                    row.Place = rows.Count;
                    rows.Add(row);
                }
                // The number in "#": the place in the game's order, one for a name's large and small block.
                List<BlockRow> inOrder = new List<BlockRow>(rows);
                inOrder.Sort(new RowOrder());
                Dictionary<BlockRow, int> number = new Dictionary<BlockRow, int>();
                int n = 0, last = -1;
                foreach (BlockRow row in inOrder)
                {
                    if (row.Rank == int.MaxValue) continue;
                    if (row.Rank != last) { n++; last = row.Rank; }
                    number[row] = n;
                }
                RowOrder order = new RowOrder();
                order.Column = sortColumn;
                order.Down = sortDown;
                rows.Sort(order);
                List<ListViewItem> items = new List<ListViewItem>(rows.Count);
                foreach (BlockRow row in rows)
                {
                    int place;
                    ListViewItem item = new ListViewItem(new[]
                    {
                        number.TryGetValue(row, out place) ? place.ToString() : "", row.Name, row.Size, row.Id, row.By, row.Note
                    });
                    item.Tag = row.Id;
                    if (row.Off) item.ForeColor = OffText;
                    items.Add(item);
                }
                blocks.Items.AddRange(items.ToArray());
            }
            blocks.EndUpdate();
            filling = false;
        }

        List<string> PickedBlocks()
        {
            List<string> ids = new List<string>();
            foreach (ListViewItem row in blocks.SelectedItems) ids.Add((string)row.Tag);
            return ids;
        }

        void SelectBlocks(ICollection<string> ids)
        {
            filling = true;
            bool shown = false;
            foreach (ListViewItem row in blocks.Items)
            {
                if (!ids.Contains((string)row.Tag)) continue;
                row.Selected = true;
                if (!shown) { row.EnsureVisible(); shown = true; }
            }
            filling = false;
            UpdateBlockButtons();
        }

        bool HasLocalMods()
        {
            int ignored;
            return NewCategoryChoices(out ignored).Count > 0;
        }

        /// <summary>The buttons that depend on which blocks are selected.</summary>
        void UpdateBlockButtons()
        {
            MenuCategory c = Current();
            bool any = c != null && !c.Fixed && blocks.SelectedIndices.Count > 0;
            bool mine = false;
            if (any)
            {
                // Only a line of one of the player's own mods can go.
                foreach (ListViewItem row in blocks.SelectedItems)
                {
                    List<ModSource> by;
                    if (!c.ListedBy.TryGetValue((string)row.Tag, out by)) continue;
                    foreach (ModSource source in by) if (source.Editable) mine = true;
                    if (mine) break;
                }
            }
            removeBlocks.Enabled = any && mine;
            copyBlocks.Enabled = any && HasLocalMods();
            newFromBlocks.Enabled = any && (HasLocalMods() || NewModRoot() != null);
        }

        void UpdateButtons()
        {
            MenuCategory c = Current();
            bool editable = c != null && c.Editable;
            int at = c != null && !c.Fixed ? MenuBuilder.IndexOf(space.Menu, c.Name) : -1;
            deleteCategory.Enabled = editable;
            rename.Enabled = editable;
            indent.Enabled = editable;
            indent.Text = c != null && !c.Fixed && space.IsIndented(c) ? "Remove indent" : "Indent";
            merge.Enabled = editable;
            // Blocks can be added to any category: they are written into a mod of the player's.
            addBlocks.Enabled = c != null && !c.Fixed && HasLocalMods();
            UpdateBlockButtons();
            moveTop.Enabled = editable;
            moveBottom.Enabled = editable;
            moveUp.Enabled = editable && at > 1;
            moveDown.Enabled = editable && at >= 0 && at < space.Menu.Count - 1;
            newCategory.Enabled = NewCategoryChoices(out int ignored).Count > 0 || NewModRoot() != null;

            bool changed = space.Changed;
            save.Enabled = changed;
            undo.Enabled = changed;
            Text = Title + (changed ? " *" : "");
        }

        // ---------------------------------------------------------------- changes

        /// <summary>Shows what a change left behind: the menu, the page and the last line of the log. A problem is told and nothing else happens.</summary>
        bool After(string problem, string select)
        {
            if (problem != null)
            {
                Tell(problem);
                return false;
            }
            current = null;
            ShowMenu(select);
            ShowCategory();
            Status(space.Log.Count > 0 ? space.Log[space.Log.Count - 1] + ". Not saved yet." : null);
            return true;
        }

        /// <summary>Moves the picked category: -1 one up, 1 one down, -2 to the top, 2 to the bottom.</summary>
        void MoveCurrent(int step)
        {
            MenuCategory c = Current();
            if (c == null || !c.Editable) return;
            string name;
            string problem = space.MoveBy(c.Name, step, out name);
            After(problem, name);
            menu.Focus();
        }

        void IndentCategory()
        {
            MenuCategory c = Current();
            if (c == null || !c.Editable) return;
            bool indented = !space.IsIndented(c);
            if (!After(space.SetIndented(c.Name, indented), c.Name)) return;
            Status(indented
                ? "\"" + space.Shown(c) + "\" is indented: three blanks in front of its text, as the game's own sub-categories have. Not saved yet."
                : "\"" + space.Shown(c) + "\" is no longer indented. Not saved yet.");
        }

        void RenameCategory()
        {
            MenuCategory c = Current();
            if (c == null || !c.Editable) return;
            using (RenameForm form = new RenameForm(space.Shown(c), c.Name))
            {
                if (form.ShowDialog(this) != DialogResult.OK) return;
                After(space.Rename(c.Name, form.ShownText), c.Name);
            }
        }

        void MergeCategory()
        {
            MenuCategory c = Current();
            if (c == null || !c.Editable) return;
            using (CategoryPicker picker = new CategoryPicker(space, c))
            {
                if (picker.ShowDialog(this) != DialogResult.OK) return;
                After(space.MergeInto(c.Name, picker.Picked), picker.Picked);
            }
        }

        void DeleteCategory()
        {
            MenuCategory c = Current();
            if (c == null || !c.Editable) return;
            List<string> names = new List<string>();
            foreach (ModSource s in c.Sources()) names.Add(s.Name);
            string ask = "Delete the category \"" + space.Shown(c) + "\" from " + Some(names, 6) + "?\n\n"
                + (c.Items.Count == 0 ? "It has no blocks."
                   : (c.Items.Count == 1 ? "Its block stays" : "Its " + c.Items.Count + " blocks stay") + " in the game, and in the menu's other categories that list "
                     + (c.Items.Count == 1 ? "it." : "them."))
                + "\n\nNothing is written until you press Save, and Undo brings it back until then.";
            if (MessageBox.Show(this, ask, Title, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            int at = MenuBuilder.IndexOf(space.Menu, c.Name);
            string problem = space.Remove(c.Name);
            // The line that takes its place is picked next.
            string next = null;
            if (problem == null && space.Menu.Count > 0) next = Key(space.Menu[Math.Min(at, space.Menu.Count - 1)]);
            After(problem, next);
        }

        /// <summary>
        /// The mod that blocks of the game or of a Workshop mod are written into, asked when
        /// the category has no share in a local mod yet. False when the user gave up.
        /// </summary>
        bool AskModFor(MenuCategory target, IList<string> ids, out ModSource other)
        {
            other = null;
            if (!space.NeedsMod(target, ids)) return true;
            int others;
            List<ModSource> choices = NewCategoryChoices(out others);
            if (choices.Count == 0)
            {
                Tell("There is no mod of your own to write these blocks into. Use \"Mod folders...\" to add the folder your mods are in.");
                return false;
            }
            using (ModPicker picker = new ModPicker(choices, others,
                "Some of these blocks are not from a mod of your own, so their lines need a home. Pick the mod of yours they are written into. "
                + "Blocks of your own mods are always listed in their own mod."))
            {
                if (picker.ShowDialog(this) != DialogResult.OK) return false;
                other = picker.Mod;
                return other != null;
            }
        }

        /// <summary>Notes a mod that came into the view with a change, and says so when the world does not load it.</summary>
        void Joined(ModSource mod, bool wasOutside)
        {
            if (mod == null || !wasOutside) return;
            if (!outside.Contains(mod)) outside.Add(mod);
            if (world != null) Status(mod.Name + " is not in the mod list of \"" + world.Name + "\": add it to the world in the game, or its lines will not show there.");
        }

        void AddBlocks()
        {
            MenuCategory c = Current();
            if (c == null || c.Fixed) return;
            Cursor = Cursors.WaitCursor;
            BlockPicker picker;
            try { picker = new BlockPicker(space, c); }
            finally { Cursor = Cursors.Default; }
            using (picker)
            {
                if (picker.ShowDialog(this) != DialogResult.OK) return;
                ModSource other;
                if (!AskModFor(c, picker.Picked, out other)) return;
                bool wasOutside = other != null && !space.Mods.Contains(other);
                if (!After(space.AddBlocks(c.Name, picker.Picked, other), c.Name)) return;
                SelectBlocks(picker.Picked);
                Joined(other, wasOutside);
            }
        }

        void RemoveBlocks()
        {
            MenuCategory c = Current();
            if (c == null || c.Fixed || blocks.SelectedItems.Count == 0) return;
            List<string> ids = PickedBlocks();
            int stay;
            if (!After(space.RemoveBlocks(c.Name, ids, out stay), c.Name)) return;
            if (stay > 0)
            {
                Status((stay == 1 ? "One block stays" : stay + " blocks stay") + " in the category: the game or a Workshop mod lists "
                    + (stay == 1 ? "it" : "them") + ", and those are not changed.");
            }
        }

        void CopyBlocks()
        {
            MenuCategory c = Current();
            if (c == null || c.Fixed || blocks.SelectedItems.Count == 0) return;
            List<string> ids = PickedBlocks();
            string from = space.Shown(c);
            using (CategoryPicker picker = new CategoryPicker(space, c, "Copy blocks to another category",
                (ids.Count == 1 ? "The selected block is" : "The " + ids.Count + " selected blocks are") + " added to the category you pick and "
                + (ids.Count == 1 ? "stays" : "stay") + " in \"" + from + "\" as well. A block of one of your mods is listed in that mod. Nothing of the game or of a "
                + "Workshop mod is changed: your mod gets a category of the same name, which is how the game lets a mod add to a category.",
                "Copy the blocks there"))
            {
                if (picker.ShowDialog(this) != DialogResult.OK) return;
                MenuCategory target = space.Find(picker.Picked);
                if (target == null) return;
                int fresh = 0;
                foreach (string id in ids) if (!target.ListedBy.ContainsKey(id)) fresh++;
                string into = space.Shown(target);
                if (fresh == 0)
                {
                    Status("\"" + into.Replace("&", "&&") + "\" has " + (ids.Count == 1 ? "this block" : "these blocks") + " already.");
                    return;
                }
                ModSource other;
                if (!AskModFor(target, ids, out other)) return;
                bool wasOutside = other != null && !space.Mods.Contains(other);
                if (!After(space.AddBlocks(target.Name, ids, other), c.Name)) return;
                SelectBlocks(ids);
                Status((fresh == 1 ? "Copied one block" : "Copied " + fresh + " blocks") + " to \"" + into.Replace("&", "&&") + "\". Not saved yet.");
                Joined(other, wasOutside);
            }
        }

        /// <summary>
        /// The local mods a new category can go into: the ones of the shown menu, then, in a
        /// world's view, the other mods of the mod folders. <paramref name="others"/> says how
        /// many of the second kind there are, at the end of the list.
        /// </summary>
        List<ModSource> NewCategoryChoices(out int others)
        {
            List<ModSource> choices = new List<ModSource>();
            foreach (ModSource m in space.Mods) if (m.Editable) choices.Add(m);
            others = 0;
            foreach (ModSource m in localMods)
            {
                if (!m.Editable || FindByFolder(choices, m.Folder) != null) continue;
                choices.Add(m);
                others++;
            }
            return choices;
        }

        /// <summary>The folder a new mod is made in: the first mod folder that holds mods and is none of Steam's. Null when there is none.</summary>
        string NewModRoot()
        {
            if (settings == null) return null;
            foreach (string folder in settings.ModFolders)
            {
                if (Directory.Exists(folder) && !ModFinder.LooksLikeMod(folder) && !ModFinder.IsWorkshopPath(folder)) return folder;
            }
            return null;
        }

        /// <summary>
        /// Whether a new category behind line <paramref name="at"/> starts out indented: when
        /// it lands among indented lines, so behind one, or between a heading and its first.
        /// </summary>
        bool IndentNewAt(int at)
        {
            if (at < 0) return false;
            if (space.IsIndented(space.Menu[at])) return true;
            return at + 1 < space.Menu.Count && space.IsIndented(space.Menu[at + 1]);
        }

        /// <summary>A new category, empty, or made from the given blocks (Joel: "select a group of blocks from a mod and create a new category from them editing the mods that they are from").</summary>
        void NewCategory(List<string> fromBlocks = null)
        {
            bool from = fromBlocks != null && fromBlocks.Count > 0;
            if (fromBlocks != null && !from) return;
            int others;
            List<ModSource> choices = NewCategoryChoices(out others);
            string root = NewModRoot();
            if (choices.Count == 0 && root == null)
            {
                Tell("There is no mod of your own to put a category into. Use \"Mod folders...\" to add the folder your mods are in.");
                return;
            }
            MenuCategory c = Current();
            int at = c != null && !c.Fixed ? MenuBuilder.IndexOf(space.Menu, c.Name) : -1;
            // A category of a local mod is the likely home of another one.
            ModSource preferred = null;
            if (c != null && c.Editable) preferred = c.Sources()[0];
            // From blocks: each goes into the mod it is from. A mod is asked for only when
            // some are the game's or a Workshop mod's.
            bool needMod = !from || space.NeedsMod(null, fromBlocks);
            string homes = null;
            if (from)
            {
                List<string> names = new List<string>();
                foreach (ModSource m in space.HomesOf(fromBlocks, null)) names.Add(m.Name);
                homes = names.Count > 0 ? Some(names, 6) : null;
            }
            using (NewCategoryForm form = new NewCategoryForm(choices, others, root, at >= 0 ? space.Shown(c) : null, preferred, IndentNewAt(at),
                from ? fromBlocks.Count : 0, needMod, homes))
            {
                if (form.ShowDialog(this) != DialogResult.OK) return;
                ModSource mod = null;
                bool fresh = false;
                if (needMod)
                {
                    mod = form.Mod;
                    fresh = mod == null;
                    if (fresh)
                    {
                        mod = new ModSource();
                        mod.Name = form.NewModName;
                        mod.Folder = Path.Combine(root, form.NewModName);
                        mod.Kind = SourceKind.Local;
                        mod.IsNew = true;
                    }
                }
                bool wasOutside = mod != null && !space.Mods.Contains(mod);
                int before = at >= 0 ? at + 1 : space.Menu.Count;
                string name;
                string problem = from ? space.CreateFrom(fromBlocks, mod, form.ShownText, form.Indented, before, out name)
                                      : space.Create(mod, form.ShownText, form.Indented, before, out name);
                if (!After(problem, name)) return;
                if (wasOutside && !fresh) outside.Add(mod);
                string text;
                if (from)
                {
                    MenuCategory made = space.Find(name);
                    List<string> into = new List<string>();
                    if (made != null) foreach (ModSource m in made.Sources()) into.Add(m.Name);
                    text = "New category \"" + form.ShownText + "\" with " + (fromBlocks.Count == 1 ? "one block" : fromBlocks.Count + " blocks") + ", in " + Some(into, 6) + ". Not saved yet.";
                }
                else text = "New category \"" + form.ShownText + "\" in " + mod.Name + ". Not saved yet. The game hides it until it has a block: use \"Add blocks...\".";
                if (wasOutside && world != null)
                {
                    text = mod.Name + " is not in the mod list of \"" + world.Name + "\": add it to the world in the game, or the new category will not show there.";
                }
                Status(text.Replace("&", "&&"));
            }
        }

        bool SaveAll()
        {
            if (!space.Changed) return true;
            List<CategoryFile> files = space.ChangedFiles();
            Cursor = Cursors.WaitCursor;
            string problem;
            try { problem = space.Save(EditorSettings.BackupFolder, DateTime.Now); }
            finally { Cursor = Cursors.Default; }
            if (problem != null)
            {
                Tell(problem);
                return false;
            }
            outside.Clear();
            string keep = current;
            current = null;
            ShowMenu(keep);
            ShowCategory();
            Status("Saved " + (files.Count == 1 ? files[0].Path : files.Count + " files")
                + ". The files as they were are in the Backups folder. The game reads them when a world is loaded.");
            return true;
        }

        void UndoAll()
        {
            if (!space.Changed) return;
            string keep = current;
            space.UndoAll();
            // A mod that only came into a world's menu with a new category leaves with it.
            foreach (ModSource m in outside) space.Mods.Remove(m);
            if (outside.Count > 0) space.Rebuild();
            outside.Clear();
            current = null;
            ShowMenu(keep);
            ShowCategory();
            Status("The changes were dropped. Nothing was written.");
        }

        /// <summary>Asks about changes that were not saved before they would be lost. False: stay.</summary>
        bool LeaveChanges()
        {
            if (space == null || !space.Changed) return true;
            StringBuilder sb = new StringBuilder("Save the changes?\n");
            int from = Math.Max(0, space.Log.Count - 12);
            if (from > 0) sb.Append("\n...");
            for (int i = from; i < space.Log.Count; i++) sb.Append("\n").Append(space.Log[i]);
            DialogResult answer = MessageBox.Show(this, sb.ToString(), Title, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            if (answer == DialogResult.Cancel) return false;
            if (answer == DialogResult.Yes) return SaveAll();
            space.UndoAll();
            return true;
        }

        void Tell(string text)
        {
            MessageBox.Show(this, text, Title, MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        /// <summary>
        /// Alt with the arrow keys moves the picked category, Alt with Home and End takes it to
        /// the top and bottom, F2 renames, Delete deletes the category or takes the selected
        /// blocks out, Ctrl+S saves. Read here and not in the lists' KeyDown: a list keeps the
        /// arrow keys to itself.
        /// </summary>
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            int step = keyData == (Keys.Alt | Keys.Up) ? -1
                     : keyData == (Keys.Alt | Keys.Down) ? 1
                     : keyData == (Keys.Alt | Keys.Home) ? -2
                     : keyData == (Keys.Alt | Keys.End) ? 2 : 0;
            if (menu != null && menu.Focused)
            {
                if (step != 0) { MoveCurrent(step); return true; }
                if (keyData == Keys.F2 && rename.Enabled) { RenameCategory(); return true; }
                if (keyData == Keys.Delete && deleteCategory.Enabled) { DeleteCategory(); return true; }
            }
            if (files != null && files.Focused)
            {
                if (keyData == (Keys.Control | Keys.C)) { CopyFilePaths(); return true; }
                if (keyData == Keys.Enter) { ShowFileInFolder(); return true; }
                if (keyData == (Keys.Control | Keys.A)) { foreach (ListViewItem item in files.Items) item.Selected = true; return true; }
            }
            if (blocks != null && blocks.Focused && keyData == Keys.Delete && removeBlocks.Enabled)
            {
                RemoveBlocks();
                return true;
            }
            if (keyData == (Keys.Control | Keys.S) && save != null && save.Enabled)
            {
                SaveAll();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        // ---------------------------------------------------------------- dragging a line of the menu

        const string DragFormat = "CategoryEditor.Line";
        int dropAt = -1;
        int lastScroll;

        void StartDrag(ItemDragEventArgs e)
        {
            MenuCategory c = Current();
            if (e.Button != MouseButtons.Left || c == null || !c.Editable) return;
            menu.DoDragDrop(new DataObject(DragFormat, "line"), DragDropEffects.Move);
            DropLine(-1);
        }

        void DragOverMenu(DragEventArgs e)
        {
            // Only a line of this list: a file dragged in from elsewhere is refused.
            if (!e.Data.GetDataPresent(DragFormat))
            {
                e.Effect = DragDropEffects.None;
                return;
            }
            e.Effect = DragDropEffects.Move;
            Point p = menu.PointToClient(new Point(e.X, e.Y));
            ScrollWhileDragging(p);
            DropLine(DropIndex(p));
        }

        void DropOnMenu(DragEventArgs e)
        {
            DropLine(-1);
            MenuCategory c = Current();
            if (c == null || !c.Editable || !e.Data.GetDataPresent(DragFormat)) return;
            int at = DropIndex(menu.PointToClient(new Point(e.X, e.Y)));
            string name;
            string problem = space.Move(c.Name, at, out name);
            After(problem, name);
            menu.Focus();
        }

        /// <summary>The line in front of which a drop at this point lands: the upper half of a line means before it, the lower half after it.</summary>
        int DropIndex(Point p)
        {
            int n = menu.Items.Count;
            if (n == 0) return 0;
            int first = menu.TopItem != null ? menu.TopItem.Index : 0;
            for (int i = first; i < n; i++)
            {
                Rectangle r = menu.GetItemRect(i);
                if (p.Y < r.Top + r.Height / 2) return i;
                if (r.Top > menu.ClientSize.Height) return i;
            }
            return n;
        }

        Rectangle LineRect(int at)
        {
            int n = menu.Items.Count;
            if (n == 0) return Rectangle.Empty;
            int y = at < n ? menu.GetItemRect(at).Top : menu.GetItemRect(n - 1).Bottom;
            return new Rectangle(0, y - 1, menu.ClientSize.Width, 3);
        }

        /// <summary>Draws the line that shows where a drop would land, and takes the last one away. -1: no line.</summary>
        void DropLine(int at)
        {
            if (at == dropAt) return;
            if (dropAt >= 0)
            {
                menu.Invalidate(LineRect(dropAt));
                menu.Update();
            }
            dropAt = at;
            if (at < 0) return;
            using (Graphics g = menu.CreateGraphics())
            using (Brush brush = new SolidBrush(SystemColors.Highlight))
            {
                g.FillRectangle(brush, LineRect(at));
            }
        }

        /// <summary>Scrolls the list by a line while the pointer is held at its upper or lower edge.</summary>
        void ScrollWhileDragging(Point p)
        {
            int n = menu.Items.Count;
            if (n == 0 || menu.TopItem == null) return;
            int now = Environment.TickCount;
            if (unchecked(now - lastScroll) < 70) return;
            int top = menu.TopItem.Index;
            Rectangle r = menu.GetItemRect(top);
            int to = -1;
            if (p.Y < r.Top + r.Height / 2)
            {
                to = top - 1;
            }
            else if (p.Y > menu.ClientSize.Height - r.Height)
            {
                int last = top;
                while (last + 1 < n && menu.GetItemRect(last + 1).Bottom <= menu.ClientSize.Height) last++;
                to = last + 1;
            }
            if (to < 0 || to >= n) return;
            lastScroll = now;
            DropLine(-1);
            menu.EnsureVisible(to);
        }

        // ---------------------------------------------------------------- the bar's buttons

        void EditModFolders()
        {
            if (!LeaveChanges()) return;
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
            if (!LeaveChanges()) return;
            using (FolderBrowserDialog dialog = new FolderBrowserDialog())
            {
                dialog.Description = "Pick the game's Content folder (...\\steamapps\\common\\SpaceEngineers\\Content)";
                dialog.ShowNewFolderButton = false;
                if (Directory.Exists(settings.GameContent)) dialog.SelectedPath = settings.GameContent;
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                string folder = NormalGameFolder(dialog.SelectedPath);
                if (folder == null)
                {
                    Tell("That folder does not hold the game's files: there is no Data\\BlockCategories.sbc in it.");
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
