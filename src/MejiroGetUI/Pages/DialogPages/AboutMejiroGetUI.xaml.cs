using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;
using MejiroGetUI.Core.Tools;
using MejiroGetUI.Interface.Pages.AboutPages;

// To learn more about WinUI, the WinUI project structure,
// and more about our project templates, see: http://aka.ms/winui-project-info.

namespace MejiroGetUI.Interface
{
    /// <summary>
    /// An empty page that can be used on its own or navigated to within a Frame.
    /// </summary>
    public sealed partial class AboutMejiroGetUI : Page
    {
        public event EventHandler? Close;
        private int previousSelectedIndex;

        public AboutMejiroGetUI()
        {
            InitializeComponent();
            SelectorBarItemPage1.Text = CoreTools.Translate("About");
            SelectorBarItemPage2.Text = CoreTools.Translate("Third-party licenses");
            SelectorBarItemPage3.Text = CoreTools.Translate("Contributors");
            SelectorBarItemPage4.Text = CoreTools.Translate("Translators");
        }

        private void SelectorBar_SelectionChanged(
            SelectorBar sender,
            SelectorBarSelectionChangedEventArgs args
        )
        {
            SelectorBarItem selectedItem = sender.SelectedItem;
            int currentSelectedIndex = sender.Items.IndexOf(selectedItem);
            Type pageType = currentSelectedIndex switch
            {
                0 => typeof(Pages.AboutPages.AboutMejiroGetUI),
                1 => typeof(ThirdPartyLicenses),
                2 => typeof(Contributors),
                _ => typeof(Translators),
            };
            SlideNavigationTransitionEffect slideNavigationTransitionEffect =
                currentSelectedIndex - previousSelectedIndex > 0
                    ? SlideNavigationTransitionEffect.FromRight
                    : SlideNavigationTransitionEffect.FromLeft;

            ContentFrame.Navigate(
                pageType,
                null,
                new SlideNavigationTransitionInfo { Effect = slideNavigationTransitionEffect }
            );

            previousSelectedIndex = currentSelectedIndex;
        }

        private void CloseButton_Click(object sender, Microsoft.UI.Xaml.RoutedEventArgs e)
        {
            Close?.Invoke(this, EventArgs.Empty);
        }
    }
}
