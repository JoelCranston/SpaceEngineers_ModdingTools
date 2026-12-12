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

        protected static void Details(ListView list, bool ticks, params string[] columns)
        {
            list.View = View.Details;
            list.CheckBoxes = ticks;
            list.FullRowSelect = true;
            list.HideSelection = false;
            list.ShowItemToolTips = true;
            list.HeaderStyle = ColumnHeaderStyle.Nonclickable;
            foreach (string column in columns) list.Columns.Add(column);
        }
    }

    /// <summary>"Classes...": every blueprint class there is, to tick the ones a block or an item is to be in.</summary>
    sealed class ClassPicker : DialogBase
    {
        readonly ListView list = new ListView();
        public readonly List<string> Picked = new List<string>();

        public ClassPicker(World world, IList<string> current, Suggestion proposal, string forWhat) : base("Blueprint classes", 96, 36)
        {
            AddText("Tick the classes " + forWhat + " is to be in. A block that makes things, like an assembler, shows a tab for each "
                + "class it offers and lists the class's blueprints on it. One class is the rule. With no tick the mod gets no entry, "
                + "and the block or item is on no tab."
                + (proposal != null && proposal.Has ? "\nProposed: " + Suggester.Join(proposal.Classes) + ". " + proposal.Why : ""));

            Details(list, true, "Class", "Tab", "Offered by", "Game's blocks", "Game's items");
            list.MultiSelect = false;
            list.Resize += delegate { MainForm.FitColumns(list, 20, 16, 44, 10, 10); };

            List<string> shown = new List<string>();
            foreach (ClassLine line in Browse.Classes(world))
            {
                shown.Add(line.Subtype);
                ListViewItem item = new ListViewItem(new[]
                {
                    line.Subtype + (line.FromMod ? "  (the mod's)" : ""),
                    line.Tab,
                    line.UsedBy.Length > 0 ? line.UsedBy : "No block: it is on no tab",
                    line.Blocks > 0 ? line.Blocks.ToString() : "",
                    line.Items > 0 ? line.Items.ToString() : ""
                });
                item.Tag = line.Subtype;
                item.Checked = current.Contains(line.Subtype);
                item.ToolTipText = world.ClassLabel(line.Subtype);
                if (line.UsedBy.Length == 0) item.ForeColor = MainForm.OffText;
                if (proposal != null && Array.IndexOf(proposal.Classes, line.Subtype) >= 0)
                {
                    item.BackColor = MainForm.NewBack;
                    item.ForeColor = MainForm.NewText;
                }
                list.Items.Add(item);
            }
            // A class the entries name that nobody has: shown, so it can be unticked.
            foreach (string cls in current)
            {
                if (shown.Contains(cls)) continue;
                ListViewItem item = new ListViewItem(new[] { cls, "", "No class of this name: the game drops the entry", "", "" });
                item.Tag = cls;
                item.Checked = true;
                item.ForeColor = MainForm.BadText;
                list.Items.Add(item);
            }
            AddFill(list);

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
            Shown += delegate
            {
                ListViewItem first = null;
                foreach (ListViewItem item in list.Items)
                {
                    if (item.Checked || (first == null && item.BackColor == MainForm.NewBack)) { first = item; if (item.Checked) break; }
                }
                if (first == null && list.Items.Count > 0) first = list.Items[0];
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

    /// <summary>"Check all mods": what was found, with a tick for each mod to fix.</summary>
    sealed class CheckAllForm : DialogBase
    {
        readonly ListView list = new ListView();
        readonly List<ClassFinding> findings;
        public readonly List<ClassFinding> Picked = new List<ClassFinding>();

        public CheckAllForm(List<ClassFinding> findings, GameData game, GameClasses classes) : base("Check all mods", 88, 30)
        {
            this.findings = findings;
            AddText("These blocks and items of your mods are in no blueprint class, so no assembler or other production block lists "
                + "them. A tick gives each the class the game's own blocks of its type and size are in: Large Blocks or Small Blocks "
                + "for a block. To choose yourself, or to leave one without on purpose, open the mod.");

            Details(list, true, "Mod", "Found", "Class", "Blocks and items");
            list.Resize += delegate { MainForm.FitColumns(list, 18, 22, 18, 42); };
            Suggester suggester = new Suggester(game, classes);
            foreach (ClassFinding f in findings)
            {
                World world = new World(game, classes, f.Mod);
                ClassSheet sheet = ClassSheet.Build(f.Mod, game, classes, suggester);
                List<string> into = new List<string>();
                foreach (ClassRow row in sheet.Rows)
                {
                    if (row.State != ClassState.Missing) continue;
                    foreach (string cls in row.Suggestion.Classes) if (!into.Contains(cls)) into.Add(cls);
                }
                string what = f.Keys.Count == 1 ? "1 without a blueprint class" : f.Keys.Count + " without a blueprint class";
                ListViewItem item = new ListViewItem(new[] { f.Mod.Name, what, string.Join(", ", into.ToArray()), world.Names(f.Keys, 8) });
                item.Checked = true;
                item.ToolTipText = world.Names(f.Keys, 40);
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

    /// <summary>
    /// "Files...": the mod's files that have blueprint class entries, each with its whole
    /// path, which can be copied, and a button that shows the file in its folder.
    /// </summary>
    sealed class FilesForm : DialogBase
    {
        readonly ListView list = new ListView();
        readonly TextBox path = new TextBox();

        public FilesForm(ModClasses mod) : base("Files of " + mod.Name, 96, 26)
        {
            AddText("The files of this mod that have blueprint class entries. A new entry is written behind the mod's other entries "
                + "for the same block or item. Without one it goes to the end of the list whose entries are most like the new one, "
                + "and a mod without any list gets the file Data\\BlueprintClassEntries.sbc. Select a file to get its path below, "
                + "where it can be selected and copied.");

            Details(list, false, "File", "Entries", "Notes \"on purpose\"", "Problem");
            list.MultiSelect = false;
            list.Resize += delegate { MainForm.FitColumns(list, 62, 9, 13, 16); };
            foreach (ClassDocument doc in mod.Files)
            {
                if (doc.Sections.Count == 0 && doc.Notes.Count == 0) continue;
                ListViewItem item = new ListViewItem(new[] { doc.Path, doc.Entries.Count.ToString(), doc.Notes.Count > 0 ? doc.Notes.Count.ToString() : "", doc.Problem ?? "" });
                item.Tag = doc.Path;
                item.ToolTipText = doc.Path;
                if (doc.Problem != null) item.ForeColor = MainForm.BadText;
                list.Items.Add(item);
            }
            AddFill(list);

            path.ReadOnly = true;
            path.Dock = DockStyle.Fill;
            path.Margin = new Padding(0, Em(0.4), 0, 0);
            path.Text = mod.Mod.Folder;
            AddControl(path);
            list.SelectedIndexChanged += delegate
            {
                if (list.SelectedItems.Count > 0) path.Text = (string)list.SelectedItems[0].Tag;
            };

            Button close = AddButton("Close", null);
            close.DialogResult = DialogResult.OK;
            AddButton("Show in folder", delegate { ShowInFolder(path.Text); });
            AddButton("Copy path", delegate
            {
                try { Clipboard.SetText(path.Text); }
                catch (Exception) { }
            });
            AcceptButton = close;
            CancelButton = close;
            Shown += delegate
            {
                if (list.Items.Count > 0) list.Items[0].Selected = true;
                list.Focus();
            };
        }

        void ShowInFolder(string what)
        {
            try
            {
                if (File.Exists(what)) Process.Start("explorer.exe", "/select,\"" + what + "\"");
                else if (Directory.Exists(what)) Process.Start(what);
            }
            catch (Exception e)
            {
                MessageBox.Show(this, "Could not open " + what + "\n" + e.Message, MainForm.Title, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }
    }

    /// <summary>"Mod folders...": the folders that are looked through for mods.</summary>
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
