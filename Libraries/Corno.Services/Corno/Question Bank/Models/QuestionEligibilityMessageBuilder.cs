using System.Collections.Generic;
using System.Linq;
using Corno.Globals.Enums;

namespace Corno.Services.Corno.Question_Bank.Models;

public static class QuestionEligibilityMessageBuilder
{
    public static string BuildFailureMessage(
        string reasonCode,
        QuestionEligibilityCriteria criteria,
        int totalInBank,
        int excludedByLast3Instances,
        int excludedAsDuplicateInPaper,
        IEnumerable<int> last3InstanceIds,
        bool hadDescriptionMismatch = false)
    {
        var difficultyPart = (criteria.DifficultyLevel ?? 0) > 0
            ? $", Difficulty {GetDifficultyName(criteria.DifficultyLevel)}"
            : string.Empty;

        var chapterPart = !string.IsNullOrWhiteSpace(criteria.ChapterName)
            ? $"{criteria.ChapterName} (Unit {criteria.ChapterId})"
            : $"Unit {criteria.ChapterId}";

        var criteriaSummary =
            $"Subject {criteria.SubjectLabel}, Paper Category {criteria.PaperCategoryName}, Type {criteria.QuestionTypeName}, {chapterPart}{difficultyPart}";

        switch (reasonCode)
        {
            case QuestionEligibilityReasonCodes.NoQuestionsInBank:
                return $"No questions in bank for {criteriaSummary}.";

            case QuestionEligibilityReasonCodes.ExcludedLast3Instances:
                var instanceList = last3InstanceIds?.Any() == true
                    ? string.Join(", ", last3InstanceIds)
                    : "recent instances";
                return $"{totalInBank} matching question{(totalInBank == 1 ? "" : "s")} found but all were used in the last 3 examination instances (IDs: {instanceList}).";

            case QuestionEligibilityReasonCodes.ExcludedDuplicateInPaper:
                return $"{excludedAsDuplicateInPaper} matching question{(excludedAsDuplicateInPaper == 1 ? "" : "s")} found but all are already assigned to other rows in this paper.";

            case QuestionEligibilityReasonCodes.ExcludedSubUnit:
                return $"Matching questions exist only in SubUnits already used for this question type and unit ({criteriaSummary}).";

            case QuestionEligibilityReasonCodes.DescriptionMatchFailed:
                if (hadDescriptionMismatch)
                    return $"Question text on this row does not match any question in the bank; auto-selection also found no eligible question for {criteriaSummary}.";
                return $"No eligible question found for {criteriaSummary}.";

            case QuestionEligibilityReasonCodes.InvalidRow:
                return "Paper row is invalid (missing detail ID).";

            default:
                return $"No eligible question found for {criteriaSummary}.";
        }
    }

    public static string GetDifficultyName(int? difficultyLevel)
    {
        if ((difficultyLevel ?? 0) <= 0)
            return string.Empty;

        return ((DifficultyLevel)difficultyLevel.Value).ToString();
    }
}
