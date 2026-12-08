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
    public sealed partial class AboutMejiroGetUI : Page
    {
        public AboutMejiroGetUI()
        {
            InitializeComponent();
            VersionText.Text = CoreTools.Translate(
                "You have installed MejiroGetUI Version {0}",
                CoreData.VersionName
            );
            DisclaimerBanner.Title = CoreTools.Translate("Disclaimer");
            DisclaimerBanner.Message = CoreTools.Translate(
                "MejiroGetUI is a personal fork of UniGetUI (originally developed by Devolutions) maintained by Aqua5624, and is not affiliated with any of the compatible package managers."
            );
        }
    }
}
