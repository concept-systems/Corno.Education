using Corno.Data.Corno.Masters;
using Corno.Data.Corno.Question_Bank.Models;
using Corno.Globals.Enums;
using Corno.Logger;
using Corno.Services.Corno.Masters.Interfaces;
using Corno.Services.Corno.Question_Bank.Interfaces;
using EnumsNET;
using Kendo.Mvc.Extensions;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
using Telerik.Windows.Documents.Flow.FormatProviders.Html;
using Telerik.Windows.Documents.Flow.FormatProviders.Pdf;
using Telerik.Windows.Documents.Flow.Model;
using Telerik.Windows.Documents.Flow.Model.Editing;
using Telerik.Windows.Documents.Flow.Model.Styles;
using Telerik.Windows.Documents.Media;
using Telerik.Windows.Documents.Model;
using Telerik.Windows.Documents.Primitives;
using Telerik.Windows.Documents.Spreadsheet.Model;
using Unit = Telerik.Windows.Documents.Media.Unit;
using FlowVerticalAlignment = Telerik.Windows.Documents.Flow.Model.Styles.VerticalAlignment;

namespace Corno.Services.Corno.Question_Bank;

/// <summary>
/// Telerik WordsProcessing paper PDF builder aligned with RichEditDocumentService layout.
/// Builds from PaperDetail.Description / ModelAnswer (+ Wiris MathML images). No DevExpress.
/// </summary>
public class TelerikPaperPreviewService : BaseService, ITelerikPaperPreviewService
{
    #region -- Constructors --

    public TelerikPaperPreviewService(ICourseService courseService,
        ICoursePartService coursePartService, ISubjectService subjectService, IStructureService structureService)
    {
        _courseService = courseService;
        _coursePartService = coursePartService;
        _subjectService = subjectService;
        _structureService = structureService;
        _defaultFont = "Times New Roman";
    }

    #endregion

    #region -- Data Members --

    private readonly ICourseService _courseService;
    private readonly ICoursePartService _coursePartService;
    private readonly ISubjectService _subjectService;
    private readonly IStructureService _structureService;
    private readonly string _defaultFont;
    private readonly List<int> _theoryCategories = new() { 2, 48 };
    private bool _includeModelAnswers;

    #endregion

    #region -- Private Methods --

    private void CreateHeader(Paper paper, RadFlowDocument document, Section section)
    {
        var course = _courseService.GetById(paper.CourseId ?? 0);
        var coursePart = _coursePartService.GetById(paper.CoursePartId ?? 0);
        var subject = _subjectService.GetById(paper.SubjectId ?? 0);

        var first = section.Blocks.AddParagraph();
        first.TextAlignment = Alignment.Left;
        CompactParagraph(first);
        ApplyRun(first.Inlines.AddRun($"Total No. of Questions: {paper.NoOfQuestions}\t\t\t\t\t\t\t\t\t Seat No.:"));

        var blank1 = section.Blocks.AddParagraph();
        CompactParagraph(blank1);

        AddCenteredBoldParagraph(section, "BHARATI VIDYAPEETH (DEEMED TO BE UNIVERSITY) PUNE, INDIA");
        if (!string.IsNullOrWhiteSpace(course?.Name))
            AddCenteredBoldParagraph(section, course.Name.ToUpper());
        if (!string.IsNullOrWhiteSpace(coursePart?.Name))
            AddCenteredBoldParagraph(section, coursePart.Name);
        AddCenteredBoldParagraph(section, $"SUBJECT : ({subject?.Code}) {subject?.Name?.ToUpper()}");

        if ((paper.BranchId ?? 0) > 0)
        {
            var branchService = Bootstrapper.Bootstrapper.Get<IBranchService>();
            var branch = branchService.GetById(paper.BranchId ?? 0);
            if (!string.IsNullOrWhiteSpace(branch?.Name))
                AddCenteredBoldParagraph(section, $"Branch : {branch.Name}");
        }

        var blank2 = section.Blocks.AddParagraph();
        CompactParagraph(blank2);

        var maxMarks = subject?.SubjectCategoryDetails?
            .Where(d => _theoryCategories.Contains(d.CategoryId))
            .Sum(d => d.MaxMarks) ?? 0;

        var instanceService = Bootstrapper.Bootstrapper.Get<IInstanceService>();
        var instance = instanceService.GetViewModel(paper.InstanceId ?? 0);

        var sessionPara = section.Blocks.AddParagraph();
        sessionPara.TextAlignment = Alignment.Left;
        CompactParagraph(sessionPara);
        ApplyRun(sessionPara.Inlines.AddRun($"Session: {instance?.Name}\t\t\t\t\t\t\t\t\t Time:"));

        var dayPara = section.Blocks.AddParagraph();
        dayPara.TextAlignment = Alignment.Left;
        CompactParagraph(dayPara);
        ApplyRun(dayPara.Inlines.AddRun($"Day & Date: \t\t\t\t\t\t\t\t\t\t\t Max Marks: {maxMarks}"));

        AddInstructions(paper, section);
    }

    private void AddInstructions(Paper paper, Section section)
    {
        var subject = _subjectService.GetById(paper.SubjectId ?? 0);

        // Match DevExpress: one instructions table with top border on first row
        // and bottom border on last row (cell borders survive PdfFormatProvider;
        // standalone paragraph borders do not).
        var table = section.Blocks.AddTable();
        table.PreferredWidth = new TableWidthUnit(TableWidthUnitType.Percent, 100);
        table.TableCellPadding = new Padding(0, 0, 0, 0);
        table.LayoutType = TableLayoutType.FixedWidth;
        var none = new Border(BorderStyle.None);
        table.Borders = new TableBorders(none, none, none, none);

        var nbRow = table.Rows.AddTableRow();
        var nbCell = nbRow.Cells.AddTableCell();
        nbCell.ColumnSpan = 2;
        nbCell.PreferredWidth = new TableWidthUnit(TableWidthUnitType.Percent, 100);
        var nbPara = nbCell.Blocks.AddParagraph();
        CompactParagraph(nbPara);
        ApplyRun(nbPara.Inlines.AddRun("NB :"));

        var instructions = subject?.SubjectInstructionDetails
            ?.Where(p => p.PaperCategoryId == paper.PaperCategoryId)
            .OrderBy(p => p.SerialNo)
            .ToList() ?? new List<SubjectInstructionDetail>();

        var index = 1;
        foreach (var instruction in instructions)
        {
            var text = StripHtml(instruction.Description);
            var row = table.Rows.AddTableRow();

            var numCell = row.Cells.AddTableCell();
            numCell.PreferredWidth = new TableWidthUnit(TableWidthUnitType.Percent, 4);
            var numPara = numCell.Blocks.AddParagraph();
            CompactParagraph(numPara);
            ApplyRun(numPara.Inlines.AddRun($"{index++}."));

            var textCell = row.Cells.AddTableCell();
            textCell.PreferredWidth = new TableWidthUnit(TableWidthUnitType.Percent, 96);
            var textPara = textCell.Blocks.AddParagraph();
            CompactParagraph(textPara);
            ApplyRun(textPara.Inlines.AddRun(text));
        }

        var line = new Border(1, BorderStyle.Single, new ThemableColor(Colors.Black));
        var lastIndex = table.Rows.Count - 1;
        for (var r = 0; r < table.Rows.Count; r++)
        {
            foreach (var cell in table.Rows[r].Cells)
            {
                var top = r == 0 ? line : none;
                var bottom = r == lastIndex ? line : none;
                cell.Borders = new TableCellBorders(none, top, none, bottom);
            }
        }

        // Anchor paragraph after the table so CreateSections inserts questions below NB block
        var after = section.Blocks.AddParagraph();
        CompactParagraph(after);
    }

    private void CreateSections(Paper paper, RadFlowDocument document, Section section, RadFlowDocumentEditor editor)
    {
        // Move editor to end of section body before inserting the questions table
        editor.MoveToParagraphEnd(section.Blocks.OfType<Paragraph>().Last());

        var table = editor.InsertTable();
        table.PreferredWidth = new TableWidthUnit(TableWidthUnitType.Percent, 100);
        table.TableCellPadding = new Padding(0, 0, 0, 0);
        table.LayoutType = TableLayoutType.FixedWidth;

        // Seed one row with 3 columns so later AddTableRow clones 3 cells
        var seed = table.Rows.AddTableRow();
        seed.Cells.AddTableCell();
        seed.Cells.AddTableCell();
        seed.Cells.AddTableCell();
        SetQuestionRowCellWidths(seed);

        var structure = _structureService.GetExisting(paper);
        var sectionNos = structure.StructureDetails.Select(d => d.SectionNo ?? 0)
            .Distinct()
            .ToList();

        foreach (var sectionNo in sectionNos)
        {
            var isSectionMcQ = structure.StructureDetails
                .All(d => d.SectionNo == sectionNo && d.QuestionTypeId == (int)QuestionType.Mcq);
            if (isSectionMcQ)
            {
                AddSectionRow(table, sectionNo);
                AddPlainMiddleRow(table, $"Q. {structure.StructureDetails.First().QuestionNo}", "MCQs", string.Empty);
            }
            else if (sectionNos.Count > 1)
            {
                AddSectionRow(table, sectionNo);
            }

            var questionGroups = structure.StructureDetails
                .Where(d => d.SectionNo == sectionNo)
                .GroupBy(d => d.QuestionNo);

            foreach (var questionGroup in questionGroups)
            {
                var paperDetails = paper.PaperDetails.Where(d =>
                        d.SectionNo == sectionNo &&
                        d.QuestionNo == questionGroup.Key)
                    .OrderBy(d => d.SerialNo).ToList();

                var structureDetail = questionGroup.First();
                var questionType = ((QuestionType)(structureDetail.QuestionTypeId ?? 0)).GetName().SplitPascalCase();

                switch (structureDetail.AttemptCount)
                {
                    case 0:
                    case 1:
                        switch ((QuestionType)(structureDetail.QuestionTypeId ?? 0))
                        {
                            case QuestionType.ShortAnswer:
                            case QuestionType.ShortNotes:
                            {
                                // Single option: show as direct question (same as Long Answer).
                                if (paperDetails.Count == 1)
                                {
                                    var paperDetail = paperDetails[0];
                                    var coNo = GetCoNoString(paperDetail?.CoNo ?? 0, paperDetail?.Taxonomy ?? 0);
                                    AddHtmlRow(editor, table, $"Q. {structureDetail.QuestionNo}",
                                        PrepareQuestionHtml(paperDetail), $"{coNo} ({structureDetail.Marks})");
                                }
                                else
                                {
                                    string[] words =
                                    [
                                        "ZERO", "ONE", "TWO", "THREE", "FOUR", "FIVE", "SIX", "SEVEN", "EIGHT", "NINE",
                                        "TEN"
                                    ];
                                    var attemptCount = structureDetail.AttemptCount ?? 0;
                                    var optionCount = structureDetail.NofOptions ?? paperDetails.Count;
                                    // Omit "ANY x OF" when student must attempt all options.
                                    var attemptText = attemptCount < optionCount
                                        ? $"Attempt ANY {words[attemptCount]} of the following: ({questionType})"
                                        : $"Attempt the following: ({questionType})";
                                    var marks = paperDetails.Count > 1
                                        ? $"({structureDetail.Marks}x{structureDetail.AttemptCount})"
                                        : $"({structureDetail.Marks})";
                                    AddPlainMiddleRow(table, $"Q. {structureDetail.QuestionNo}", attemptText, marks);
                                    AddAttemptRows(editor, table, paperDetails);
                                }
                            }
                                break;
                            case QuestionType.Mcq:
                                foreach (var paperDetail in paperDetails)
                                {
                                    var coNo = GetCoNoString(paperDetail?.CoNo ?? 0, paperDetail?.Taxonomy ?? 0);
                                    AddHtmlRow(editor, table, $"{paperDetail.SerialNo})",
                                        PrepareQuestionHtml(paperDetail), $"{coNo}  ({paperDetail.Marks})");
                                }
                                break;
                            default:
                                for (var index = 0; index < paperDetails.Count; index++)
                                {
                                    var paperDetail = paperDetails[index];
                                    var coNo = GetCoNoString(paperDetail?.CoNo ?? 0, paperDetail?.Taxonomy ?? 0);
                                    AddHtmlRow(editor, table, $"Q. {structureDetail.QuestionNo}",
                                        PrepareQuestionHtml(paperDetail), $"{coNo} ({structureDetail.Marks})");
                                    if (index < paperDetails.Count - 1)
                                        AddCenteredMiddleRow(table, "OR");
                                }
                                break;
                        }
                        break;
                    default:
                    {
                        string[] words =
                        {
                            "ZERO", "ONE", "TWO", "THREE", "FOUR", "FIVE", "SIX", "SEVEN", "EIGHT", "NINE", "TEN"
                        };
                        var attemptCount = structureDetail.AttemptCount ?? 0;
                        var optionCount = structureDetail.NofOptions ?? paperDetails.Count;
                        // Omit "ANY x OF" when student must attempt all options.
                        var attemptText = attemptCount < optionCount
                            ? $"Attempt ANY {words[attemptCount]} of the following: ({questionType})"
                            : $"Attempt the following: ({questionType})";
                        var marks = $"({structureDetail.Marks}x{structureDetail.AttemptCount})";
                        AddPlainMiddleRow(table, $"Q. {structureDetail.QuestionNo}", attemptText, marks);
                        AddAttemptRows(editor, table, paperDetails);
                    }
                        break;
                }

                // spacer row
                var spacer = table.Rows.AddTableRow();
                SetQuestionRowCellWidths(spacer);
            }
        }

        AddCenteredMiddleRow(table, "* * * * * *");
        SetTableBorderNone(table);

        // Remove seed row
        if (table.Rows.Count > 0)
            table.Rows.RemoveAt(0);
    }

    private void AddSectionRow(Table table, int sectionNo)
    {
        string[] romanNumerals = { "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX", "X" };
        AddCenteredMiddleRow(table, $"SECTION - {romanNumerals[sectionNo - 1]}");
        var blank = table.Rows.AddTableRow();
        SetQuestionRowCellWidths(blank);
    }

    private void AddCenteredMiddleRow(Table table, string text)
    {
        var row = table.Rows.AddTableRow();
        SetQuestionRowCellWidths(row);
        var para = row.Cells[1].Blocks.AddParagraph();
        para.TextAlignment = Alignment.Center;
        CompactParagraph(para);
        var run = para.Inlines.AddRun(text);
        ApplyRun(run);
        run.FontWeight = FontWeights.Bold;
    }

    private void AddPlainMiddleRow(Table table, string left, string middle, string right)
    {
        var row = table.Rows.AddTableRow();
        SetQuestionRowCellWidths(row);

        var p0 = row.Cells[0].Blocks.AddParagraph();
        CompactParagraph(p0);
        ApplyRun(p0.Inlines.AddRun(left ?? string.Empty));

        var p1 = row.Cells[1].Blocks.AddParagraph();
        CompactParagraph(p1);
        ApplyRun(p1.Inlines.AddRun(middle ?? string.Empty));

        var p2 = row.Cells[2].Blocks.AddParagraph();
        p2.TextAlignment = Alignment.Right;
        CompactParagraph(p2);
        ApplyRun(p2.Inlines.AddRun(right ?? string.Empty));
    }

    private void AddHtmlRow(RadFlowDocumentEditor editor, Table table, string left, string html, string right)
    {
        var row = table.Rows.AddTableRow();
        SetQuestionRowCellWidths(row);

        var p0 = row.Cells[0].Blocks.AddParagraph();
        CompactParagraph(p0);
        ApplyRun(p0.Inlines.AddRun(left ?? string.Empty));

        InsertHtmlIntoCell(editor, row.Cells[1], html);

        var p2 = row.Cells[2].Blocks.AddParagraph();
        p2.TextAlignment = Alignment.Right;
        CompactParagraph(p2);
        ApplyRun(p2.Inlines.AddRun(right ?? string.Empty));
    }

    private void AddAttemptRows(RadFlowDocumentEditor editor, Table table, List<PaperDetail> paperDetails)
    {
        var index = 0;
        foreach (var detail in paperDetails)
        {
            var row = table.Rows.AddTableRow();
            SetQuestionRowCellWidths(row);

            // Nested letter + content in middle cell (match DevExpress attempt layout)
            var middle = row.Cells[1];
            middle.Blocks.Clear();
            var nested = middle.Blocks.AddTable();
            nested.PreferredWidth = new TableWidthUnit(TableWidthUnitType.Percent, 100);
            nested.TableCellPadding = new Padding(0);
            nested.LayoutType = TableLayoutType.FixedWidth;

            var nestedRow = nested.Rows.AddTableRow();
            var letterCell = nestedRow.Cells.AddTableCell();
            var contentCell = nestedRow.Cells.AddTableCell();
            letterCell.PreferredWidth = new TableWidthUnit(TableWidthUnitType.Percent, 6);
            contentCell.PreferredWidth = new TableWidthUnit(TableWidthUnitType.Percent, 94);
            letterCell.VerticalAlignment = FlowVerticalAlignment.Top;
            contentCell.VerticalAlignment = FlowVerticalAlignment.Top;

            var letter = (char)('a' + index);
            var lp = letterCell.Blocks.AddParagraph();
            CompactParagraph(lp);
            ApplyRun(lp.Inlines.AddRun($"{letter})"));

            var html = PrepareQuestionHtml(detail);
            if (!string.IsNullOrEmpty(detail.Description))
                html = MergeFirstParagraphIntoHost(html);
            InsertHtmlIntoCell(editor, contentCell, html);
            SetTableBorderNone(nested);

            var coNo = GetCoNoString(detail.CoNo ?? 0, detail.Taxonomy ?? 0);
            var coPara = row.Cells[2].Blocks.AddParagraph();
            coPara.TextAlignment = Alignment.Right;
            CompactParagraph(coPara);
            ApplyRun(coPara.Inlines.AddRun(coNo));

            index++;
        }
    }

    private void SetQuestionRowCellWidths(TableRow row)
    {
        // Ensure exactly 3 cells (AddTableRow clones column count from seed)
        while (row.Cells.Count < 3)
            row.Cells.AddTableCell();
        while (row.Cells.Count > 3)
            row.Cells.RemoveAt(row.Cells.Count - 1);

        // Percent of page content width — avoids overflow that caused missing header / wrap
        row.Cells[0].PreferredWidth = new TableWidthUnit(TableWidthUnitType.Percent, 8);
        row.Cells[1].PreferredWidth = new TableWidthUnit(TableWidthUnitType.Percent, 74);
        row.Cells[2].PreferredWidth = new TableWidthUnit(TableWidthUnitType.Percent, 18);

        foreach (var cell in row.Cells)
            cell.VerticalAlignment = FlowVerticalAlignment.Top;
    }

    private static void SetTableBorderNone(Table table)
    {
        table.Borders = new TableBorders(
            new Border(BorderStyle.None),
            new Border(BorderStyle.None),
            new Border(BorderStyle.None),
            new Border(BorderStyle.None));

        foreach (var row in table.Rows)
        foreach (var cell in row.Cells)
        {
            cell.Borders = new TableCellBorders(
                new Border(BorderStyle.None),
                new Border(BorderStyle.None),
                new Border(BorderStyle.None),
                new Border(BorderStyle.None));
        }
    }

    private void AddCenteredBoldParagraph(Section section, string text)
    {
        var para = section.Blocks.AddParagraph();
        para.TextAlignment = Alignment.Center;
        CompactParagraph(para);
        var run = para.Inlines.AddRun(text ?? string.Empty);
        ApplyRun(run);
        run.FontWeight = FontWeights.Bold;
    }

    private void ApplyRun(Run run)
    {
        run.FontFamily = new ThemableFontFamily(_defaultFont);
        run.FontSize = Unit.PointToDip(12);
    }

    /// <summary>Single line spacing (no Word-default ~8pt after / 1.15–1.5 look).</summary>
    private static void CompactParagraph(Paragraph para)
    {
        if (para == null) return;
        para.Spacing.SpacingBefore = 0;
        para.Spacing.SpacingAfter = 0;
        para.Spacing.LineSpacing = 1;
        para.Spacing.LineSpacingType = HeightType.Auto;
    }

    private void SetDefaultFont(RadFlowDocument document, Section section)
    {
        var defaultStyle = document.StyleRepository.GetStyle("Normal");
        defaultStyle.CharacterProperties.FontFamily.LocalValue =
            ThemableFontFamily.FromFontFamily(new FontFamily(_defaultFont));
        defaultStyle.CharacterProperties.FontSize.LocalValue = Unit.PointToDip(12);
        // Kill Normal style's default spacing-after (looks like 1.5 line spacing in PDF/Word)
        defaultStyle.ParagraphProperties.SpacingAfter.LocalValue = 0;
        defaultStyle.ParagraphProperties.SpacingBefore.LocalValue = 0;
        defaultStyle.ParagraphProperties.LineSpacing.LocalValue = 1;
        defaultStyle.ParagraphProperties.LineSpacingType.LocalValue = HeightType.Auto;

        // Letter page; margins close to DevExpress (Left 1.5cm, Top 1cm, Right 0.2cm, Bottom small)
        section.PageSize = PaperTypeConverter.ToSize(PaperTypes.Letter);
        section.PageMargins = new Padding(
            Unit.CmToDip(1.5),
            Unit.CmToDip(1.0),
            Unit.CmToDip(0.5),
            Unit.CmToDip(1.0));
    }

    private void CreateFooter(Section section)
    {
        var footer = section.Footers.Add();
        var para = footer.Blocks.AddParagraph();
        para.TextAlignment = Alignment.Right;
        // Literal page indicator; field evaluation can be flaky in PDF export
        ApplyRun(para.Inlines.AddRun("Page"));
    }

    private static string StripHtml(string html)
    {
        if (string.IsNullOrWhiteSpace(html))
            return string.Empty;
        var text = Regex.Replace(html, "<[^>]+>", " ");
        text = System.Net.WebUtility.HtmlDecode(text);
        return Regex.Replace(text, @"\s+", " ").Trim();
    }

    private static string ConvertHtmlBreaksToParagraphs(string html)
    {
        if (string.IsNullOrEmpty(html))
            return html ?? string.Empty;

        html = Regex.Replace(html, @"text-align\s*:\s*justify", "text-align:left", RegexOptions.IgnoreCase);
        html = Regex.Replace(html, @"line-height\s*:\s*[^;""'}]+;?", "line-height:1;", RegexOptions.IgnoreCase);
        html = Regex.Replace(html, @"<br\s*/?>", "</p><p>", RegexOptions.IgnoreCase);
        html = Regex.Replace(html, @"<p[^>]*>\s*</p>", string.Empty, RegexOptions.IgnoreCase);
        return html;
    }

    private static string MergeFirstParagraphIntoHost(string html)
    {
        if (string.IsNullOrWhiteSpace(html)) return html;
        html = html.TrimStart();
        var m = Regex.Match(html, @"^\s*<p\b[^>]*>(.*?)</p\s*>", RegexOptions.Singleline | RegexOptions.IgnoreCase);
        if (!m.Success) return html;
        return html.Substring(0, m.Index) + m.Groups[1].Value + html.Substring(m.Index + m.Length);
    }

    private void InsertHtmlIntoCell(RadFlowDocumentEditor editor, TableCell cell, string html)
    {
        if (string.IsNullOrWhiteSpace(html))
            return;

        // CKEditor/Wiris HTML often embeds <style> blocks; importing them leaks CSS into the PDF text.
        html = Regex.Replace(html, @"<style\b[^>]*>.*?</style>", string.Empty,
            RegexOptions.Singleline | RegexOptions.IgnoreCase);
        html = Regex.Replace(html, @"<script\b[^>]*>.*?</script>", string.Empty,
            RegexOptions.Singleline | RegexOptions.IgnoreCase);

        // If content has no real HTML tags (or only simple), insert as plain text — more reliable.
        var stripped = StripHtml(html);
        var hasRichHtml = Regex.IsMatch(html, @"<(img|table|math|ul|ol|li|b|i|u|strong|em)\b", RegexOptions.IgnoreCase);
        if (!hasRichHtml)
        {
            cell.Blocks.Clear();
            var para = cell.Blocks.AddParagraph();
            CompactParagraph(para);
            ApplyRun(para.Inlines.AddRun(stripped));
            return;
        }

        html = ConvertHtmlBreaksToParagraphs(html);

        try
        {
            cell.Blocks.Clear();
            var hostPara = cell.Blocks.AddParagraph();
            CompactParagraph(hostPara);
            editor.MoveToParagraphEnd(hostPara);

            var imgRegex = new Regex(
                @"<img\b[^>]*\bsrc\s*=\s*[""']([^""']+)[""'][^>]*/?>",
                RegexOptions.IgnoreCase);
            var matches = imgRegex.Matches(html);
            var cursor = 0;
            foreach (Match match in matches)
            {
                if (match.Index > cursor)
                    InsertHtmlFragment(editor, html.Substring(cursor, match.Index - cursor));
                InsertEquationImage(editor, match.Groups[1].Value);
                cursor = match.Index + match.Length;
            }

            if (cursor < html.Length)
                InsertHtmlFragment(editor, html.Substring(cursor));

            foreach (var para in cell.Blocks.OfType<Paragraph>())
            {
                CompactParagraph(para);
                foreach (var run in para.Inlines.OfType<Run>())
                    ApplyRun(run);
            }
        }
        catch (Exception ex)
        {
            LogHandler.LogError(ex);
            cell.Blocks.Clear();
            var para = cell.Blocks.AddParagraph();
            CompactParagraph(para);
            ApplyRun(para.Inlines.AddRun(stripped));
        }
    }

    private static void InsertHtmlFragment(RadFlowDocumentEditor editor, string htmlSegment)
    {
        if (string.IsNullOrWhiteSpace(htmlSegment))
            return;

        var htmlProvider = new HtmlFormatProvider();
        var fragment = htmlProvider.Import(htmlSegment);
        editor.InsertDocument(fragment, new InsertDocumentOptions
        {
            ConflictingStylesResolutionMode = ConflictingStylesResolutionMode.UseTargetStyle,
            InsertLastParagraphMarker = false
        });
    }

    private static void InsertEquationImage(RadFlowDocumentEditor editor, string src)
    {
        try
        {
            byte[] bytes = null;
            if (src.StartsWith("data:image", StringComparison.OrdinalIgnoreCase))
            {
                var comma = src.IndexOf(',');
                if (comma > 0)
                    bytes = Convert.FromBase64String(src.Substring(comma + 1));
            }
            else
            {
                var path = src;
                if (src.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
                    path = new Uri(src).LocalPath;
                if (System.IO.File.Exists(path))
                    bytes = System.IO.File.ReadAllBytes(path);
            }

            if (bytes == null || bytes.Length == 0)
                return;

            using var stream = new MemoryStream(bytes);
            editor.InsertImageInline(stream, "png");
        }
        catch (Exception ex)
        {
            LogHandler.LogError(ex);
        }
    }

    private string GetCoNoString(int coNo, int taxonomy)
    {
        var coNoString = coNo > 0 ? $"CO{coNo}" : string.Empty;
        var taxonomyString = taxonomy > 0 ? $"BT{taxonomy}" : string.Empty;
        return $"{coNoString} {taxonomyString}";
    }

    private string PrepareQuestionHtml(PaperDetail paperDetail)
    {
        var html = paperDetail?.Description ?? string.Empty;
        html = MathMlImageHelper.ReplaceMathMlWithImages(html);

        if (_includeModelAnswers && paperDetail != null && !string.IsNullOrWhiteSpace(paperDetail.ModelAnswer))
        {
            var modelAnswer = MathMlImageHelper.ReplaceMathMlWithImages(paperDetail.ModelAnswer);
            html += "<p><strong>Model Answer:</strong></p>" + modelAnswer;
        }

        return html;
    }

    #endregion

    #region -- Public Methods --

    public RadFlowDocument CreateWordFile(Paper paper, bool includeModelAnswers = false)
    {
        _includeModelAnswers = includeModelAnswers;

        var document = new RadFlowDocument();
        var section = document.Sections.AddSection();
        SetDefaultFont(document, section);

        // Build header/instructions directly on the section (reliable), then questions via editor
        CreateHeader(paper, document, section);
        var editor = new RadFlowDocumentEditor(document);
        CreateSections(paper, document, section, editor);
        CreateFooter(section);

        return document;
    }

    public byte[] ExportToPdf(RadFlowDocument document)
    {
        var provider = new PdfFormatProvider();
        return provider.Export(document);
    }

    public byte[] ExportPaperPdf(Paper paper, bool includeModelAnswers = false)
    {
        if (paper == null)
            throw new Exception("Paper not found.");
        if (paper.PaperDetails == null || paper.PaperDetails.Count == 0)
            throw new Exception("Paper has no questions.");

        var document = CreateWordFile(paper, includeModelAnswers);
        return ExportToPdf(document);
    }

    #endregion
}
