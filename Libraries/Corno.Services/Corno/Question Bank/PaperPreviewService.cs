using Corno.Data.Corno.Question_Bank.Models;
using Corno.Data.Corno.Masters;
using Corno.Globals.Enums;
using Corno.Logger;
using Corno.Services.Corno.Masters.Interfaces;
using Corno.Services.Corno.Question_Bank.Interfaces;
using EnumsNET;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Kendo.Mvc.Extensions;
using Telerik.Windows.Documents.Flow.FormatProviders.Html;
using Telerik.Windows.Documents.Flow.FormatProviders.Pdf;
using Telerik.Windows.Documents.Flow.Model;
using Telerik.Windows.Documents.Flow.Model.Editing;
using Telerik.Windows.Documents.Flow.Model.Shapes;
using Telerik.Windows.Documents.Flow.Model.Styles;
using Telerik.Windows.Documents.Primitives;
using System.Windows;
using Telerik.Windows.Documents.Spreadsheet.Model;
using ImageSource = Telerik.Windows.Documents.Media.ImageSource;
using Unit = Telerik.Windows.Documents.Media.Unit;

namespace Corno.Services.Corno.Question_Bank;

public class PaperPreviewService : BaseService, IPaperPreviewService
{
    #region -- Constructors --

    public PaperPreviewService(ICourseService courseService,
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
    readonly List<int> _theoryCategories = new() { 2, 48 };
    #endregion

    #region -- Private Methods --

    private void CreateHeader(Paper paper, RadFlowDocument document, Section section, RadFlowDocumentEditor editor)
    {
        var course = _courseService.GetById(paper.CourseId ?? 0);
        var coursePart = _coursePartService.GetById(paper.CoursePartId ?? 0);
        var subject = _subjectService.GetById(paper.SubjectId ?? 0);

        // Editor is already positioned at the start of the document
        // Insert header content - it will be added at the current position (start)
        // First line: Total No. of Questions and Seat No.
        var firstPara = editor.InsertParagraph();
        firstPara.Inlines.AddRun($"Total No. of Questions: {paper.NoOfQuestions}");
        firstPara.Inlines.AddRun("\t\t\t\t\t\t\t\t\t Seat No.:");
        editor.InsertParagraph(); // Blank line

        // University name and course info (centered, bold)
        AddCenteredBold(editor, "BHARATI VIDYAPEETH (DEEMED TO BE UNIVERSITY) PUNE, INDIA");
        if (!string.IsNullOrWhiteSpace(course?.Name))
            AddCenteredBold(editor, course.Name.ToUpper());
        if (!string.IsNullOrWhiteSpace(coursePart?.Name))
            AddCenteredBold(editor, coursePart.Name);

        var subjectText = $"SUBJECT : ({subject?.Code}) {subject?.Name?.ToUpper()}";
        AddCenteredBold(editor, subjectText);

        if ((paper.BranchId ?? 0) > 0)
        {
            var branchService = Bootstrapper.Bootstrapper.Get<IBranchService>();
            var branch = branchService.GetById(paper.BranchId ?? 0);
            if (!string.IsNullOrWhiteSpace(branch?.Name))
                AddCenteredBold(editor, $"Branch : {branch.Name}");
        }

        editor.InsertParagraph(); // Blank line

        // Day/Time and Date/Max Marks
        var maxMarks = subject?.SubjectCategoryDetails?
            .Where(d => _theoryCategories.Contains(d.CategoryId))
            .Sum(d => d.MaxMarks) ?? 0;

        var dayDatePara = editor.InsertParagraph();
        dayDatePara.Inlines.AddRun("Day: \t\t\t\t\t\t\t\t\t\t\t\t Time:");
        
        var dateMarksPara = editor.InsertParagraph();
        dateMarksPara.Inlines.AddRun($"Date: \t\t\t\t\t\t\t\t\t\t\t\t Max Marks: {maxMarks}");

        // Add Instructions
        AddInstructions(paper, editor);
        
        // Ensure editor is at the end by inserting a blank paragraph
        editor.InsertParagraph();
    }

    private void CreateSections(Paper paper, RadFlowDocument document, RadFlowDocumentEditor editor)
    {
        var table = editor.InsertTable(1, 3);
        table.PreferredWidth = new TableWidthUnit(TableWidthUnitType.Percent, 100);
        table.TableCellPadding = new Padding(0);

        var structure = _structureService.GetExisting(paper);
        var sectionNos = structure.StructureDetails.Select(d => d.SectionNo ?? 0)
            .Distinct()
            .ToList();
        var miscMasterService = Bootstrapper.Bootstrapper.Get<IMiscMasterService>();

        foreach (var sectionNo in sectionNos)
        {
            var isSectionMcQ = structure.StructureDetails
                .All(d => d.SectionNo == sectionNo && d.QuestionTypeId == (int)QuestionType.Mcq);
            if (isSectionMcQ)
            {
                AddSectionRow(editor, table, sectionNo);
                AddMcqQuestionRow(editor, table, structure.StructureDetails.FirstOrDefault(), "MCQs");
            }
            else if (sectionNos.Count > 1)
            {
                AddSectionRow(editor, table, sectionNo);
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
                        string coNo;
                        switch ((QuestionType)(structureDetail.QuestionTypeId ?? 0))
                        {
                            case QuestionType.ShortAnswer:
                            case QuestionType.ShortNotes:
                            {
                                string[] words =
                                [
                                    "ZERO", "ONE", "TWO", "THREE", "FOUR", "FIVE", "SIX", "SEVEN", "EIGHT", "NINE",
                                    "TEN"
                                ];
                                var attemptText =
                                    $"Attempt ANY {words[structureDetail.AttemptCount ?? 0]} of the following: ({questionType})";
                                var firstOrDefault = paperDetails.FirstOrDefault();
                                coNo = GetCoNoString(firstOrDefault?.CoNo ?? 0, firstOrDefault?.Taxonomy ?? 0);
                                AddQuestionRow(editor, table, structureDetail, attemptText, coNo, paperDetails.Count);
                                AddAttemptRow(editor, table, paperDetails);
                            }
                                break;
                            case QuestionType.Mcq:
                                foreach (var paperDetail in paperDetails)
                                {
                                    var htmlText = paperDetail.Description;// ConvertByteArrayToHtml(paperDetail.DocumentContent);
                                    coNo = GetCoNoString(paperDetail?.CoNo ?? 0, paperDetail?.Taxonomy ?? 0);
                                    AddMcqRow(table, paperDetail, htmlText, coNo);
                                }
                                break;
                            default:
                                for (var index = 0; index < paperDetails.Count; index++)
                                {
                                    var paperDetail = paperDetails[index];
                                    var htmlText = paperDetail.Description; //ConvertByteArrayToHtml(paperDetail.DocumentContent);
                                    coNo = GetCoNoString(paperDetail?.CoNo ?? 0, paperDetail?.Taxonomy ?? 0);
                                    AddQuestionRow(editor, table, structureDetail, htmlText, coNo);
                                    if (index < paperDetails.Count - 1)
                                        AddOrRow(editor, table);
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
                        var attemptText = $"Attempt ANY {words[structureDetail.AttemptCount ?? 0]} of the following: ({questionType})";
                        var firstOrDefault = paperDetails.FirstOrDefault();
                        AddQuestionRow(editor, table, structureDetail, attemptText, string.Empty, paperDetails.Count);
                        AddAttemptRow(editor, table, paperDetails);
                    }
                        break;
                }

                AddBlankRow(table);
            }
        }

        // Add End ***** row
        AddEndRow(editor, table);

        // Make table borderless
        SetTableBorder(table);
        if (table.Rows.Count > 1)
            table.Rows.RemoveAt(0);
    }

    private void AddInstructions(Paper paper, RadFlowDocumentEditor editor)
    {
        var subject = _subjectService.GetById(paper.SubjectId ?? 0);

        var table = editor.InsertTable(1, 2);
        table.PreferredWidth = new TableWidthUnit(TableWidthUnitType.Percent, 100);
        table.TableCellPadding = new Padding(0);

        // NB: row
        var nbRow = table.Rows.AddTableRow();
        var nbCell = nbRow.Cells.AddTableCell();
        nbCell.Blocks.AddParagraph().Inlines.AddRun("NB :");

        var index = 1;
        var instructions = subject?.SubjectInstructionDetails
            ?.Where(p => p.PaperCategoryId == paper.PaperCategoryId)
            .OrderBy(p => p.SerialNo)
            .ToList() ?? new List<SubjectInstructionDetail>();
        
        foreach (var instruction in instructions)
        {
            var row = table.Rows.AddTableRow();
            var cell1 = row.Cells.AddTableCell();
            var cell2 = row.Cells.AddTableCell();

            cell1.PreferredWidth = new TableWidthUnit(TableWidthUnitType.Fixed, 18);
            cell2.PreferredWidth = new TableWidthUnit(TableWidthUnitType.Percent, 100);

            cell1.Blocks.AddParagraph().Inlines.AddRun($"{index++}.");
            InsertHtmlIntoCell(cell2, instruction.Description);
        }

        // Set borders
        for (int rowIndex = 0; rowIndex < table.Rows.Count; rowIndex++)
        {
            var tableRow = table.Rows[rowIndex];
            foreach (var cell in tableRow.Cells)
            {
                cell.Borders = new TableCellBorders(
                    new Border(BorderStyle.None),
                    new Border(BorderStyle.None),
                    new Border(BorderStyle.None),
                    new Border(BorderStyle.None)
                );

                if (rowIndex == 0)
                {
                    cell.Borders = new TableCellBorders(
                        new Border(BorderStyle.None),
                        new Border(BorderStyle.None),
                        new Border(BorderStyle.Single),
                        new Border(BorderStyle.None)
                    );
                }

                if (rowIndex == table.Rows.Count - 1)
                {
                    cell.Borders = new TableCellBorders(
                        new Border(BorderStyle.None),
                        new Border(BorderStyle.None),
                        new Border(BorderStyle.None),
                        new Border(BorderStyle.Single)
                    );
                }
            }

            // Merge cells for first row (NB: row)
            if (rowIndex == 0 && tableRow.Cells.Count >= 2)
            {
                tableRow.Cells[0].ColumnSpan = 2;
                tableRow.Cells.RemoveAt(1);
            }
        }

        if (table.Rows.Count > 1)
            table.Rows.RemoveAt(0);

        editor.InsertParagraph(); // Spacing
    }

    private static TableRow AddBlankRow(Table table)
    {
        return table.Rows.AddTableRow();
    }

    private void AddSectionRow(RadFlowDocumentEditor editor, Table table, int sectionNo)
    {
        string[] romanNumerals = { "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX", "X" };

        var row = AddBlankRow(table);
        SetQuestionRowCellWidths(row);

        var middleCell = row.Cells[1];
        var para = middleCell.Blocks.AddParagraph();
        para.TextAlignment = Alignment.Center;
        var run = para.Inlines.AddRun($"SECTION - {romanNumerals[sectionNo - 1]}");
        run.FontWeight = FontWeights.Bold;

        AddBlankRow(table);
    }

    private void AddQuestionRow(RadFlowDocumentEditor editor, Table table,
        StructureDetail structureDetail, string htmlText, string coNo, int questionCount = 1)
    {
        var row = AddBlankRow(table);
        SetQuestionRowCellWidths(row);

        // First cell: Question number - align to top
        var cell1 = row.Cells[0];
        var para1 = cell1.Blocks.AddParagraph();
        para1.Inlines.AddRun($"Q. {structureDetail.QuestionNo}");
        cell1.VerticalAlignment = Telerik.Windows.Documents.Flow.Model.Styles.VerticalAlignment.Top;

        // Second cell: Question text (HTML) - align to top
        var cell2 = row.Cells[1];
        // Create a paragraph and use editor to insert HTML at its end
        var para2 = cell2.Blocks.AddParagraph();
        para2.TextAlignment = Alignment.Left;
        
        // Move editor to the end of the paragraph and insert HTML
        editor.MoveToParagraphEnd(para2);
        InsertHtmlAtCaret(editor, htmlText, continueInSameParagraph: true);
        
        cell2.VerticalAlignment = Telerik.Windows.Documents.Flow.Model.Styles.VerticalAlignment.Top;

        // Third cell: CO No and Marks - align to top
        var cell3 = row.Cells[2];
        var para3 = cell3.Blocks.AddParagraph();
        var marksText = questionCount > 1 
            ? $"{coNo} ({structureDetail.Marks}x{structureDetail.AttemptCount})" 
            : $"{coNo} ({structureDetail.Marks})";
        para3.Inlines.AddRun(marksText);
        cell3.VerticalAlignment = Telerik.Windows.Documents.Flow.Model.Styles.VerticalAlignment.Top;
    }
    
    private static void InsertHtmlAtCaret(RadFlowDocumentEditor editor, string html,
        bool continueInSameParagraph)
    {
        if (string.IsNullOrWhiteSpace(html))
            return;

        try
        {
            var htmlProvider = new HtmlFormatProvider();
            var fragment = htmlProvider.Import(html);

            var options = new InsertDocumentOptions
            {
                ConflictingStylesResolutionMode = ConflictingStylesResolutionMode.UseTargetStyle,
                InsertLastParagraphMarker = !continueInSameParagraph
            };

            editor.InsertDocument(fragment, options);
        }
        catch (Exception ex)
        {
            LogHandler.LogError(ex);
            // Fallback to plain text
            editor.InsertText(html);
        }
    }

    private void AddMcqQuestionRow(RadFlowDocumentEditor editor, Table table,
        StructureDetail structureDetail, string htmlText)
    {
        var row = AddBlankRow(table);
        SetQuestionRowCellWidths(row);

        var cell1 = row.Cells[0];
        var para1 = cell1.Blocks.AddParagraph();
        para1.Inlines.AddRun($"Q. {structureDetail.QuestionNo}");

        var cell2 = row.Cells[1];
        InsertHtmlIntoCell(cell2, htmlText);
    }

    private void AddMcqRow(Table table, PaperDetail paperDetail, string htmlText, string coNo, int questionCount = 1)
    {
        var row = AddBlankRow(table);
        SetQuestionRowCellWidths(row);

        var cell1 = row.Cells[0];
        var para1 = cell1.Blocks.AddParagraph();
        para1.Inlines.AddRun($"{paperDetail.SerialNo})");

        var cell2 = row.Cells[1];
        InsertHtmlIntoCell(cell2, htmlText);

        var cell3 = row.Cells[2];
        var para3 = cell3.Blocks.AddParagraph();
        para3.Inlines.AddRun($"{coNo}  ({paperDetail.Marks})");
    }

    private void AddOrRow(RadFlowDocumentEditor editor, Table table)
    {
        UpdateMiddleCellOnly(editor, table, "OR");
    }

    private void AddEndRow(RadFlowDocumentEditor editor, Table table)
    {
        UpdateMiddleCellOnly(editor, table, "* * * * * *");
    }

    private void UpdateMiddleCellOnly(RadFlowDocumentEditor editor, Table table, string text)
    {
        var row = AddBlankRow(table);
        SetQuestionRowCellWidths(row);

        var middleCell = row.Cells[1];
        var para = middleCell.Blocks.AddParagraph();
        para.TextAlignment = Alignment.Center;
        var run = para.Inlines.AddRun(text);
        run.FontWeight = FontWeights.Bold;
    }

    private static string MergeFirstParagraphIntoHost(string html)
    {
        if (string.IsNullOrWhiteSpace(html)) return html;

        html = html.TrimStart();

        var m = Regex.Match(html, @"^\s*<p\b[^>]*>(.*?)</p\s*>", RegexOptions.Singleline | RegexOptions.IgnoreCase);
        if (!m.Success) return html;

        return html.Substring(0, m.Index) + m.Groups[1].Value + html.Substring(m.Index + m.Length);
    }

    private void AddAttemptRow(RadFlowDocumentEditor editor, Table table, List<PaperDetail> paperDetails)
    {
        var mainRow = AddBlankRow(table);
        SetQuestionRowCellWidths(mainRow);

        // Create nested table inside 2nd cell
        var cell2 = mainRow.Cells[1];
        var nestedTable = cell2.Blocks.AddTable();
        nestedTable.PreferredWidth = new TableWidthUnit(TableWidthUnitType.Percent, 100);
        nestedTable.TableCellPadding = new Padding(0);

        var index = 0;
        foreach (var detail in paperDetails)
        {
            var attemptRow = nestedTable.Rows.AddTableRow();
            var cell1 = attemptRow.Cells.AddTableCell();
            var cell2Nested = attemptRow.Cells.AddTableCell();
            var cell3Nested = attemptRow.Cells.AddTableCell();

            // Set proper widths to prevent wrapping (0.4 inch for letter, matching RichEditDocumentService)
            cell1.PreferredWidth = new TableWidthUnit(TableWidthUnitType.Fixed, 38.4); // 0.4 inch = 38.4 DIPs (increased to prevent "a)" from splitting)
            cell2Nested.PreferredWidth = new TableWidthUnit(TableWidthUnitType.Percent, 70);
            cell3Nested.PreferredWidth = new TableWidthUnit(TableWidthUnitType.Percent, 30);
            
            // Set vertical alignment to top
            cell1.VerticalAlignment = Telerik.Windows.Documents.Flow.Model.Styles.VerticalAlignment.Top;
            cell2Nested.VerticalAlignment = Telerik.Windows.Documents.Flow.Model.Styles.VerticalAlignment.Top;
            cell3Nested.VerticalAlignment = Telerik.Windows.Documents.Flow.Model.Styles.VerticalAlignment.Top;

            var letter = (char)('a' + index);
            cell1.Blocks.AddParagraph().Inlines.AddRun($"{letter})");

            if (!string.IsNullOrEmpty(detail.Description))
            {
                var html = MergeFirstParagraphIntoHost(detail.Description);
                InsertHtmlIntoCell(cell2Nested, html);
            }
            else
            {
                var htmlContent = detail.Description; //ConvertByteArrayToHtml(detail?.DocumentContent);
                InsertHtmlIntoCell(cell2Nested, htmlContent);
            }

            var coNo = GetCoNoString(detail.CoNo ?? 0, detail.Taxonomy ?? 0);
            cell3Nested.Blocks.AddParagraph().Inlines.AddRun(coNo);

            index++;
        }

        // Make nested table borderless
        SetTableBorder(nestedTable);
    }

    private void AddCenteredBold(RadFlowDocumentEditor editor, string text)
    {
        var para = editor.InsertParagraph();
        para.TextAlignment = Alignment.Center;
        var run = para.Inlines.AddRun(text);
        run.FontWeight = FontWeights.Bold;
        run.FontSize = 12;
    }

    private static void SetTableBorder(Table table)
    {
        table.Borders = new TableBorders(
            new Border(BorderStyle.None),
            new Border(BorderStyle.None),
            new Border(BorderStyle.None),
            new Border(BorderStyle.None)
        );

        foreach (var row in table.Rows)
        {
            foreach (var cell in row.Cells)
            {
                cell.Borders = new TableCellBorders(
                    new Border(BorderStyle.None),
                    new Border(BorderStyle.None),
                    new Border(BorderStyle.None),
                    new Border(BorderStyle.None)
                );
            }
        }
    }

    private static void SetQuestionRowCellWidths(TableRow row)
    {
        if (row.Cells.Count < 3)
        {
            while (row.Cells.Count < 3)
                row.Cells.AddTableCell();
        }

        // Set widths (converting inches to DIPs: 1 inch = 96 DIPs)
        // Match RichEditDocumentService: 0.69", 6.0", 2.0" (for marks cell to prevent wrapping)
        row.Cells[0].PreferredWidth = new TableWidthUnit(TableWidthUnitType.Fixed, 66.24); // 0.69 inch = 66.24 DIPs
        row.Cells[1].PreferredWidth = new TableWidthUnit(TableWidthUnitType.Fixed, 576); // 6.0 inch = 576 DIPs
        row.Cells[2].PreferredWidth = new TableWidthUnit(TableWidthUnitType.Fixed, 192); // 2.0 inch = 192 DIPs (increased to prevent wrapping)
        
        // Set vertical alignment to Top for all cells
        foreach (var cell in row.Cells)
        {
            cell.VerticalAlignment = Telerik.Windows.Documents.Flow.Model.Styles.VerticalAlignment.Top;
        }
    }

    private string GetCoNoString(int coNo, int taxonomy)
    {
        var coNoString = coNo > 0 ? $"CO{coNo}" : string.Empty;
        var taxonomyString = taxonomy > 0 ? $"BT{taxonomy}" : string.Empty;
        return $"{coNoString} {taxonomyString}".Trim();
    }

    private void SetDefaultFont(RadFlowDocument document, Section section)
    {
        var defaultStyle = document.StyleRepository.GetStyle("Normal");
        var fontFamily = ThemableFontFamily.FromFontFamily(new System.Windows.Media.FontFamily(_defaultFont));
        defaultStyle.CharacterProperties.FontFamily.LocalValue = fontFamily;
        defaultStyle.CharacterProperties.FontSize.LocalValue = Unit.PointToDip(12);

        section.PageMargins = new Padding(59, 59, 14, 14); // ~1.5cm left, 0.5cm right, 0.4cm top, 0.4cm bottom
        section.PageSize = new Size(816, 1056); // Letter size in points
    }

    private void CreateFooter(Section section)
    {
        var footer = section.Footers.Add();
        var para = footer.Blocks.AddParagraph();
        para.TextAlignment = Alignment.Right;
        
        // Telerik PDF export will handle page numbers automatically
        // For now, add placeholder text that matches RichEditDocumentService format
        para.Inlines.AddRun("\t\t"); // Tabs for spacing
    }

    private void InsertHtmlIntoCell(TableCell cell, string html)
    {
        if (string.IsNullOrWhiteSpace(html))
            return;

        try
        {
            var htmlProvider = new HtmlFormatProvider();
            var fragment = htmlProvider.Import(html);
            
            // Insert content from fragment into cell
            // If the cell already has a paragraph, merge into it; otherwise add new blocks
            var existingParagraphs = cell.Blocks.OfType<Paragraph>().ToList();
            var blocks = fragment.Sections.First().Blocks.ToList();
            
            if (existingParagraphs.Any() && blocks.Any(b => b is Paragraph))
            {
                // Merge first paragraph content into existing paragraph
                var firstPara = blocks.FirstOrDefault(b => b is Paragraph) as Paragraph;
                if (firstPara != null)
                {
                    var existingPara = existingParagraphs.First();
                    foreach (var inline in firstPara.Inlines)
                    {
                        if (inline is Run run)
                        {
                            var newRun = new Run(cell.Document) { Text = run.Text };
                            newRun.FontWeight = run.FontWeight;
                            newRun.FontSize = run.FontSize;
                            newRun.FontFamily = run.FontFamily;
                            existingPara.Inlines.Add(newRun);
                        }
                        else if (inline is ImageInline imageInline)
                        {
                            var newImage = new ImageInline(cell.Document);
                            if (imageInline.Image?.ImageSource != null)
                            {
                                var imageSource = new ImageSource(imageInline.Image.ImageSource.Data, "jpg");
                                newImage.Image.ImageSource = imageSource;
                            }
                            existingPara.Inlines.Add(newImage);
                        }
                    }
                    // Add remaining blocks
                    foreach (var block in blocks.Skip(1))
                    {
                        var clonedBlock = CloneBlock(block, cell.Document);
                        cell.Blocks.Add(clonedBlock);
                    }
                }
            }
            else
            {
                // Add all blocks
                foreach (var block in blocks)
                {
                    var clonedBlock = CloneBlock(block, cell.Document);
                    cell.Blocks.Add(clonedBlock);
                }
            }
        }
        catch (Exception ex)
        {
            LogHandler.LogError(ex);
            // Fallback to plain text
            var para = cell.Blocks.AddParagraph();
            para.Inlines.AddRun(html);
        }
    }

    private BlockBase CloneBlock(BlockBase block, RadFlowDocument targetDocument)
    {
        if (block is Paragraph para)
        {
            var newPara = new Paragraph(targetDocument);
            foreach (var inline in para.Inlines)
            {
                if (inline is Run run)
                {
                    var newRun = new Run(targetDocument) { Text = run.Text };
                    // Copy character properties directly (they are properties, not style properties)
                    newRun.FontWeight = run.FontWeight;
                    newRun.FontSize = run.FontSize;
                    newRun.FontFamily = run.FontFamily;
                    newPara.Inlines.Add(newRun);
                }
                else if (inline is ImageInline imageInline)
                {
                    var newImage = new ImageInline(targetDocument);
                    if (imageInline.Image?.ImageSource != null)
                    {
                        var imageSource = new ImageSource(imageInline.Image.ImageSource.Data, "jpg");
                        newImage.Image.ImageSource = imageSource;
                    }
                    newPara.Inlines.Add(newImage);
                }
            }
            // Copy paragraph properties directly
            newPara.TextAlignment = para.TextAlignment;
            return newPara;
        }
        return new Paragraph(targetDocument);
    }

    #endregion

    #region -- Public Methods --

    public RadFlowDocument CreateWordFile(Paper paper)
    {
        var document = new RadFlowDocument();
        var section = document.Sections.AddSection();
        
        // Set default font and page settings
        SetDefaultFont(document, section);

        // Create a single editor instance - it starts at the beginning of the document
        var editor = new RadFlowDocumentEditor(document);
        
        // Create Header first (at the start of document)
        CreateHeader(paper, document, section, editor);

        // Create Sections (after header) - editor is now positioned after header content
        CreateSections(paper, document, editor);

        // Create Footer
        CreateFooter(section);

        return document;
    }

    public byte[] ExportToPdf(RadFlowDocument document)
    {
        var provider = new PdfFormatProvider();
        return provider.Export(document);
    }

    /*public string ConvertByteArrayToHtml(byte[] bytes)
    {
        if (bytes == null || bytes.Length == 0) return string.Empty;

        try
        {
            // Use RichEditDocumentService to convert RTF to HTML (since Telerik doesn't support RTF directly)
            var richEditService = Bootstrapper.Bootstrapper.Get<IRichEditDocumentService>();
            return richEditService.ConvertByteArrayToHtml(bytes) ?? string.Empty;
        }
        catch (Exception ex)
        {
            LogHandler.LogError(ex);
            // Fallback: try to read as text
            try
            {
                using var stream = new MemoryStream(bytes);
                using var reader = new StreamReader(stream);
                return reader.ReadToEnd();
            }
            catch
            {
                return string.Empty;
            }
        }
    }*/

    #endregion
}
