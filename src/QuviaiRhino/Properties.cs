using System.Runtime.InteropServices;
using Rhino.PlugIns;

// Rhino identifies a plug-in by the assembly-level GUID (not an attribute on the PlugIn class).
// Never change this value: it is the plug-in's identity for settings, panels and the Package Manager.
[assembly: Guid("5b7e1f2c-4a1d-4c55-9a0e-3c2f6a9d8e71")]

[assembly: PlugInDescription(DescriptionType.Organization, "Quick Vision Studios")]
[assembly: PlugInDescription(DescriptionType.WebSite, "https://quvi.ai")]
[assembly: PlugInDescription(DescriptionType.Email, "support@quvi.ai")]
[assembly: PlugInDescription(DescriptionType.Icon, "Quviai.Rhino.icon.ico")]
