using Quviai.Rhino.UI;
using Rhino;
using Rhino.Commands;

namespace Quviai.Rhino
{
    /// <summary>Opens the QUVIAI panel (command: Quviai).</summary>
    [System.Runtime.InteropServices.Guid("2d8f6b1e-93c4-4f7a-8e25-b0c7d1a4e6f8")]
    public sealed class QuviaiCommand : Command
    {
        public override string EnglishName => "Quviai";

        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            global::Rhino.UI.Panels.OpenPanel(typeof(QuviaiPanel).GUID);
            return Result.Success;
        }
    }
}
