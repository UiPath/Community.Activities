using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows.Markup;
using UiPath.Database.Activities;

[assembly: InternalsVisibleTo("UiPath.Database.Tests")]
// Read by RuntimeTelemetryService to choose the handler that prepares the telemetry of this package.
[assembly: AssemblyMetadata("RuntimeActivityTelemetryHandler", "UiPath.Database.Activities." + nameof(DatabaseActivityTelemetryHandler))]
[assembly: XmlnsDefinition("http://schemas.uipath.com/workflow/activities", "UiPath.Database.Activities")]
[assembly: ComVisible(false)]
[assembly: Guid("89e31880-9fa8-484f-a6a3-404031a11275")]


