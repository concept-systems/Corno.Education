using System;
using System.Collections.Generic;
using System.Linq;
using Corno.Data.Corno.Question_Bank.Models;

namespace Corno.Services.Corno.Question_Bank.Models;

public class PaperGenerationClientReportDto
{
    public int SelectedCount { get; set; }
    public int TotalRows { get; set; }
    public int PendingCount { get; set; }
    public bool IsComplete { get; set; }
    public string SubjectCode { get; set; } = string.Empty;
    public int SetNo { get; set; }
    public List<PaperGenerationRowResultDto> IncompleteRows { get; set; } = new List<PaperGenerationRowResultDto>();
}

public class PaperGenerationResultDto
{
    public int PaperId { get; set; }
    public string SubjectCode { get; set; } = string.Empty;
    public int SetNo { get; set; }
    public DateTime GeneratedDate { get; set; }
    public int TotalRows { get; set; }
    public int SelectedCount { get; set; }
    public int PendingCount { get; set; }
    public int NewlyAssignedCount { get; set; }
    public bool IsComplete { get; set; }
    public List<PaperGenerationRowResultDto> Rows { get; set; } = new();

    public IEnumerable<PaperGenerationRowResultDto> IncompleteRows =>
        Rows.Where(r => r.Status == PaperGenerationRowStatus.Pending);
}

public static class PaperGenerationRowStatus
{
    public const string Selected = "Selected";
    public const string AlreadySelected = "AlreadySelected";
    public const string Pending = "Pending";
}

public class PaperGenerationRowResultDto
{
    public int PaperDetailId { get; set; }
    public int QuestionNo { get; set; }
    public int SectionNo { get; set; }
    public string QuestionTypeName { get; set; } = string.Empty;
    public int ChapterId { get; set; }
    public string ChapterName { get; set; } = string.Empty;
    public int? DifficultyLevel { get; set; }
    public string DifficultyLevelName { get; set; } = string.Empty;
    public double? Marks { get; set; }
    public string Status { get; set; } = string.Empty;
    public int? SelectedQuestionId { get; set; }
    public string ReasonCode { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
}

public static class QuestionEligibilityReasonCodes
{
    public const string NoQuestionsInBank = "NoQuestionsInBank";
    public const string ExcludedLast3Instances = "ExcludedLast3Instances";
    public const string ExcludedDuplicateInPaper = "ExcludedDuplicateInPaper";
    public const string ExcludedSubUnit = "ExcludedSubUnit";
    public const string DescriptionMatchFailed = "DescriptionMatchFailed";
    public const string InvalidRow = "InvalidRow";
}

public class QuestionEligibilityCriteria
{
    public string SubjectLabel { get; set; } = string.Empty;
    public string PaperCategoryName { get; set; } = string.Empty;
    public string QuestionTypeName { get; set; } = string.Empty;
    public int ChapterId { get; set; }
    public string ChapterName { get; set; } = string.Empty;
    public int? DifficultyLevel { get; set; }
}

public class QuestionEligibilityResult
{
    public bool IsEligible { get; set; }
    public Question SelectedQuestion { get; set; }
    public string ReasonCode { get; set; } = string.Empty;
    public string FailureReason { get; set; } = string.Empty;
    public int TotalInBank { get; set; }
    public int ExcludedByLast3Instances { get; set; }
    public int ExcludedAsDuplicateInPaper { get; set; }
    public List<int> Last3InstanceIds { get; set; } = new();
}
