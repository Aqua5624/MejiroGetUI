using System.Collections.ObjectModel;
using MejiroGetUI.Core.Classes;
using MejiroGetUI.Core.Language;
using Microsoft.UI.Xaml.Controls;

// To learn more about WinUI, the WinUI project structure,
// and more about our project templates, see: http://aka.ms/winui-project-info.

namespace MejiroGetUI.Interface.Pages.AboutPages
{
    /// <summary>
    /// An empty page that can be used on its own or navigated to within a Frame.
    /// </summary>
    public sealed partial class Translators : Page
    {
        public ObservableCollection<Person> TranslatorList = [];

        public Translators()
        {
            InitializeComponent();
            foreach (Person person in LanguageData.TranslatorsList)
            {
                TranslatorList.Add(person);
            }
        }
    }
}
