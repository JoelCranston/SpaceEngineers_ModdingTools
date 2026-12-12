using System;
using System.Collections.Generic;
using System.Windows.Forms;
using VariantGroupEditor.Core;
using VariantGroupEditor.Ui;

namespace VariantGroupEditor
{
    static class Program
    {
        /// <summary>
        /// Without arguments the program uses what it remembered. Arguments, for a shortcut
        /// or a try-out:
        ///   --game [Content folder]   --mods [mod or folder of mods] (may be given more than once)
        ///   --select [Mod/Group]      --check   (opens "Check all mods" at once)
        ///   --no-settings             (remember nothing, read nothing remembered)
        /// </summary>
        [STAThread]
        static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            StartOptions options = new StartOptions();
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                string next = i + 1 < args.Length ? args[i + 1] : null;
                if (a == "--game" && next != null) { options.Game = next; i++; }
                else if (a == "--mods" && next != null) { options.Mods.Add(next); i++; }
                else if (a == "--select" && next != null) { options.Select = next; i++; }
                else if (a == "--check") options.Check = true;
                else if (a == "--no-settings") options.NoSettings = true;
            }
            Application.Run(new MainForm(options));
        }
    }

    sealed class StartOptions
    {
        public string Game;
        public readonly List<string> Mods = new List<string>();
        public string Select;
        public bool Check;
        public bool NoSettings;
    }
}
