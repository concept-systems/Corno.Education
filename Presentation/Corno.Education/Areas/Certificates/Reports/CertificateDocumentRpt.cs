using Corno.Reports.Base;
using Corno.Services.Certificates.Models;
using Telerik.Reporting;
using Telerik.Reporting.Drawing;

namespace Corno.Education.Areas.Certificates.Reports;

public class CertificateDocumentRpt : BaseReport
{
    public CertificateDocumentRpt(CertificateReportModel model)
    {
        BuildReport(model);
    }

    private void BuildReport(CertificateReportModel model)
    {
        Name = "CertificateDocumentRpt";
        Width = Unit.Inch(7.5D);
        Style.Font.Name = "Segoe UI";
        Style.Font.Size = Unit.Point(9D);

        var pageHeader = new PageHeaderSection { Height = Unit.Inch(1.1D), Name = "pageHeader" };
        pageHeader.Items.Add(CreateTextBox("BHARATI VIDYAPEETH DEEMED UNIVERSITY, PUNE", 0, 0, 7.5, 0.25, true, HorizontalAlign.Center, 11));
        pageHeader.Items.Add(CreateTextBox(model.ReportTitle ?? model.CertificateTypeName, 0, 0.28, 7.5, 0.25, true, HorizontalAlign.Center, 10));
        if (!string.IsNullOrWhiteSpace(model.OutwardNo))
            pageHeader.Items.Add(CreateTextBox($"Outward No.: {model.OutwardNo}", 5.2, 0.6, 2.3, 0.2, false, HorizontalAlign.Right, 8));
        Items.Add(pageHeader);

        var detail = new DetailSection { Height = Unit.Inch(8.5D), Name = "detail" };
        var y = 0D;
        AddFieldRow(detail, "PRN No.", "=Fields.PrnNo", ref y);
        AddFieldRow(detail, "Student Name", "=Fields.StudentName", ref y);
        AddFieldRow(detail, "Gender", "=Fields.Gender", ref y);
        AddFieldRow(detail, "College", "=Fields.CollegeName", ref y);
        AddFieldRow(detail, "Course", "=Fields.CourseName", ref y);
        AddFieldRow(detail, "Branch", "=Fields.BranchName", ref y);

        if (model.Cgpa.HasValue)
            AddFieldRow(detail, "CGPA", "=Format(\"{0:0.00}\", Fields.Cgpa)", ref y);
        if (model.ProportionalPercentage.HasValue)
            AddFieldRow(detail, "Proportional %", "=Format(\"{0:0.00}\", Fields.ProportionalPercentage)", ref y);
        if (!string.IsNullOrWhiteSpace(model.ReceiverName))
            AddFieldRow(detail, "Receiver", "=Fields.ReceiverName", ref y);
        if (!string.IsNullOrWhiteSpace(model.AwardOfDegree))
            AddFieldRow(detail, "Award of Degree", "=Fields.AwardOfDegree", ref y);
        if (model.MeetingDate.HasValue)
            AddFieldRow(detail, "Meeting Date", "=Format(\"{0:dd/MM/yyyy}\", Fields.MeetingDate)", ref y);
        if (!string.IsNullOrWhiteSpace(model.MeetingType))
            AddFieldRow(detail, "Meeting Type", "=Fields.MeetingType", ref y);
        if (!string.IsNullOrWhiteSpace(model.Punishment))
            AddFieldRow(detail, "Punishment", "=Fields.Punishment", ref y);
        if (model.FeeAmount.HasValue)
            AddFieldRow(detail, "Fee Amount", "=Format(\"Rs. {0:0.00}\", Fields.FeeAmount)", ref y);
        if (model.PaidAmount.HasValue)
            AddFieldRow(detail, "Paid Amount", "=Format(\"Rs. {0:0.00}\", Fields.PaidAmount)", ref y);

        detail.Items.Add(CreateTextBox("=Fields.BodyText", 0, y + 0.1, 7.5, 1.2, false, HorizontalAlign.Justify, 9, true));
        y += 1.35;

        if (!string.IsNullOrWhiteSpace(model.DetailLines))
        {
            detail.Items.Add(CreateTextBox("Details", 0, y, 7.5, 0.2, true, HorizontalAlign.Left, 9));
            detail.Items.Add(CreateTextBox("=Fields.DetailLines", 0, y + 0.22, 7.5, 1.5, false, HorizontalAlign.Left, 9, true));
            y += 1.75;
        }

        if (!string.IsNullOrWhiteSpace(model.Remark))
        {
            detail.Items.Add(CreateTextBox("Remark", 0, y, 7.5, 0.2, true, HorizontalAlign.Left, 9));
            detail.Items.Add(CreateTextBox("=Fields.Remark", 0, y + 0.22, 7.5, 0.6, false, HorizontalAlign.Left, 9, true));
            y += 0.9;
        }

        detail.Items.Add(CreateTextBox($"Date: {System.DateTime.Today:dd/MM/yyyy}", 0, y + 0.2, 2.5, 0.2, false, HorizontalAlign.Left, 9));
        Items.Add(detail);

        DataSource = new[] { model };
    }

    private static void AddFieldRow(DetailSection detail, string label, string valueExpression, ref double yInches)
    {
        detail.Items.Add(CreateTextBox(label, 0, yInches, 1.5, 0.2, true, HorizontalAlign.Left, 9));
        detail.Items.Add(CreateTextBox(valueExpression, 1.55, yInches, 5.95, 0.2, false, HorizontalAlign.Left, 9));
        yInches += 0.24;
    }

    private static TextBox CreateTextBox(
        string value,
        double left,
        double top,
        double width,
        double height,
        bool bold,
        HorizontalAlign align,
        double fontSize = 9,
        bool multiline = false)
    {
        return new TextBox
        {
            Value = value,
            Location = new PointU(Unit.Inch(left), Unit.Inch(top)),
            Size = new SizeU(Unit.Inch(width), Unit.Inch(height)),
            CanGrow = multiline,
            Style =
            {
                Font = { Name = "Segoe UI", Size = Unit.Point(fontSize), Bold = bold },
                TextAlign = align,
                VerticalAlign = VerticalAlign.Top
            }
        };
    }
}
