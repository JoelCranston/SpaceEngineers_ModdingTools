using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace VariantGroupEditor.Core
{
    /// <summary>
    /// Writes a change into a mod's file. Before that it saves a copy of the file outside
    /// the mod (a copy inside the mod would be uploaded with it, and one named .sbc inside
    /// Data would be read by the game), checks that the file is still the one that was read,
    /// and checks that the changed text reads back as wanted.
    /// </summary>
    public static class Saver
    {
        /// <summary>Sets a group's blocks. Gives back null, or what went wrong. Nothing is written when something is wrong.</summary>
        public static string SetBlocks(ModGroup target, IList<BlockId> blocks, IList<BlockId> leftOut,
            string backupFolder, DateTime now)
        {
            SbcDocument doc = target.File;
            try
            {
                SbcDocument onDisk = SbcDocument.Load(doc.Path);
                if (!string.Equals(onDisk.Text, doc.Text, StringComparison.Ordinal))
                {
                    return "The file changed since it was read. Scan again first.\n" + doc.Path;
                }
                string text = doc.WithBlocks(target.Group, blocks, leftOut);
                string problem = SbcDocument.Check(text, target.Group.Subtype, blocks, leftOut);
                if (problem != null) return problem + "\nNothing was written.";
                if (string.Equals(text, doc.Text, StringComparison.Ordinal)) return null;
                Backup(target.Mod, doc.Path, backupFolder, now);
                File.WriteAllBytes(doc.Path, doc.Encode(text));
                return null;
            }
            catch (IOException e) { return e.Message; }
            catch (UnauthorizedAccessException e) { return e.Message; }
        }

        /// <summary>Adds a group to a mod, in its file of groups or in a new one. Null, or what went wrong.</summary>
        public static string AddGroup(ModData mod, string subtype, string icon, string displayName, string description,
            IList<BlockId> blocks, string backupFolder, DateTime now)
        {
            subtype = (subtype ?? "").Trim();
            if (subtype.Length == 0) return "The group needs a name.";
            if (mod.Find(subtype) != null) return "The mod already has a group named " + subtype + ".";
            if (blocks == null) blocks = new List<BlockId>();
            try
            {
                string path = mod.FileForNewGroup();
                SbcDocument doc;
                bool existed = File.Exists(path);
                if (existed)
                {
                    doc = SbcDocument.Load(path);
                }
                else
                {
                    doc = SbcDocument.Parse(SbcDocument.NewFileText());
                    doc.Path = path;
                }
                string text = doc.WithNewGroup(SbcDocument.GroupLines(subtype, icon, displayName, description, blocks));
                string problem = SbcDocument.Check(text, subtype, blocks, null);
                if (problem != null) return problem + "\nNothing was written.";
                if (existed) Backup(mod, path, backupFolder, now);
                else Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllBytes(path, doc.Encode(text));
                return null;
            }
            catch (IOException e) { return e.Message; }
            catch (UnauthorizedAccessException e) { return e.Message; }
            catch (InvalidDataException e) { return e.Message; }
        }

        /// <summary>
        /// Takes a group out of its file, after a copy of the file was saved. Null, or what went
        /// wrong. A group of the game that it replaced is then the game's own again.
        /// </summary>
        public static string RemoveGroup(ModGroup target, string backupFolder, DateTime now)
        {
            SbcDocument doc = target.File;
            try
            {
                SbcDocument onDisk = SbcDocument.Load(doc.Path);
                if (!string.Equals(onDisk.Text, doc.Text, StringComparison.Ordinal))
                {
                    return "The file changed since it was read. Scan again first.\n" + doc.Path;
                }
                string text = doc.WithoutGroup(target.Group);
                string problem = doc.CheckRemoved(text, target.Group);
                if (problem != null) return problem + "\nNothing was written.";
                Backup(target.Mod, doc.Path, backupFolder, now);
                File.WriteAllBytes(doc.Path, doc.Encode(text));
                return null;
            }
            catch (IOException e) { return e.Message; }
            catch (UnauthorizedAccessException e) { return e.Message; }
        }

        /// <summary>Where the copy of a file goes: [backups]\[mod]\[date and time] [path within the mod, with _ for \].</summary>
        public static string BackupPath(string backupFolder, string modFolder, string file, DateTime now)
        {
            string root = modFolder.TrimEnd('\\', '/');
            string mod = root.Substring(root.LastIndexOfAny(new[] { '\\', '/' }) + 1).Replace(':', '_');
            string within;
            if (file.StartsWith(root, StringComparison.OrdinalIgnoreCase) && file.Length > root.Length)
            {
                within = file.Substring(root.Length).TrimStart('\\', '/');
            }
            else
            {
                within = file.Substring(file.LastIndexOfAny(new[] { '\\', '/' }) + 1);
            }
            within = within.Replace('\\', '_').Replace('/', '_').Replace(':', '_');
            string stamp = now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            return Path.Combine(Path.Combine(backupFolder, mod), stamp + " " + within);
        }

        static void Backup(ModData mod, string file, string backupFolder, DateTime now)
        {
            string to = BackupPath(backupFolder, mod.Folder, file, now);
            Directory.CreateDirectory(Path.GetDirectoryName(to));
            int n = 1;
            string free = to;
            while (File.Exists(free)) free = to + " (" + (++n).ToString(CultureInfo.InvariantCulture) + ")";
            File.Copy(file, free);
        }
    }
}
