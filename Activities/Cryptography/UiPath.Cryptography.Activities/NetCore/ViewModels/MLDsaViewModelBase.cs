using System.Activities;
using System.Activities.DesignViewModels;
using System.Activities.ViewModels;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Security;
using UiPath.Cryptography.Activities.Helpers;
using UiPath.Cryptography.Activities.Properties;
using UiPath.Platform.ResourceHandling;

namespace UiPath.Cryptography.Activities.NetCore.ViewModels
{
    /// <summary>
    /// Shared design-time wiring for the ML-DSA sign and verify ViewModels: required path-or-file pairs,
    /// the optional private key password pair and the text encoding dropdown.
    /// </summary>
    [ExcludeFromCodeCoverage]
    public abstract class MLDsaViewModelBase : DesignPropertiesViewModel
    {
        private readonly List<(DesignInArgument<string> Path, DesignInArgument<IResource> Resource, PairedInputToggle<string, IResource> Toggle)> _fileInputs = new();
        private PairedInputToggle<string, SecureString> _passphraseToggle;
        private DesignInArgument<string> _passphrase;
        private DesignInArgument<SecureString> _passphraseSecureString;

        protected MLDsaViewModelBase(IDesignServices services) : base(services)
        {
        }

        public DesignInArgument<bool> ContinueOnError { get; set; } = new DesignInArgument<bool>();

        /// <summary>
        /// Shows a required file input as a path (string) or a file (IResource), with menu actions to switch.
        /// The path wins at run time when both are set.
        /// </summary>
        protected void ConfigureRequiredFileInput(DesignInArgument<string> path, DesignInArgument<IResource> resource, ref int orderIndex)
        {
            path.IsPrincipal = true;
            path.OrderIndex = orderIndex;
            path.Category = Resources.Input;

            resource.IsPrincipal = true;
            resource.OrderIndex = orderIndex;
            resource.Category = Resources.Input;
            orderIndex++;

            var toggle = new PairedInputToggle<string, IResource>(path, resource, Resources.MenuAction_UseFilePath, Resources.MenuAction_UseFile);
            toggle.AfterSwitch = () => ApplyFileInputVisibility(path, resource, toggle);
            toggle.ConfigureMenuActions();
            ApplyFileInputVisibility(path, resource, toggle);
            _fileInputs.Add((path, resource, toggle));
        }

        /// <summary>
        /// Shows the optional private key password as a string or a SecureString, with menu actions to switch.
        /// </summary>
        protected void ConfigureOptionalPassphrase(DesignInArgument<string> passphrase, DesignInArgument<SecureString> passphraseSecureString, ref int orderIndex)
        {
            _passphrase = passphrase;
            _passphraseSecureString = passphraseSecureString;

            passphrase.IsPrincipal = true;
            passphrase.OrderIndex = orderIndex;
            passphrase.Category = Resources.Input;

            passphraseSecureString.IsPrincipal = true;
            passphraseSecureString.OrderIndex = orderIndex;
            passphraseSecureString.Category = Resources.Input;
            orderIndex++;

            _passphraseToggle = new PairedInputToggle<string, SecureString>(
                passphrase, passphraseSecureString, Resources.MenuAction_UsePassphrase, Resources.MenuAction_UseSecurePassphrase)
            {
                AfterSwitch = ApplyPassphraseVisibility,
            };
            _passphraseToggle.ConfigureMenuActions();
            ApplyPassphraseVisibility();
        }

        protected static void ConfigureEncodingDropdown(DesignInArgument<string> encodingProperty, ref int orderIndex)
        {
            var dataSource = EncodingHelpers.ConfigureEncodingDataSource();
            encodingProperty.IsPrincipal = false;
            encodingProperty.OrderIndex = orderIndex++;
            encodingProperty.Category = Resources.Category_Encoding_Name;
            encodingProperty.DataSource = dataSource;
            encodingProperty.Widget = new DefaultWidget { Type = ViewModelWidgetType.Dropdown, Metadata = new Dictionary<string, string>() };
            dataSource.Data = EncodingHelpers.GetAvailableEncodings();
        }

        protected void ConfigureContinueOnError(ref int orderIndex)
        {
            ContinueOnError.IsPrincipal = false;
            ContinueOnError.OrderIndex = orderIndex++;
            ContinueOnError.Category = Resources.Category_Options_Name;
            ContinueOnError.Widget = new DefaultWidget { Type = ViewModelWidgetType.Toggle };
            ContinueOnError.Value = false;
        }

        /// <summary>
        /// Gives every file input registered so far the file picker widget. String paths get NoWrap so the picker
        /// returns the raw path; IResource inputs get the LocalResource wrap their type needs.
        /// </summary>
        protected void ConfigureFileWidgets(params DesignInArgument<string>[] extraStringPaths)
        {
            bool isSupported = WidgetSupportHelper.IsWidgetSupported(Services, nameof(ViewModelWidgetType.LocalResource));
            foreach (var (path, resource, _) in _fileInputs)
            {
                path.Widget = WidgetSupportHelper.BuildLocalResourceWidget(isSupported, applyNoWrap: true);
                resource.Widget = WidgetSupportHelper.BuildLocalResourceWidget(isSupported, applyNoWrap: false);
            }

            foreach (var path in extraStringPaths)
            {
                path.Widget = WidgetSupportHelper.BuildLocalResourceWidget(isSupported, applyNoWrap: true);
            }
        }

        private static void ApplyFileInputVisibility(DesignInArgument<string> path, DesignInArgument<IResource> resource, PairedInputToggle<string, IResource> toggle)
        {
            bool useResource = toggle.UseSecondary;
            path.IsVisible = !useResource;
            path.IsRequired = !useResource;
            resource.IsVisible = useResource;
            resource.IsRequired = useResource;
        }

        private void ApplyPassphraseVisibility()
        {
            bool useSecure = _passphraseToggle.UseSecondary;
            _passphrase.IsVisible = !useSecure;
            _passphraseSecureString.IsVisible = useSecure;
        }
    }
}
