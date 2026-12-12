using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using CategoryEditor.Core;
using VariantGroupEditor.Core;

namespace CategoryEditor.Ui
{
    /// <summary>
    /// Shared layout of the small windows: a content area and a row of buttons at the lower
    /// right. The same as the Variant Group Editor's, so the two programs look alike.
    /// </summary>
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
            MinimumSize = new Size(Em(Math.Min(40, widthEm)), Em(Math.Min(20, heightEm)));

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
            // A category's text may have "&" in it, which a label would take as the mark of a shortcut key.
            label.UseMnemonic = false;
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

        /// <summary>A control that is as high as it needs to be, in a row of its own.</summary>
        protected void AddLine(Control control)
        {
            control.Dock = DockStyle.Fill;
            control.Margin = new Padding(0, 0, 0, Em(0.7));
            MainForm.AddRow(Body, control);
            Body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        }

        protected void AddFill(Control control)
        {
            control.Dock = DockStyle.Fill;
            MainForm.AddRow(Body, control);
            Body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        }

        /// <summary>Takes up what is left of a window whose rows are all as high as they must be.</summary>
        protected void AddRest()
        {
            AddFill(new Label());
        }
    }

    /// <summary>Asks for the text the menu shows for a category.</summary>
    sealed class RenameForm : DialogBase
    {
        readonly TextBox box = new TextBox();

        public RenameForm(string shown, string nameInFiles) : base("Rename category", 50, 12)
        {
            AddText("The text the build menu shows for this category:");
            box.Text = shown;
            AddLine(box);
            Label hint = AddText("Only the text changes. The category keeps its place in the menu and its name in the files (" + nameInFiles + ").");
            hint.ForeColor = Color.FromArgb(130, 130, 130);
            AddRest();

            Button cancel = AddButton("Cancel", null);
            cancel.DialogResult = DialogResult.Cancel;
            Button ok = AddButton("Rename", delegate { if (ShownText.Length > 0) DialogResult = DialogResult.OK; });
            AcceptButton = ok;
            CancelButton = cancel;
            Shown += delegate { box.Focus(); box.SelectAll(); };
        }

        public string ShownText { get { return box.Text.Trim(); } }
    }

    /// <summary>Asks for a new category's text and the local mod it goes into, which may be a mod that is made for it.</summary>
    sealed class NewCategoryForm : DialogBase
    {
        readonly TextBox box = new TextBox();
        readonly ComboBox mods = new ComboBox();
        readonly TextBox modName = new TextBox();
        readonly CheckBox indented = new CheckBox();
        readonly bool needMod;
        readonly Label modNameLabel;
        readonly List<ModSource> choices;
        readonly string newModRoot;

        /// <param name="choices">The local mods, the ones of the shown menu first.</param>
        /// <param name="outside">How many of them, counted from the end, are not part of the shown menu.</param>
        /// <param name="newModRoot">The folder a new mod is made in, or null when there is none to make it in.</param>
        public NewCategoryForm(List<ModSource> choices, int outside, string newModRoot, string behind, ModSource preferred, bool indent,
            int blocks = 0, bool needMod = true, string homes = null)
            : base(blocks > 0 ? "New category from blocks" : "New category", 56, 24)
        {
            this.choices = choices;
            this.newModRoot = newModRoot;
            this.needMod = needMod;

            if (blocks > 0)
            {
                AddText((blocks == 1 ? "The selected block is" : "The " + blocks + " selected blocks are") + " put into a new category. "
                    + (blocks == 1 ? "It stays" : "They stay") + " in the categories that have " + (blocks == 1 ? "it" : "them") + " now."
                    + (homes != null ? " Written into the mod" + (homes.IndexOf(',') >= 0 || homes.IndexOf(" and ", StringComparison.Ordinal) >= 0 ? "s" : "")
                        + " the blocks are from: " + homes + "." : ""));
            }
            AddText("The text the build menu shows for the new category:");
            AddLine(box);
            indented.Text = "Indented, like the game's sub-categories (three blanks in front of the text)";
            indented.AutoSize = true;
            indented.Checked = indent;
            indented.UseMnemonic = false;
            AddLine(indented);

            Label modText = AddText(blocks > 0
                ? "The mod for the blocks that are not from a mod of your own (the game's, a Workshop mod's). Only your own mods are offered:"
                : "The mod it is written into. Only your own mods are offered, never one from the Workshop:");
            mods.DropDownStyle = ComboBoxStyle.DropDownList;
            mods.MaxDropDownItems = 24;
            for (int i = 0; i < choices.Count; i++)
            {
                mods.Items.Add(choices[i].Name + (i >= choices.Count - outside ? "   (not in this world's mod list)" : ""));
            }
            if (newModRoot != null) mods.Items.Add("A new mod...");
            AddLine(mods);

            modNameLabel = AddText("Name of the new mod. It becomes a folder in " + (newModRoot ?? "") + ":");
            modName.Text = "MyCategories";
            AddLine(modName);

            if (!needMod)
            {
                // Every block has its own mod: there is nothing to pick.
                modText.Visible = false;
                mods.Visible = false;
                modNameLabel.Visible = false;
                modName.Visible = false;
            }
            Label hint = AddText((behind != null ? "The category is put behind \"" + behind + "\", the selected line" : "The category is put at the end of the menu")
                + ". Move it afterwards as you like." + (blocks > 0 ? "" : " The game hides a category until it has a block, so add its blocks next."));
            hint.ForeColor = Color.FromArgb(130, 130, 130);
            AddRest();

            int pick = preferred != null ? choices.IndexOf(preferred) : -1;
            if (pick < 0 && mods.Items.Count > 0) pick = 0;
            mods.SelectedIndexChanged += delegate { ShowModName(); };
            if (pick >= 0) mods.SelectedIndex = pick;
            ShowModName();

            Button cancel = AddButton("Cancel", null);
            cancel.DialogResult = DialogResult.Cancel;
            Button ok = AddButton("Make the category", delegate { Accept(); });
            AcceptButton = ok;
            CancelButton = cancel;
            Shown += delegate { box.Focus(); };
        }

        public bool Indented { get { return indented.Checked; } }

        bool NewModPicked { get { return newModRoot != null && mods.SelectedIndex == choices.Count; } }

        void ShowModName()
        {
            modName.Enabled = NewModPicked;
            modNameLabel.Enabled = NewModPicked;
        }

        void Accept()
        {
            if (ShownText.Length == 0) { box.Focus(); return; }
            if (needMod && mods.SelectedIndex < 0) return;
            if (needMod && NewModPicked)
            {
                string name = NewModName;
                if (name.Length == 0 || name.IndexOfAny(System.IO.Path.GetInvalidFileNameChars()) >= 0 || name.EndsWith(".", StringComparison.Ordinal))
                {
                    MessageBox.Show(this, "The new mod's name becomes a folder's name, so it cannot be empty or have signs like \\ / : * ? \" < > | in it.",
                        Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                    modName.Focus();
                    return;
                }
                if (System.IO.Directory.Exists(System.IO.Path.Combine(newModRoot, name)))
                {
                    MessageBox.Show(this, "There is a folder of this name already. Pick the mod from the list, or use another name.",
                        Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                    modName.Focus();
                    return;
                }
            }
            DialogResult = DialogResult.OK;
        }

        public string ShownText { get { return box.Text.Trim(); } }

        /// <summary>The picked mod, or null when a new one is wanted.</summary>
        public ModSource Mod { get { return NewModPicked || mods.SelectedIndex < 0 ? null : choices[mods.SelectedIndex]; } }

        public string NewModName { get { return modName.Text.Trim(); } }
    }

    /// <summary>Picks one of the player's own mods.</summary>
    sealed class ModPicker : DialogBase
    {
        readonly ComboBox mods = new ComboBox();
        readonly List<ModSource> choices;

        public ModPicker(List<ModSource> choices, int outside, string text) : base("Pick a mod of yours", 52, 13)
        {
            this.choices = choices;
            AddText(text);
            mods.DropDownStyle = ComboBoxStyle.DropDownList;
            mods.MaxDropDownItems = 24;
            for (int i = 0; i < choices.Count; i++)
            {
                mods.Items.Add(choices[i].Name + (i >= choices.Count - outside ? "   (not in this world's mod list)" : ""));
            }
            if (mods.Items.Count > 0) mods.SelectedIndex = 0;
            AddLine(mods);
            AddRest();
            Button cancel = AddButton("Cancel", null);
            cancel.DialogResult = DialogResult.Cancel;
            Button ok = AddButton("Use this mod", delegate { if (mods.SelectedIndex >= 0) DialogResult = DialogResult.OK; });
            AcceptButton = ok;
            CancelButton = cancel;
        }

        public ModSource Mod { get { return mods.SelectedIndex < 0 ? null : choices[mods.SelectedIndex]; } }
    }

    /// <summary>Picks the category another one's blocks are put into.</summary>
    sealed class CategoryPicker : DialogBase
    {
        readonly ListView list = new ListView();
        public string Picked;

        public CategoryPicker(Workspace space, MenuCategory moving)
            : this(space, moving, "Merge into another category",
                "The blocks of \"" + space.Shown(moving) + "\" are put into the category you pick, and \"" + space.Shown(moving)
                + "\" is gone from the menu. In the files its entries take the other category's name, which is how a mod adds blocks to a "
                + "category of the game or of another mod.", "Put the blocks there")
        {
        }

        /// <param name="moving">The category the blocks come from, which is not offered.</param>
        public CategoryPicker(Workspace space, MenuCategory moving, string title, string text, string accept) : base(title, 62, 32)
        {
            AddText(text);

            list.View = View.Details;
            list.FullRowSelect = true;
            list.HideSelection = false;
            list.MultiSelect = false;
            list.HeaderStyle = ColumnHeaderStyle.Nonclickable;
            list.Columns.Add("Category");
            list.Columns.Add("From");
            list.Columns.Add("Blocks");
            list.Resize += delegate { MainForm.FitColumns(list, 46, 40, 14); };
            foreach (MenuCategory c in space.Menu)
            {
                if (c.Fixed || c == moving) continue;
                ListViewItem item = new ListViewItem(new[] { space.Line(c), MainForm.From(c), c.Items.Count.ToString() });
                item.Tag = c.Name;
                list.Items.Add(item);
            }
            list.DoubleClick += delegate { Accept(); };
            AddFill(list);

            Button cancel = AddButton("Cancel", null);
            cancel.DialogResult = DialogResult.Cancel;
            Button ok = AddButton(accept, delegate { Accept(); });
            AcceptButton = ok;
            CancelButton = cancel;
        }

        void Accept()
        {
            if (list.SelectedItems.Count == 0) return;
            Picked = (string)list.SelectedItems[0].Tag;
            DialogResult = DialogResult.OK;
        }
    }

    /// <summary>Picks blocks to put into a category: any block of the game or of a mod of the shown menu that the category does not have yet.</summary>
    sealed class BlockPicker : DialogBase
    {
        const int Most = 400;

        readonly TextBox filter = new TextBox();
        readonly ListView list = new ListView();
        readonly Label count;
        readonly List<Entry> all = new List<Entry>();
        public readonly List<string> Picked = new List<string>();

        sealed class Entry
        {
            public string Id, Name, Size, From, Search;
        }

        public BlockPicker(Workspace space, MenuCategory category) : base("Add blocks", 76, 36)
        {
            AddText("Type a part of a block's name, its subtype or its mod. Select one or more blocks: Ctrl or Shift with a click picks several. "
                + "Blocks the category has already are not shown.");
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
            list.Resize += delegate { MainForm.FitColumns(list, 30, 8, 36, 26); };
            list.DoubleClick += delegate { Accept(); };
            AddFill(list);
            count = AddText("");
            count.ForeColor = Color.FromArgb(130, 130, 130);

            // The mods first, the game last: a mod's blocks are what a category of a mod is mostly for.
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            List<ModSource> order = new List<ModSource>(space.Mods);
            if (space.Game != null) order.Add(space.Game);
            foreach (ModSource source in order)
            {
                foreach (BlockInfo info in source.Catalog.InOrder)
                {
                    if (!info.Public) continue;
                    string id = info.Id.ToString();
                    if (!seen.Add(id)) continue;
                    if (category.ListedBy.ContainsKey(id) || category.ListedBy.ContainsKey(info.Id.Subtype)) continue;
                    Entry e = new Entry();
                    e.Id = id;
                    string text;
                    e.Name = source.Catalog.Texts.TryGetValue(info.DisplayName, out text) ? text : space.Text(info.DisplayName);
                    e.Size = info.CubeSize;
                    e.From = source.Name + (source.Kind == SourceKind.Game && info.Dlc.Length > 0 ? ", " + info.Dlc : "");
                    e.Search = (e.Name + " " + e.Id + " " + e.From).ToLowerInvariant();
                    all.Add(e);
                }
            }

            Button cancel = AddButton("Cancel", null);
            cancel.DialogResult = DialogResult.Cancel;
            Button ok = AddButton("Add to the category", delegate { Accept(); });
            AcceptButton = ok;
            CancelButton = cancel;
            filter.TextChanged += delegate { Fill(); };
            Shown += delegate { filter.Focus(); };
            Fill();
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
                ListViewItem item = new ListViewItem(new[] { e.Name, e.Size, e.Id, e.From });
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

    /// <summary>The folders that are looked through for local mods.</summary>
    sealed class FoldersForm : DialogBase
    {
        readonly ListBox list = new ListBox();

        public FoldersForm(IEnumerable<string> folders) : base("Mod folders", 62, 22)
        {
            AddText("Folders that hold your own mods, like the game's Mods folder or the folder you keep your mods in. The folder of a "
                + "single mod works too. Only mods in these folders are changed. Workshop mods need no folder here: a world's menu "
                + "shows them by itself, and they are never changed.");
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
