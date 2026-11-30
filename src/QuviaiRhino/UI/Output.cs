using System;
using System.IO;
using System.Linq;

namespace Quviai.Rhino.UI
{
    /// <summary>Results are saved under Documents/QUVIAI so nothing is lost if a window is closed.</summary>
    internal static class Output
    {
        public static string Folder
        {
            get
            {
                var docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                if (string.IsNullOrEmpty(docs)) docs = Path.GetTempPath();
                var dir = Path.Combine(docs, "QUVIAI");
                Directory.CreateDirectory(dir);
                return dir;
            }
        }

        public static string Save(byte[] bytes, string kind, string hint, string? extension = null)
        {
            var ext = extension ?? Sniff(bytes);
            var safe = new string((hint ?? "").Where(c => char.IsLetterOrDigit(c) || c == '-' || c == '_' || c == ' ').ToArray())
                .Trim().Replace(' ', '-');
            if (safe.Length > 40) safe = safe.Substring(0, 40);
            var name = $"{DateTime.Now:yyyyMMdd-HHmmss}-{kind}{(safe.Length > 0 ? "-" + safe : "")}{ext}";
            var path = Path.Combine(Folder, name);
            File.WriteAllBytes(path, bytes);
            return path;
        }

        private static string Sniff(byte[] b)
        {
            if (b.Length > 8 && b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47) return ".png";
            if (b.Length > 3 && b[0] == 0xFF && b[1] == 0xD8) return ".jpg";
            if (b.Length > 12 && b[0] == (byte)'R' && b[1] == (byte)'I' && b[2] == (byte)'F' && b[3] == (byte)'F'
                && b[8] == (byte)'W' && b[9] == (byte)'E' && b[10] == (byte)'B' && b[11] == (byte)'P') return ".webp";
            return ".png";
        }
    }
}
