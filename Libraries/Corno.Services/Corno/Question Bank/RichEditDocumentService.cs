using Corno.Data.Corno.Question_Bank;
using Corno.Data.Corno.Question_Bank.Models;
using Corno.Globals.Constants;
using Corno.Globals.Enums;
using Corno.Logger;
using Corno.Services.Corno.Masters.Interfaces;
using Corno.Services.Corno.Question_Bank.Interfaces;
using DevExpress.Drawing.Printing;
using DevExpress.Office.Utils;
using DevExpress.XtraPrinting.Native;
using DevExpress.XtraRichEdit;
using DevExpress.XtraRichEdit.API.Native;
using EnumsNET;
using HtmlAgilityPack;
using Kendo.Mvc.Extensions;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using Document = DevExpress.XtraRichEdit.API.Native.Document;
using ParagraphAlignment = DevExpress.XtraRichEdit.API.Native.ParagraphAlignment;
using Table = DevExpress.XtraRichEdit.API.Native.Table;

namespace Corno.Services.Corno.Question_Bank;

public class RichEditDocumentService : BaseService, IRichEditDocumentService
{
    #region -- Constructors --

    public RichEditDocumentService(ICourseService courseService,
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
    private bool _includeModelAnswers;
    private bool _compactSpacing;
    #endregion

    #region -- Private Methods --

    private void CreateHeader(Paper paper, Document document)
    {
        var course = _courseService.GetById(paper.CourseId ?? 0);
        var coursePart = _coursePartService.GetById(paper.CoursePartId ?? 0);
        var subject = _subjectService.GetById(paper.SubjectId ?? 0);

        document.BeginUpdate();
        document.AppendText($"Total No. of Questions: {paper.NoOfQuestions}\t\t\t\t\t\t\t\t\t Seat No.:\n\n");
        document.AppendText("");
        var range = document.AppendText("BHARATI VIDYAPEETH (DEEMED TO BE UNIVERSITY) PUNE, INDIA\n" +
                                        $"{course?.Name?.ToUpper()}\n" +
                                        $"{coursePart.Name}\n " +
                                        $"SUBJECT : ({subject.Code}) {subject.Name?.ToUpper()}");
        if ((paper.BranchId ?? 0) > 0)
        {
            var branchService = Bootstrapper.Bootstrapper.Get<IBranchService>();
            var branch = branchService.GetById(paper.BranchId ?? 0);
            document.AppendText($"\nBranch : {branch.Name}");
        }
        document.InsertText(document.Range.End, "\n");

        // Make text bold and center
        MakeTextBoldAndCenter(document, range);

        var maxMarks = subject.SubjectCategoryDetails
            .Where(d => _theoryCategories.Contains(d.CategoryId))
            .Sum(d => d.MaxMarks);
        var instanceService = Bootstrapper.Bootstrapper.Get<IInstanceService>();
        var instance = instanceService.GetViewModel(paper.InstanceId ?? 0);
        document.AppendText($"Session: {instance?.Name}\t\t\t\t\t\t\t\t\t Time:\n");
        document.AppendText($"Day & Date: \t\t\t\t\t\t\t\t\t\t\t Max Marks: {maxMarks}");
        //document.AppendText($"Date: \t\t\t\t\t\t\t\t\t\t\t\t Max Marks:  {paper.MaxMarks}");

        // Add horizontal line
        //AddHorizontalLine(document);

        //var blankRange = document.InsertText(document.Range.End, "\n");

        // Add Instructions
        AddInstructions(document, paper);

        document.InsertText(document.Range.End, " ");

        // Add horizontal line
        //AddHorizontalLine(document);

        document.InsertText(document.Range.End, "\n");
    }

    private string BuildMiddleCellHtml(string htmlText, PaperDetail paperDetail)
    {
        if (string.IsNullOrEmpty(htmlText))
            htmlText = string.Empty;

        if (!_includeModelAnswers || paperDetail == null || string.IsNullOrWhiteSpace(paperDetail.ModelAnswer))
            return PrepareHtmlForInsert(htmlText);

        return PrepareHtmlForInsert(htmlText + "<p><strong>Model Answer:</strong></p>" + paperDetail.ModelAnswer);
    }

    private string PrepareHtmlForInsert(string html)
    {
        if (string.IsNullOrEmpty(html))
            return html ?? string.Empty;
        return _compactSpacing ? NormalizeHtmlForPreview(html) : html;
    }

    private static string NormalizeHtmlForPreview(string html)
    {
        if (string.IsNullOrWhiteSpace(html))
            return html ?? string.Empty;

        // Preserve mid-line spaces/nbsp; only collapse stacked breaks and empty paragraphs.
        html = Regex.Replace(html, @"(?:<br\s*/?>\s*){2,}", "<br/>", RegexOptions.IgnoreCase);
        html = Regex.Replace(html, @"<p[^>]*>\s*(?:<br\s*/?>)?\s*</p>", string.Empty, RegexOptions.IgnoreCase);

        try
        {
            var doc = new HtmlAgilityPack.HtmlDocument();
            doc.LoadHtml(html);

            TrimTextNodeLineEdges(doc);
            RemoveEmptyPreviewParagraphs(doc);

            HtmlNode previousBr = null;
            foreach (var br in doc.DocumentNode.SelectNodes("//br")?.ToList() ?? [])
            {
                if (previousBr != null && IsAdjacentBreak(previousBr, br))
                {
                    br.Remove();
                    continue;
                }
                previousBr = br;
            }

            // Paragraphs that become empty after edge-trim should also be removed.
            RemoveEmptyPreviewParagraphs(doc);

            return doc.DocumentNode.InnerHtml;
        }
        catch (Exception ex)
        {
            LogHandler.LogError(ex);
            return html;
        }
    }

    /// <summary>
    /// Trims leading/trailing whitespace (including NBSP) on each line of text nodes,
    /// while preserving intentional mid-line spaces and NBSP.
    /// </summary>
    private static void TrimTextNodeLineEdges(HtmlAgilityPack.HtmlDocument doc)
    {
        var textNodes = doc.DocumentNode.SelectNodes("//text()")?.OfType<HtmlTextNode>().ToList();
        if (textNodes == null || textNodes.Count == 0)
            return;

        foreach (var textNode in textNodes)
        {
            var original = textNode.Text;
            if (string.IsNullOrEmpty(original))
                continue;

            var decoded = HtmlEntity.DeEntitize(original);
            var trimmed = TrimLineEdges(decoded);
            if (!string.Equals(trimmed, decoded, StringComparison.Ordinal))
                textNode.Text = trimmed;
        }
    }

    private static string TrimLineEdges(string text)
    {
        if (string.IsNullOrEmpty(text))
            return text;

        var lines = text.Split(["\r\n", "\n", "\r"], StringSplitOptions.None);
        for (var i = 0; i < lines.Length; i++)
            lines[i] = lines[i].Trim();

        if (lines.Length == 1)
            return lines[0];

        var separator = text.Contains("\r\n") ? "\r\n" : text.Contains("\n") ? "\n" : "\r";
        return string.Join(separator, lines);
    }

    private static void RemoveEmptyPreviewParagraphs(HtmlAgilityPack.HtmlDocument doc)
    {
        var emptyParagraphs = doc.DocumentNode.SelectNodes("//p")?
            .Where(p =>
                string.IsNullOrWhiteSpace(HtmlEntity.DeEntitize(p.InnerText ?? string.Empty)) &&
                p.SelectNodes(".//img|.//math|.//table|.//object|.//embed") == null)
            .ToList();
        emptyParagraphs?.ForEach(p => p.Remove());
    }

    private static bool IsAdjacentBreak(HtmlNode previousBr, HtmlNode currentBr)
    {
        var node = previousBr.NextSibling;
        while (node != null && node != currentBr)
        {
            if (node.NodeType == HtmlNodeType.Text && !string.IsNullOrWhiteSpace(node.InnerText))
                return false;
            if (node.NodeType == HtmlNodeType.Element &&
                !string.Equals(node.Name, "br", StringComparison.OrdinalIgnoreCase))
                return false;
            node = node.NextSibling;
        }
        return node == currentBr;
    }

    private void CompactInsertedParagraphs(Document document, DocumentRange range)
    {
        if (!_compactSpacing || range == null)
            return;

        var pp = document.BeginUpdateParagraphs(range);
        pp.SpacingBefore = 0;
        pp.SpacingAfter = 0;
        pp.LineSpacingType = ParagraphLineSpacing.Single;
        document.EndUpdateParagraphs(pp);
    }

    private void CreateSections(Paper paper, Document document)
    {
        var tableSections = document.Tables.Create(document.Range.End, 1, 3);
        tableSections.MarginRight = 0f;
        tableSections.MarginRight = 0f;

        var structure = _structureService.GetExisting(paper);
        var sectionNos = structure.StructureDetails.Select(d => d.SectionNo ?? 0)
            .Distinct()
            .ToList();
        //var miscMasterService = Bootstrapper.Bootstrapper.Get<IMiscMasterService>();
        foreach (var sectionNo in sectionNos)
        {
            /*var sectionNo = sectionIndex + 1;

            // Add Section row
            if (structure.NoOfSections > 1)
                AddSectionRow(document, tableSections, sectionNo);*/
            var isSectionMcQ = structure.StructureDetails
                .All(d => d.SectionNo == sectionNo && d.QuestionTypeId == (int)QuestionType.Mcq);
            if (isSectionMcQ)
            {
                AddSectionRow(document, tableSections, sectionNo);
                AddMcqQuestionRow(document, tableSections, structure.StructureDetails.FirstOrDefault(),
                    "MCQs");
            }
            else if (sectionNos.Count > 1)
            {
                AddSectionRow(document, tableSections, sectionNo);
            }

            var questionGroups = structure.StructureDetails
                .Where(d => d.SectionNo == sectionNo)
                .GroupBy(d => d.QuestionNo);
            foreach (var questionGroup in questionGroups)
            {
                /*var paperDetails = paper.PaperDetails.Where(d =>
                        d.QuestionNo == structureDetail.SerialNo).ToList();*/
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
                                // Single option: show as direct question (same as Long Answer).
                                if (paperDetails.Count == 1)
                                {
                                    var paperDetail = paperDetails[0];
                                    var htmlText = ConvertByteArrayToHtml(paperDetail);
                                    coNo = GetCoNoString(paperDetail?.CoNo ?? 0, paperDetail?.Taxonomy ?? 0);
                                    AddQuestionRow(document, tableSections, structureDetail, htmlText, coNo, 1,
                                        paperDetail);
                                }
                                else
                                {
                                    // Add Question text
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
                                    coNo = string.Empty;
                                    AddQuestionRow(document, tableSections, structureDetail, attemptText, coNo,
                                        paperDetails.Count);
                                    AddAttemptRow(document, tableSections, paperDetails);
                                }
                            }
                                break;
                            case QuestionType.Mcq:
                                //foreach (var htmlText in paperDetails.Select(paperDetail => ConvertByteArrayToHtml(paperDetail.DocumentContent)))
                                foreach (var paperDetail in paperDetails)
                                {
                                    var htmlText = ConvertByteArrayToHtml(paperDetail);
                                    coNo = GetCoNoString(paperDetail?.CoNo ?? 0, paperDetail?.Taxonomy ?? 0); //$"CO{paperDetail.CoNo} BT{paperDetail.Taxonomy}";
                                    AddMcqRow(document, tableSections, paperDetail, htmlText, coNo);
                                }
                                break;
                            default:
                                for (var index = 0; index < paperDetails.Count; index++)
                                {
                                    var paperDetail = paperDetails[index];
                                    var htmlText = ConvertByteArrayToHtml(paperDetail);
                                    coNo = GetCoNoString(paperDetail?.CoNo ?? 0, paperDetail?.Taxonomy ?? 0); //$"CO{paperDetail?.CoNo} BT{paperDetail.Taxonomy}";
                                    AddQuestionRow(document, tableSections, structureDetail, htmlText, coNo, 1, paperDetail);
                                    if (index < paperDetails.Count - 1)
                                        AddOrRow(document, tableSections);
                                }
                                break;
                        }
                        /*if (structureDetail.QuestionTypeId.ToInt() == (int)QuestionType.LongAnswer)
                        {
                            for (var index = 0; index < paperDetails.Count; index++)
                            {
                                var paperDetail = paperDetails[index];
                                var htmlText = ConvertByteArrayToHtml(paperDetail.DocumentContent);
                                AddQuestionRow(document, tableSections, structureDetail, htmlText);
                                if (index < paperDetails.Count - 1)
                                    AddOrRow(document, tableSections);
                            }
                        }
                        else
                        {
                            // Add Question text
                            string[] words =
                                { "ZERO", "ONE", "TWO", "THREE", "FOUR", "FIVE", "SIX", "SEVEN", "EIGHT", "NINE", "TEN" };
                            var attemptText = $"Attempt ANY {words[structureDetail.AttemptCount ?? 0]} of the following: ({questionType})";
                            AddQuestionRow(document, tableSections, structureDetail, attemptText, paperDetails.Count);
                            AddAttemptRow(document, tableSections, paperDetails);
                        }*/
                        break;
                    default:
                        {
                            // Add Question text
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
                            AddQuestionRow(document, tableSections, structureDetail, attemptText, string.Empty, paperDetails.Count);
                            AddAttemptRow(document, tableSections, paperDetails);
                        }
                        break;
                }
                /*switch (structureDetail.AttemptCount)
                {
                    case 0:
                    case 1:
                        for (var index = 0; index < paperDetails.Count; index++)
                        {
                            var paperDetail = paperDetails[index];
                            var htmlText = ConvertByteArrayToHtml(paperDetail.DocumentContent);
                            AddQuestionRow(document, tableSections, structureDetail, htmlText);
                            if (index < paperDetails.Count - 1)
                                AddOrRow(document, tableSections);
                        }

                        break;
                    default:
                        // Add Question text
                        string[] words =
                            { "ZERO", "ONE", "TWO", "THREE", "FOUR", "FIVE", "SIX", "SEVEN", "EIGHT", "NINE", "TEN" };
                        var attemptText = $"Attempt ANY {words[structureDetail.AttemptCount ?? 0]} of the following:";
                        AddQuestionRow(document, tableSections, structureDetail, attemptText, paperDetails.Count);
                        AddAttemptRow(document, tableSections, paperDetails);
                        /*for (var index = 0; index < paperDetails.Count; index++)
                        {
                            var description = $"{(char)('a' + index)}) {paperDetails[index].Description}";
                            AddAttemptRow(document, table, description);
                        }#1#
                        break;
                }*/

                AddBlankRow(tableSections);
            }

            // Add blank row
            //AddBlankRow(table);
        }

        // Add End ***** row
        AddEndRow(document, tableSections);

        // Make table border less
        SetTableBorder(tableSections, TableBorderLineStyle.Nil);
        if (tableSections.Rows.Count > 1)
            tableSections.Rows.RemoveAt(0);
    }

    private static void AddHorizontalLine(Document document)
    {
        var tableHorizontalLine = document.Tables.Create(document.Range.End, 1, 1, AutoFitBehaviorType.AutoFitToWindow);

        tableHorizontalLine.BeginUpdate();

        //tableHorizontalLine.TableLayout = TableLayoutType.Autofit;

        tableHorizontalLine.Borders.Left.LineStyle = TableBorderLineStyle.Nil;
        tableHorizontalLine.Borders.Top.LineStyle = TableBorderLineStyle.Nil;
        tableHorizontalLine.Borders.Right.LineStyle = TableBorderLineStyle.Nil;
        tableHorizontalLine.Borders.Bottom.LineStyle = TableBorderLineStyle.Single;

        tableHorizontalLine.EndUpdate();
    }

    private void AddInstructions(Document document, Paper paper)
    {
        /*// Notes below text
        document.AppendText("NB:");*/

        var subject = _subjectService.GetById(paper.SubjectId ?? 0);

        var tableInstructions = document.Tables.Create(document.Range.End, 1, 2, AutoFitBehaviorType.AutoFitToWindow);

        tableInstructions.BeginUpdate();

        // Note Below 
        var row = AddBlankRow(tableInstructions);
        document.InsertText(row.Cells[0].Range.Start, "NB :");

        var index = 1;
        foreach (var instruction in subject?.SubjectInstructionDetails
                     .Where(p => p.PaperCategoryId == paper.PaperCategoryId)
                     .OrderBy(p => p.SerialNo).ToList()!)
        {
            row = AddBlankRow(tableInstructions);
            //SetInstructionRowCellWidths(row);

            document.InsertText(row.Cells[0].Range.Start, $"{index++}.");
            document.InsertText(row.Cells[1].Range.Start, instruction.Description);
        }

        // Make table border less
        //SetTableBorder(tableInstructions, TableBorderLineStyle.Nil);
        if (tableInstructions.Rows.Count > 1)
            tableInstructions.Rows.RemoveAt(0);

        // Iterate through the rows and cells to set the borders
        foreach (var tableRow in tableInstructions.Rows)
        {
            foreach (var cell in tableRow.Cells)
            {
                if (cell.Index == 0) // For first cell
                {
                    cell.PreferredWidthType = WidthType.Fixed;
                    cell.PreferredWidth = 2F;
                }
                else
                {
                    cell.PreferredWidthType = WidthType.Auto;
                }

                // Clear all borders
                cell.Borders.Left.LineStyle = TableBorderLineStyle.None;
                cell.Borders.Right.LineStyle = TableBorderLineStyle.None;
                cell.Borders.Top.LineStyle = TableBorderLineStyle.None;
                cell.Borders.Bottom.LineStyle = TableBorderLineStyle.None;

                // Set top border for the first row
                if (tableRow.Index == 0)
                {
                    cell.Borders.Top.LineStyle = TableBorderLineStyle.Single;
                }

                // Set bottom border for the last row
                if (tableRow.Index == tableInstructions.Rows.Count - 1)
                {
                    cell.Borders.Bottom.LineStyle = TableBorderLineStyle.Single;
                }
            }

            // Merge all cells of first row.
            if (tableRow.Index == 0)
                tableInstructions.MergeCells(tableRow.Cells[0], tableRow.Cells[1]);
        }
        /*tableInstructions.TableLayout = TableLayoutType.Autofit;
        //tableInstructions.PreferredWidthType = WidthType.None;
        tableInstructions.ForEachCell((cell, rowIndex, cellIndex) =>
        {
            cell.PreferredWidthType = WidthType.Auto;
        });*/

        tableInstructions.EndUpdate();
    }

    private static TableRow AddBlankRow(Table table)
    {
        return table.Rows.Append();
    }

    private void AddSectionRow(Document document, Table table, int sectionNo)
    {
        string[] romanNumerals = { "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX", "X" };

        var row = AddBlankRow(table);
        SetQuestionRowCellWidths(row);

        MakeTextBoldAndCenter(document, row.Cells[1].Range);

        document.InsertText(row.Cells[1].Range.Start, $"SECTION - {romanNumerals[sectionNo - 1]}");

        // Add blank row
        AddBlankRow(table);
    }

    private void AddQuestionRow(Document document, Table table, StructureDetail structureDetail, string htmlText, 
        string coNo, int questionCount = 1, PaperDetail paperDetail = null)
    {
        table.BeginUpdate();

        // Set fixed width for the first column
        // Add Question
        var row = AddBlankRow(table);
        SetQuestionRowCellWidths(row);

        // Insert first cell
        document.InsertText(row.Cells[0].Range.Start, $"Q. {structureDetail.QuestionNo}");

        // Insert second cell
        var middleHtml = ConvertHtmlBreaksToParagraphs(BuildMiddleCellHtml(htmlText, paperDetail));
        var questionRange = document.InsertHtmlText(row.Cells[1].Range.Start, middleHtml);
        CompactInsertedParagraphs(document, questionRange);

        // Insert third cell
        var coNoRange = document.InsertText(row.Cells[2].Range.Start,
            questionCount > 1 ? $"{coNo} ({structureDetail.Marks}x{structureDetail.AttemptCount})" : $"{coNo} ({structureDetail.Marks})");
        AlignParagraphs(document, coNoRange, ParagraphAlignment.Right);

        table.EndUpdate();

        // After EndUpdate so HTML text-align:justify styles do not override alignment.
        FormatInsertedQuestionHtml(document, row.Cells[1].Range, QuestionContentWidthInches);
    }

    private void AddMcqQuestionRow(Document document, Table table,
        StructureDetail structureDetail, string htmlText)
    {
        table.BeginUpdate();

        // Set fixed width for the first column
        // Add Question
        var row = AddBlankRow(table);
        SetQuestionRowCellWidths(row);

        // Insert first cell
        document.InsertText(row.Cells[0].Range.Start, $"Q. {structureDetail.QuestionNo}");

        // Insert second cell
        var questionRange = document.InsertHtmlText(row.Cells[1].Range.Start,
            ConvertHtmlBreaksToParagraphs(PrepareHtmlForInsert(htmlText)));
        CompactInsertedParagraphs(document, questionRange);

        table.EndUpdate();

        FormatInsertedQuestionHtml(document, row.Cells[1].Range, QuestionContentWidthInches);
    }

    private void AddMcqRow(Document document, Table table,
        PaperDetail paperDetail, string htmlText, string coNo, int questionCount = 1)
    {
        table.BeginUpdate();

        // Set fixed width for the first column
        // Add Question
        var row = AddBlankRow(table);
        SetQuestionRowCellWidths(row);

        // Insert first cell
        document.InsertText(row.Cells[0].Range.Start, $"{paperDetail.SerialNo})");

        // Insert second cell
        var middleHtml = ConvertHtmlBreaksToParagraphs(BuildMiddleCellHtml(htmlText, paperDetail));
        var questionRange = document.InsertHtmlText(row.Cells[1].Range.Start, middleHtml);
        CompactInsertedParagraphs(document, questionRange);

        // Insert third cell
        document.InsertText(row.Cells[2].Range.Start, $"{coNo}  ({paperDetail.Marks})");

        table.EndUpdate();

        FormatInsertedQuestionHtml(document, row.Cells[1].Range, QuestionContentWidthInches);
    }

    private void AddOrRow(Document document, Table table)
    {
        UpdateMiddleCellOnly(document, table, "OR");
    }

    private void AddEndRow(Document document, Table table)
    {
        UpdateMiddleCellOnly(document, table, "* * * * * *");
    }

    private void UpdateMiddleCellOnly(Document document, Table table, string text)
    {
        // Add Row
        var row = AddBlankRow(table);
        SetQuestionRowCellWidths(row);

        /*row.Cells[1].Style.Bold = true;
        row.Cells[1].Style.Italic = false;
        row.Cells[1].Style.Alignment = ParagraphAlignment.Center;*/

        MakeTextBoldAndCenter(document, row.Cells[1].Range);

        document.InsertText(row.Cells[1].Range.Start, text);
    }

    // Remove only the first <p>...</p> pair, keep its inner HTML
    static string MergeFirstParagraphIntoHost(string html)
    {
        if (string.IsNullOrWhiteSpace(html)) return html;

        html = html.TrimStart();

        // Match the very first <p ...>...</p> (non-greedy)
        var m = Regex.Match(html, @"^\s*<p\b[^>]*>(.*?)</p\s*>", RegexOptions.Singleline | RegexOptions.IgnoreCase);
        if (!m.Success) return html;

        // Replace the whole match with its inner content (group 1)
        return html.Substring(0, m.Index) + m.Groups[1].Value + html.Substring(m.Index + m.Length);
    }

    private void AddAttemptRow(Document document, Table table, List<PaperDetail> paperDetails)
    {
        var index = 0;
        foreach (var detail in paperDetails)
        {
            table.BeginUpdate();

            var attemptRow = AddBlankRow(table);
            SetQuestionRowCellWidths(attemptRow);

            var middleCell = attemptRow.Cells[1];
            var letterWidth = Units.InchesToDocumentsF(0.4F);
            // Right padding on content forces wrap before the cell edge (avoids last-char clip).
            var contentRightPadding = Units.InchesToDocumentsF(0.17F);
            var usableWidth = middleCell.PreferredWidth
                - middleCell.LeftPadding
                - middleCell.RightPadding;
            var contentWidth = usableWidth - letterWidth;

            var nestedTable = document.Tables.Create(
                middleCell.Range.Start, 1, 2, AutoFitBehaviorType.FixedColumnWidth);

            nestedTable.BeginUpdate();
            nestedTable.PreferredWidthType = WidthType.Fixed;
            nestedTable.PreferredWidth = usableWidth;

            var nestedRow = AddBlankRow(nestedTable);
            nestedRow.Cells[0].PreferredWidthType = WidthType.Fixed;
            nestedRow.Cells[0].PreferredWidth = letterWidth;
            nestedRow.Cells[0].VerticalAlignment = TableCellVerticalAlignment.Top;
            nestedRow.Cells[0].WordWrap = false;
            nestedRow.Cells[1].PreferredWidthType = WidthType.Fixed;
            nestedRow.Cells[1].PreferredWidth = contentWidth;
            nestedRow.Cells[1].VerticalAlignment = TableCellVerticalAlignment.Top;
            nestedRow.Cells[1].WordWrap = true;
            nestedRow.Cells[1].RightPadding = contentRightPadding;

            var letter = (char)('a' + index);
            document.InsertText(nestedRow.Cells[0].Range.Start, $"{letter})");

            DocumentRange htmlRange = null;
            if (!string.IsNullOrEmpty(detail.Description))
            {
                var htmlContent = ConvertByteArrayToHtml(detail);
                var html = MergeFirstParagraphIntoHost(htmlContent);
                html = ConvertHtmlBreaksToParagraphs(BuildMiddleCellHtml(html, detail));
                htmlRange = document.InsertHtmlText(nestedRow.Cells[1].Range.Start, html);
                CompactInsertedParagraphs(document, htmlRange);
            }
            else
            {
                var htmlContent = ConvertByteArrayToHtml(detail);
                var html = ConvertHtmlBreaksToParagraphs(BuildMiddleCellHtml(htmlContent, detail));
                htmlRange = document.InsertHtmlText(nestedRow.Cells[1].Range.Start, html);
                CompactInsertedParagraphs(document, htmlRange);
            }

            if (nestedTable.Rows.Count > 1)
                nestedTable.Rows.RemoveAt(0);

            SetTableBorder(nestedTable, TableBorderLineStyle.Nil);
            nestedTable.EndUpdate();

            // Apply after EndUpdate so HTML paragraph styles do not win over alignment.
            var attemptContentInches = Units.DocumentsToInchesF(contentWidth - contentRightPadding);
            FormatInsertedQuestionHtml(document, nestedTable.Rows[0].Cells[1].Range, attemptContentInches);

            var coNo = GetCoNoString(detail.CoNo ?? 0, detail.Taxonomy ?? 0);
            var coNoRange = document.InsertText(attemptRow.Cells[2].Range.Start, coNo);
            AlignParagraphs(document, coNoRange, ParagraphAlignment.Right);

            table.EndUpdate();
            index++;
        }
    }

    //private void AddAttemptRow(Document document, Table table, List<PaperDetail> paperDetails)
    //{
    //    var mainRow = AddBlankRow(table);
    //    SetQuestionRowCellWidths(mainRow);
    //    //table.MergeCells(mainRow.Cells[1], mainRow.Cells[2]);

    //    var tableAttempt = document.Tables.Create(mainRow.Cells[1].Range.Start, 1, 3,
    //        AutoFitBehaviorType.AutoFitToContents);

    //    tableAttempt.BeginUpdate();

    //    var index = 0;
    //    foreach (var detail in paperDetails)
    //    {
    //        var attemptRow = AddBlankRow(tableAttempt);
    //        SetAttemptRowCellWidths(attemptRow);
    //        var letter = (char)('a' + index);
    //        document.InsertHtmlText(attemptRow.Cells[0].Range.Start, $"{letter})");

    //        // Insert HTML content

    //        if (!string.IsNullOrEmpty(detail.Description))
    //        {
    //            var html = MergeFirstParagraphIntoHost(detail.Description);
    //            document.InsertHtmlText(attemptRow.Cells[1].Range.Start, html);
    //        }
    //        else
    //        {
    //            var htmlContent = ConvertByteArrayToHtml(detail?.DocumentContent);
    //            document.InsertHtmlText(attemptRow.Cells[1].Range.Start, htmlContent);
    //        }

    //        var coNo = $"CO{detail?.CoNo} BT{detail.Taxonomy}";
    //        document.InsertHtmlText(attemptRow.Cells[2].Range.Start, coNo);

    //        index++;
    //    }

    //    // Make table border less
    //    SetTableBorder(tableAttempt, TableBorderLineStyle.Nil);
    //    if (tableAttempt.Rows.Count > 1)
    //        tableAttempt.Rows.RemoveAt(0);

    //    tableAttempt.EndUpdate();
    //}

    private void MakeTextBoldAndCenter(Document document, DocumentRange range)
    {
        // Make the text bold and center-aligned
        var cp = document.BeginUpdateCharacters(range);
        cp.Bold = true;
        cp.Italic = false;
        cp.Underline = UnderlineType.None;
        document.EndUpdateCharacters(cp);

        AlignParagraphs(document, range, ParagraphAlignment.Center);
    }

    private void AlignParagraphs(Document document, DocumentRange range, ParagraphAlignment alignment)
    {
        var pp = document.BeginUpdateParagraphs(range);
        pp.Alignment = alignment;
        pp.Style.FontName = _defaultFont;
        pp.Style.FontSize = 12F;
        if (_compactSpacing)
        {
            pp.SpacingBefore = 0;
            pp.SpacingAfter = 0;
            pp.LineSpacingType = ParagraphLineSpacing.Single;
        }
        document.EndUpdateParagraphs(pp);
    }

    // Middle question column width from SetQuestionRowCellWidths (cells[1] = 6.4").
    private const float QuestionContentWidthInches = 6.2F;

    /// <summary>
    /// Neutralize CSS justify/line-height and turn &lt;br&gt; into paragraph breaks so each
    /// visual line can be left-aligned when it fits on one line (editor-like vertical spacing).
    /// </summary>
    private static string ConvertHtmlBreaksToParagraphs(string html)
    {
        if (string.IsNullOrEmpty(html))
            return html ?? string.Empty;

        // Description HTML often has text-align:justify and line-height > 1 — that adds gaps in preview.
        html = Regex.Replace(html, @"text-align\s*:\s*justify", "text-align:left", RegexOptions.IgnoreCase);
        // Stop at ';' or '}' — if line-height is the last CSS property (no ';'),
        // [^;]+ would otherwise eat past '}' and destroy the HTML (blank questions in preview).
        html = Regex.Replace(html, @"line-height\s*:\s*[^;""'}]+;?", "line-height:1;", RegexOptions.IgnoreCase);
        // Do not rewrite margin via regex — same trailing-property bug; SpacingBefore/After=0 handles it.
        html = Regex.Replace(html, @"<br\s*/?>", "</p><p>", RegexOptions.IgnoreCase);
        html = Regex.Replace(html, @"<p[^>]*>\s*</p>", string.Empty, RegexOptions.IgnoreCase);
        return html;
    }

    /// <summary>
    /// Match MathType editor: no extra vertical gaps; left for single-line, justify only when wrapping.
    /// </summary>
    private void FormatInsertedQuestionHtml(Document document, DocumentRange range, float maxWidthInches)
    {
        if (range == null)
            return;

        var paragraphs = document.Paragraphs.Get(range);
        foreach (Paragraph paragraph in paragraphs)
        {
            var text = (document.GetText(paragraph.Range) ?? string.Empty)
                .Replace("\v", " ")
                .Replace("\u2028", " ")
                .Replace("\r", " ")
                .Replace("\n", " ")
                .Trim();

            // Prefer left for short/single-line text (exam stems & MCQ options).
            var alignment = text.Length <= 100 || TextFitsOnSingleLine(text, maxWidthInches)
                ? ParagraphAlignment.Left
                : ParagraphAlignment.Justify;

            var pp = document.BeginUpdateParagraphs(paragraph.Range);
            pp.Alignment = alignment;
            pp.Style.FontName = _defaultFont;
            pp.Style.FontSize = 12F;
            // Always collapse vertical spacing so preview matches the editor (independent of compactSpacing).
            pp.SpacingBefore = 0;
            pp.SpacingAfter = 0;
            pp.LineSpacingType = ParagraphLineSpacing.Single;
            document.EndUpdateParagraphs(pp);
        }
    }

    private bool TextFitsOnSingleLine(string text, float maxWidthInches)
    {
        if (string.IsNullOrWhiteSpace(text))
            return true;

        try
        {
            var maxWidthPoints = maxWidthInches * 72f;
            using var font = new Font(_defaultFont, 12f, FontStyle.Regular, GraphicsUnit.Point);
            using var image = new Bitmap(1, 1);
            using var graphics = Graphics.FromImage(image);
            graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
            var size = graphics.MeasureString(text, font, int.MaxValue, StringFormat.GenericTypographic);
            return size.Width <= maxWidthPoints * 0.98f;
        }
        catch
        {
            // If measurement fails, keep left — never stretch short lines.
            return true;
        }
    }

    private static void SetTableBorder(Table table, TableBorderLineStyle borderLineStyle)
    {
        table.Borders.Top.LineStyle = borderLineStyle;
        table.Borders.Bottom.LineStyle = borderLineStyle;
        table.Borders.Left.LineStyle = borderLineStyle;
        table.Borders.Right.LineStyle = borderLineStyle;

        foreach (var attemptRow in table.Rows)
        {
            foreach (var cell in attemptRow.Cells)
                SetTableCellBorder(cell, borderLineStyle);
        }
    }

    private static void SetInstructionRowCellWidths(TableRow row)
    {
        row.Cells[0].PreferredWidthType = WidthType.Auto;
        row.Cells[1].PreferredWidthType = WidthType.Auto;
        //SetTableCellWidth(row.Cells[0], WidthType.Fixed, TableCellVerticalAlignment.Center,true, 0.05F);
        //SetTableCellWidth(row.Cells[1], WidthType.Auto, TableCellVerticalAlignment.Center, true, 5F);
        /*SetTableCellWidth(row.Cells[0], 0.5f);
        SetTableCellWidth(row.Cells[1], 4.2F);*/
    }

    private static void SetQuestionRowCellWidths(TableRow row)
    {
        SetTableCellWidth(row.Cells[0], 0.69F);
        SetTableCellWidth(row.Cells[1], WidthType.Fixed, TableCellVerticalAlignment.Top, true, 6.4F);
        SetTableCellWidth(row.Cells[2], 1.6F);
        // Keep CoNo / marks off the page edge
        row.Cells[2].RightPadding = Units.InchesToDocumentsF(0.2F);
    }

    private static void SetAttemptRowCellWidths(TableRow row)
    {
        // Set width in middle question row. Width : 5.4inch
        SetTableCellWidth(row.Cells[0], 0.4F);
        SetTableCellWidth(row.Cells[1], 6F);
        SetTableCellWidth(row.Cells[2], 2.0F);
    }

    private static void SetTableCellWidth(TableCell cell, WidthType widthType,
        TableCellVerticalAlignment verticalAlignment, bool wordWrap,
        float widthInInches)
    {
        cell.PreferredWidthType = widthType;
        cell.VerticalAlignment = verticalAlignment;
        cell.PreferredWidth = Units.InchesToDocumentsF(widthInInches); // 1 inch
        cell.WordWrap = wordWrap;
    }

    private static void SetTableCellWidth(TableCell cell, float widthInInches)
    {
        cell.PreferredWidthType = WidthType.Fixed;
        cell.VerticalAlignment = TableCellVerticalAlignment.Top;
        cell.PreferredWidth = Units.InchesToDocumentsF(widthInInches); // 1 inch
        cell.WordWrap = false;
    }

    private static void SetTableCellBorder(TableCell cell, TableBorderLineStyle borderLineStyle)
    {
        cell.Borders.Left.LineStyle = borderLineStyle;
        cell.Borders.Right.LineStyle = borderLineStyle;
        cell.Borders.Top.LineStyle = borderLineStyle;
        cell.Borders.Bottom.LineStyle = borderLineStyle;
    }

    private string GetCoNoString(int coNo, int taxonomy)
    {
        var coNoString = coNo > 0 ? $"CO{coNo}" : string.Empty;
        var taxonomyString = taxonomy > 0 ? $"BT{taxonomy}" : string.Empty;
        return $"{coNoString} {taxonomyString}";
    }

    /// <summary>
    /// Replaces MathML &lt;math&gt;...&lt;/math&gt; blocks in the HTML with &lt;img&gt; tags
    /// containing base64-encoded images. This allows DevExpress RichEdit to render
    /// MathType equations which are stored as MathML in the Description field.
    /// </summary>
    /// <param name="html">HTML content that may contain MathML equations.</param>
    /// <returns>HTML with MathML replaced by images where possible.</returns>
    private string ReplaceMathMlWithImages(string html)
    {
        if (string.IsNullOrWhiteSpace(html))
            return html;

        // Match any <math ...>...</math> block, non-greedy, across lines
        var mathRegex = new Regex(
            @"<math\b[^>]*>.*?</math>",
            RegexOptions.Singleline | RegexOptions.IgnoreCase);

        return mathRegex.Replace(html, match =>
        {
            var mathMl = match.Value;

            // Render the MathML to an image (PNG/SVG) using your preferred backend.
            // NOTE: You must implement the actual rendering logic in RenderMathMlToPng.
            var pngBytes = RenderMathMlToPng(mathMl);

            if (pngBytes == null || pngBytes.Length == 0)
            {
                // If rendering fails or is not yet implemented, keep the original MathML
                // so browser-based views (with MathJax, etc.) can still render it.
                return mathMl;
            }

            var base64 = Convert.ToBase64String(pngBytes);
            return $"<img src=\"data:image/png;base64,{base64}\" alt=\"equation\" />";
        });
    }

    /// <summary>
    /// Converts MathML markup to a PNG byte array.
    /// This is a stub; plug in MathType SDK, MathJax-based web service, or any
    /// other MathML renderer here.
    /// </summary>
    /// <param name="mathMl">MathML markup of the equation.</param>
    /// <returns>PNG image bytes, or empty array/null if rendering is not available.</returns>
    private byte[] RenderMathMlToPng(string mathMl)
    {
        if (string.IsNullOrWhiteSpace(mathMl))
        {
            LogHandler.LogInfo("RenderMathMlToPng: MathML input is null or empty.");
            return Array.Empty<byte>();
        }

        try
        {
            // Get Wiris endpoint from configuration (allows switching between cloud and self-hosted)
            var wirisEndpoint = ConfigurationManager.AppSettings["WirisMathTypeRenderUrl"];
            //var wirisEndpoint = "https://www.wiris.net/demo/editor/render";
            if (string.IsNullOrWhiteSpace(wirisEndpoint))
            {
                LogHandler.LogInfo("WirisMathTypeRenderUrl not configured in Web.config. MathML equations will not be converted to images.");
                return Array.Empty<byte>();
            }

            LogHandler.LogInfo($"RenderMathMlToPng: Attempting to render MathML using endpoint: {wirisEndpoint}");
            LogHandler.LogInfo($"RenderMathMlToPng: MathML length: {mathMl.Length} characters");

            // Call Wiris API to render MathML to PNG
            using (var client = new HttpClient())
            {
                client.Timeout = TimeSpan.FromSeconds(30); // 30 second timeout

                // Try multiple API formats - Wiris API may accept different formats
                // Format 1: Form-encoded with mml parameter
                var formData = new Dictionary<string, string>
                {
                    { "mml", mathMl },
                    { "format", "png" },
                    { "fontFamily", "Times New Roman" },
                    { "fontSize", "12pt" }
                };

                var content = new FormUrlEncodedContent(formData);
                content.Headers.ContentType = new MediaTypeHeaderValue("application/x-www-form-urlencoded");

                LogHandler.LogInfo($"RenderMathMlToPng: Sending POST request to {wirisEndpoint}");

                // Make synchronous call (since this method is synchronous)
                var response = client.PostAsync(wirisEndpoint, content).Result;

                LogHandler.LogInfo($"RenderMathMlToPng: Response status: {response.StatusCode}");

                if (!response.IsSuccessStatusCode)
                {
                    var errorBody = response.Content.ReadAsStringAsync().Result;
                    LogHandler.LogInfo($"Wiris MathType API returned error: {response.StatusCode}. Response: {errorBody?.Substring(0, Math.Min(500, errorBody?.Length ?? 0))}");
                    LogHandler.LogInfo($"MathML that failed: {mathMl.Substring(0, Math.Min(200, mathMl.Length))}...");
                    return Array.Empty<byte>();
                }

                var imageBytes = response.Content.ReadAsByteArrayAsync().Result;

                if (imageBytes == null || imageBytes.Length == 0)
                {
                    LogHandler.LogInfo("Wiris MathType API returned empty image data.");
                    return Array.Empty<byte>();
                }

                LogHandler.LogInfo($"RenderMathMlToPng: Successfully rendered MathML to PNG. Image size: {imageBytes.Length} bytes");
                return imageBytes;
            }
        }
        catch (System.Net.Http.HttpRequestException httpEx)
        {
            // Network/HTTP specific errors
            LogHandler.LogError(httpEx);
            return Array.Empty<byte>();
        }
        catch (System.AggregateException aggEx)
        {
            // Unwrap aggregate exceptions (common with .Result calls)
            var innerEx = aggEx.InnerException ?? aggEx;
            LogHandler.LogError(innerEx);
            return Array.Empty<byte>();
        }
        catch (Exception ex)
        {
            // Log error but don't throw - return empty array so original MathML is preserved
            LogHandler.LogError(ex);
            return Array.Empty<byte>();
        }

        /*// Example shape if you have an HTTP-based MathML renderer:
        //
        // using var client = new HttpClient();
        // var content = new StringContent(mathMl, Encoding.UTF8, "application/mathml+xml");
        // var response = client.PostAsync("https://your-math-renderer/api/render", content).Result;
        // if (!response.IsSuccessStatusCode) return Array.Empty<byte>();
        // return response.Content.ReadAsByteArrayAsync().Result;
        //
        // For now, return empty so ReplaceMathMlWithImages keeps original MathML.

        return Array.Empty<byte>();*/
    }

    private void SetDefaultFont(RichEditDocumentServer richEditDocumentServer)
    {
        // Assuming you have an instance of RichEditDocumentServer named richEditDocumentServer
        richEditDocumentServer.BeginUpdate();

        // Set the default font for the entire document
        richEditDocumentServer.Document.DefaultCharacterProperties.FontName = _defaultFont;
        richEditDocumentServer.Document.DefaultCharacterProperties.FontSize = 12; // Set the desired font size

        // Apply the font to all text ranges
        var documentRange = richEditDocumentServer.Document.Range;
        var characterProperties = richEditDocumentServer.Document.BeginUpdateCharacters(documentRange);
        characterProperties.FontName = _defaultFont;
        characterProperties.FontSize = 12;
        richEditDocumentServer.Document.EndUpdateCharacters(characterProperties);

        // Apply the font to the "Normal" paragraph style
        var normalStyle = richEditDocumentServer.Document.ParagraphStyles["Normal"];
        normalStyle.FontName = _defaultFont;
        normalStyle.FontSize = 12;

        var firstSection = richEditDocumentServer.Document.Sections[0];
        firstSection.Page.Landscape = false;
        var paperKind = new DXPaperKind();
        firstSection.Page.PaperKind = DXPaperKind.Letter;

        // Set margins to utilize header/footer space for body
        // 100f = 1 cm
        firstSection.Margins.Top = 100f;
        firstSection.Margins.Bottom = 5f;
        firstSection.Margins.Left = 150f;       // 150f = 1.5 cm 
        firstSection.Margins.Right = 20f;
        firstSection.Margins.HeaderOffset = 0f;
        firstSection.Margins.FooterOffset = 50f;

        richEditDocumentServer.EndUpdate();
    }

    private void CreateFooter(Paper paper, Document document)
    {
        var firstSection = document.Sections[0];

        // Begin updating the footer
        var footer = firstSection.BeginUpdateFooter();

        /*// Clear any existing content
        footer.Range.Clear();*/

        // Create a paragraph and set its alignment to right
        var paragraph = footer.Paragraphs.Append();
        footer.Paragraphs[paragraph.Index].Alignment = ParagraphAlignment.Right;

        // Insert page number and total page count fields
        var pageNumberRange = footer.CreateRange(paragraph.Range.Start, 0);
        footer.Fields.Create(pageNumberRange.End, " PAGE");
        footer.InsertText(pageNumberRange.End, " of ");
        footer.Fields.Create(pageNumberRange.End, "NUMPAGES ");
        footer.InsertText(pageNumberRange.End, "\t\t"); // Insert a tab before the page number

        // End updating the footer
        firstSection.EndUpdateFooter(footer);
    }

    #endregion

    #region -- Public Methods --
    public RichEditDocumentServer CreateWordFile(Paper paper, bool includeModelAnswers = false, bool compactSpacing = false)
    {
        _includeModelAnswers = includeModelAnswers;
        compactSpacing = false; // TODO: Remove this after testing  
        _compactSpacing = false; //compactSpacing;

        // Load data into RichEditControl
        var richEditDocumentServer = new RichEditDocumentServer();
        var document = richEditDocumentServer.Document;

        // Change document font
        SetDefaultFont(richEditDocumentServer);

        // Create Header
        CreateHeader(paper, document);

        // Create Sections
        CreateSections(paper, document);

        // Create Header
        CreateFooter(paper, document);

        return richEditDocumentServer;
    }

    public string ConvertByteArrayToHtml(PaperDetail paperDetail, bool bForeDocumentBytes = false)
    {
        if (paperDetail == null) return null;
        if (null == paperDetail.DocumentContent && string.IsNullOrEmpty(paperDetail.Description))
            return null;

        string html;

        // If Description is already available, use it directly
        if (!bForeDocumentBytes && !string.IsNullOrEmpty(paperDetail.Description))
        {
            html = paperDetail.Description;
            return ReplaceMathMlWithImages(html);
        }

        using var richEditDocumentServer = new RichEditDocumentServer();
        using var stream = new MemoryStream(paperDetail.DocumentContent);

        if (!richEditDocumentServer.LoadDocument(stream, DevExpress.XtraRichEdit.DocumentFormat.Rtf))
            return null;

        var document = richEditDocumentServer.Document;
        var range = document.Range;

        document.BeginUpdate();
        var paragraphProperties = document.BeginUpdateParagraphs(range);
        paragraphProperties.Alignment = ParagraphAlignment.Justify;
        document.EndUpdateParagraphs(paragraphProperties);
        document.EndUpdate();

        html = richEditDocumentServer.HtmlText;

        // Post-process MathML so that DevExpress can render equations (as images)
        html = ReplaceMathMlWithImages(html);

        return html;
    }

    public byte[] ConvertHtmlToByteArray(string htmlContent)
    {
        var document = new RichEditDocumentServer();
        document.HtmlText = htmlContent;
        using var stream = new MemoryStream();
        document.SaveDocument(stream, DevExpress.XtraRichEdit.DocumentFormat.Html);
        return stream.ToArray();
    }

    public string ConvertByteArrayToPlainText(byte[] bytes)
    {
        if (null == bytes) return default;

        using var richEditDocumentServer = new RichEditDocumentServer();
        using var stream = new MemoryStream(bytes);
        return richEditDocumentServer.LoadDocument(stream, DevExpress.XtraRichEdit.DocumentFormat.Rtf) ?
            richEditDocumentServer.Text : default;
    }
    #endregion
}