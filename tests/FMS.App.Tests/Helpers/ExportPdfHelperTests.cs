using Awazira.Pdf.Document;
using Awazira.Pdf.Forms;
using FMS.Domain.Dto;
using FMS.Domain.Entities;
using FMS.Domain.Entities.Users;
using FMS.Domain.Services;

namespace FMS.App.Tests.Helpers
{
    public class ExportPdfHelperTests
    {
        private static readonly string BlankFilePath =
            Path.Combine(AppContext.BaseDirectory, "Helpers", "BlankRequestForm.pdf");

        private static readonly UserView CurrentUser = new(new ApplicationUser
        {
            GivenName = "Jane",
            FamilyName = "Doe",
            Email = "jane.doe@example.org",
        });

        private static List<RetentionRecordDetailDto> Records(int count) =>
            Enumerable.Range(1, count)
                .Select(i => new RetentionRecordDetailDto(new RetentionRecord
                {
                    ConsignmentNumber = $"CN-{i:000}",
                    BoxNumber = $"BX-{i:000}",
                    ShelfNumber = $"SH-{i:000}",
                }))
                .ToList();

        /// <summary>
        /// Returns the values of the filled text fields, grouped by the page of their widgets.
        /// </summary>
        private static List<string> PageTexts(byte[] pdf)
        {
            using var document = PdfDocument.Open(pdf);
            var pages = Enumerable.Range(0, document.Pages.Count).Select(_ => new List<string>()).ToList();
            foreach (var field in document.Form.Fields.OfType<PdfTextField>())
            {
                if (string.IsNullOrEmpty(field.Value))
                    continue;
                foreach (var widget in field.Widgets)
                    pages[document.Pages.IndexOf(widget.Page)].Add(field.Value);
            }

            return pages.Select(values => string.Join("\n", values)).ToList();
        }

        [Test]
        public void ExportPdf_FillsOnePagePerEighteenRecords()
        {
            var pdf = ExportHelper.ExportPdfAsByteArray(Records(40), CurrentUser, blankFilePath: BlankFilePath);

            var pages = PageTexts(pdf);
            pages.Should().HaveCount(3);
            pages[0].Should().Contain("CN-001").And.Contain("CN-018").And.NotContain("CN-019");
            pages[1].Should().Contain("CN-019").And.Contain("BX-036").And.NotContain("CN-037");
            pages[2].Should().Contain("CN-037").And.Contain("SH-040");
            pages.Should().AllSatisfy(text => text.Should().Contain("Jane Doe").And.Contain("jane.doe@example.org"));
        }

        [Test]
        public void ExportPdf_MoreThanTenPages()
        {
            var pdf = ExportHelper.ExportPdfAsByteArray(Records(200), CurrentUser, blankFilePath: BlankFilePath);

            var pages = PageTexts(pdf);
            pages.Should().HaveCount(12);
            pages[11].Should().Contain("CN-199").And.Contain("CN-200");
        }
    }
}
