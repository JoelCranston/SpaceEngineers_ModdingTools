using System;
using System.Collections.Generic;
using System.Windows.Forms;
using CategoryEditor.Ui;

namespace CategoryEditor
{
    static class Program
    {
        /// <summary>
        /// Without arguments the program uses what it remembered. Arguments, for a shortcut
        /// or a try-out:
        ///   --game [Content folder]   --mods [mod or folder of mods] (may be given more than once)
        ///   --world [a world's folder]  (show the menu of that world)   --local  (show all local mods)
        ///   --saves [folder with the worlds]   --workshop [folder with the Workshop mods]
        ///   --select [a category's name in the files, or the text the menu shows]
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
                else if (a == "--world" && next != null) { options.World = next; i++; }
                else if (a == "--saves" && next != null) { options.Saves = next; i++; }
                else if (a == "--workshop" && next != null) { options.Workshop = next; i++; }
                else if (a == "--select" && next != null) { options.Select = next; i++; }
                else if (a == "--local") options.Local = true;
                else if (a == "--no-settings") options.NoSettings = true;
            }
            Application.Run(new MainForm(options));
        }
    }

    sealed class StartOptions
    {
        public string Game;
        public readonly List<string> Mods = new List<string>();
        public string World;
        public string Saves;
        public string Workshop;
        public string Select;
        public bool Local;
        public bool NoSettings;
    }
}
