using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows.Markup;

[assembly: InternalsVisibleTo("UiPath.Database.Tests")]
[assembly: InternalsVisibleTo("UiPath.Database.Activities.API.Tests")]
// The connection dialog applies the same FIPS mode rule as the runtime (DatabaseProviders.Allowed, EnsureAllowedInFipsMode).
[assembly: InternalsVisibleTo("UiPath.Data.ConnectionUI.Dialog")]
[assembly: XmlnsDefinition("http://schemas.uipath.com/workflow/activities", "UiPath.Database")]
[assembly: ComVisible(false)]
[assembly: Guid("f777d44b-6d3e-41f0-9f98-ef63dca44e7b")]