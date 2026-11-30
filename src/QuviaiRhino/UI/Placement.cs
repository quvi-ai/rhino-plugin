using System;
using System.Collections.Generic;
using System.Linq;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace Quviai.Rhino.UI
{
    /// <summary>Imports a generated .glb and places it on the ground at the centre of the active view, selected.</summary>
    internal static class Placement
    {
        public static bool ImportOnGround(RhinoDoc doc, string path)
        {
            var before = new HashSet<Guid>(doc.Objects.Select(o => o.Id));
            bool ok;
            try { ok = doc.Import(path); }
            catch { ok = false; }
            if (!ok) return false;

            var added = doc.Objects.Where(o => !before.Contains(o.Id)).ToList();
            if (added.Count == 0) return true;

            var bb = BoundingBox.Empty;
            foreach (var o in added) bb.Union(o.Geometry.GetBoundingBox(true));
            if (!bb.IsValid) return true;

            var xf = Transform.Identity;
            // glTF is in metres. If the importer did not convert to model units, a ~1 m object would look
            // ~1 model unit (e.g. 1 mm) big: scale it to real size.
            var toMeters = RhinoMath.UnitScale(doc.ModelUnitSystem, UnitSystem.Meters);
            var sizeMeters = bb.Diagonal.Length * toMeters;
            if (sizeMeters > 0 && sizeMeters < 0.05 && doc.ModelUnitSystem != UnitSystem.Meters)
            {
                var s = RhinoMath.UnitScale(UnitSystem.Meters, doc.ModelUnitSystem);
                xf = Transform.Scale(new Point3d(bb.Center.X, bb.Center.Y, bb.Min.Z), s) * xf;
                bb.Transform(Transform.Scale(new Point3d(bb.Center.X, bb.Center.Y, bb.Min.Z), s));
            }

            // Bottom centre of the object → point where the view looks at, on the construction plane (z = 0).
            var target = doc.Views.ActiveView?.ActiveViewport.CameraTarget ?? Point3d.Origin;
            var dest = new Point3d(target.X, target.Y, 0);
            var from = new Point3d(bb.Center.X, bb.Center.Y, bb.Min.Z);
            xf = Transform.Translation(dest - from) * xf;

            doc.Objects.UnselectAll();
            foreach (var o in added)
            {
                doc.Objects.Transform(o.Id, xf, true);
            }
            foreach (var o in doc.Objects.Where(o => !before.Contains(o.Id)))
                o.Select(true);
            doc.Views.Redraw();
            return true;
        }
    }
}
