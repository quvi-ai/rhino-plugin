using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using Rhino;
using Rhino.Display;

namespace Quviai.Rhino.UI
{
    internal static class Capture
    {
        /// <summary>Long edge of the captured viewport image (same as the Blender add-on).</summary>
        public const int LongEdge = 1920;

        /// <summary>
        /// Captures the active viewport (as displayed, without grid/axes) at a long edge of 1920 px and
        /// returns it as base64 JPEG. Must be called on Rhino's UI thread.
        /// </summary>
        public static string ActiveViewBase64(RhinoDoc doc, out string viewName)
        {
            var view = doc.Views.ActiveView ?? throw new InvalidOperationException("No active viewport.");
            viewName = view.ActiveViewport.Name;
            var size = view.ActiveViewport.Size;
            if (size.Width <= 0 || size.Height <= 0) throw new InvalidOperationException("The viewport has no size.");
            var scale = (double)LongEdge / Math.Max(size.Width, size.Height);

            var capture = new ViewCapture
            {
                Width = Math.Max(1, (int)Math.Round(size.Width * scale)),
                Height = Math.Max(1, (int)Math.Round(size.Height * scale)),
                ScaleScreenItems = false,
                DrawAxes = false,
                DrawGrid = false,
                DrawGridAxes = false,
                TransparentBackground = false,
            };
            using var bmp = capture.CaptureToBitmap(view) ?? throw new InvalidOperationException("Viewport capture failed.");
            return Convert.ToBase64String(ToJpeg(bmp, 92));
        }

        private static byte[] ToJpeg(Bitmap bmp, long quality)
        {
            using var ms = new MemoryStream();
            ImageCodecInfo? jpeg = null;
            foreach (var c in ImageCodecInfo.GetImageEncoders())
                if (c.FormatID == ImageFormat.Jpeg.Guid) jpeg = c;
            if (jpeg != null)
            {
                using var p = new EncoderParameters(1);
                p.Param[0] = new EncoderParameter(Encoder.Quality, quality);
                bmp.Save(ms, jpeg, p);
            }
            else
            {
                bmp.Save(ms, ImageFormat.Png);
            }
            return ms.ToArray();
        }
    }
}
