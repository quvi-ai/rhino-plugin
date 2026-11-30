using System.IO;
using System.Reflection;

namespace Quviai.Rhino.UI
{
    internal static class Icons
    {
        private static Stream? Resource(string name) =>
            Assembly.GetExecutingAssembly().GetManifestResourceStream("Quviai.Rhino." + name);

        /// <summary>Panel tab icon (System.Drawing.Icon is what Panels.RegisterPanel expects).</summary>
        public static System.Drawing.Icon? PanelIcon()
        {
            try
            {
                using var s = Resource("icon.ico");
                return s == null ? null : new System.Drawing.Icon(s);
            }
            catch
            {
                return null;
            }
        }

        public static Eto.Drawing.Bitmap? Logo()
        {
            try
            {
                using var s = Resource("icon.png");
                return s == null ? null : new Eto.Drawing.Bitmap(s);
            }
            catch
            {
                return null;
            }
        }
    }
}
