using System;
using System.Diagnostics;
using System.IO;
using Eto.Drawing;
using Eto.Forms;

namespace Quviai.Rhino.UI
{
    /// <summary>Shows a finished render with Save As / Show in folder actions.</summary>
    internal sealed class ResultWindow : Form
    {
        public ResultWindow(byte[] imageBytes, string savedPath, string? prompt, string libraryUrl)
        {
            Title = "QUVIAI render";
            ClientSize = new Size(960, 640);
            Resizable = true;
            Minimizable = true;

            Image? image = null;
            try
            {
                using var ms = new MemoryStream(imageBytes);
                image = new Bitmap(ms);
            }
            catch
            {
                // WebP may not be decodable on every platform; the file is still saved.
            }

            var saveAs = new Button { Text = "Save as…" };
            var reveal = new Button { Text = "Show in folder" };
            var library = new Button { Text = "Edit in QUVIAI library →" };
            library.Click += (s, e) => Quviai.Rhino.Api.GoogleLogin.OpenBrowser(libraryUrl);
            saveAs.Click += (s, e) =>
            {
                using var dlg = new SaveFileDialog { FileName = Path.GetFileName(savedPath), Title = "Save render" };
                dlg.Filters.Add(new FileFilter("Image", Path.GetExtension(savedPath)));
                if (dlg.ShowDialog(this) == DialogResult.Ok && !string.IsNullOrEmpty(dlg.FileName))
                    File.Copy(savedPath, dlg.FileName, overwrite: true);
            };
            reveal.Click += (s, e) => RevealInFolder(savedPath);

            Content = new TableLayout
            {
                Padding = new Padding(10),
                Spacing = new Size(6, 6),
                Rows =
                {
                    new TableRow(image != null
                        ? new ImageView { Image = image }
                        : (Control)new Label { Text = "Preview not available on this system. The image was saved to:\n" + savedPath, Wrap = WrapMode.Word })
                    { ScaleHeight = true },
                    new TableRow(new Label
                    {
                        Text = string.IsNullOrEmpty(prompt) ? savedPath : prompt + "\n" + savedPath,
                        Wrap = WrapMode.Word, TextColor = Colors.Gray,
                    }),
                    new TableRow(new StackLayout { Orientation = Orientation.Horizontal, Spacing = 6, Items = { saveAs, reveal, library } }),
                },
            };
        }

        private static void RevealInFolder(string path)
        {
            try
            {
                if (OperatingSystem.IsWindows())
                    Process.Start("explorer.exe", "/select,\"" + path + "\"");
                else if (OperatingSystem.IsMacOS())
                    Process.Start("open", "-R \"" + path + "\"");
            }
            catch
            {
                // best effort
            }
        }
    }
}
