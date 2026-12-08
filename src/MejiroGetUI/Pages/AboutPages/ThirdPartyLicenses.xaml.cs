using System.Collections.ObjectModel;
using MejiroGetUI.Core.Data;
using MejiroGetUI.Core.Tools;
using Microsoft.UI.Xaml.Controls;

// To learn more about WinUI, the WinUI project structure,
// and more about our project templates, see: http://aka.ms/winui-project-info.

namespace MejiroGetUI.Interface.Pages.AboutPages
{
    /// <summary>
    /// An empty page that can be used on its own or navigated to within a Frame.
    /// </summary>
    ///
    public class LibraryLicense
    {
        public string Name { get; set; } = "";
        public string License { get; set; } = "";
        public Uri? LicenseURL { get; set; }
        public string HomepageText { get; set; } = "";
        public Uri? HomepageUrl { get; set; }
    }

    public sealed partial class ThirdPartyLicenses : Page
    {
        public ObservableCollection<LibraryLicense> Licenses = [];

        public ThirdPartyLicenses()
        {
            InitializeComponent();
            foreach (ThirdPartyComponent component in ThirdPartyNotices.Load())
            {
                Uri? sourceUrl = Uri.TryCreate(component.Source, UriKind.Absolute, out Uri? url)
                    ? url
                    : null;
                Licenses.Add(
                    new LibraryLicense
                    {
                        Name = component.Name,
                        License = component.License,
                        LicenseURL = null,
                        HomepageUrl = sourceUrl,
                        HomepageText = CoreTools.Translate("{0} homepage", component.Name),
                    }
                );
            }
        }
    }
}
