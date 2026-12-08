using Microsoft.UI.Xaml.Documents;
using MejiroGetUI.PackageEngine.Operations.History;

namespace MejiroGetUI.Interface.Pages.LogPage
{
    public partial class OperationHistoryPage : BaseLogPage
    {
        public OperationHistoryPage()
            : base(false) { }

        public override void LoadLog(bool isReload = false)
        {
            Paragraph paragraph = new();
            foreach (var record in OperationHistoryStore.GetAll())
            {
                paragraph.Inlines.Add(
                    new Run
                    {
                        Text =
                            $"[{record.TimestampUtc}] {record.Kind} {record.PackageName} ({record.Status})",
                    }
                );
                paragraph.Inlines.Add(new LineBreak());
                foreach (var line in record.Output)
                {
                    string text = line.Text.Replace("\r", "").Replace("\n", "");
                    if (text.Trim() == "")
                    {
                        continue;
                    }

                    paragraph.Inlines.Add(new Run { Text = text });
                    paragraph.Inlines.Add(new LineBreak());
                }
                paragraph.Inlines.Add(new LineBreak());
            }
            LogTextBox.Blocks.Clear();
            LogTextBox.Blocks.Add(paragraph);
        }

        protected override void LoadLogLevels()
        {
            throw new NotImplementedException();
        }
    }
}
