using System.Collections.Generic;
using Corno.Data.Corno.Question_Bank.Models;

namespace Corno.Services.Corno.Question_Bank.Models;

/// <summary>
/// Cached data for one automatic paper generation run to avoid repeated DB queries per row.
/// </summary>
public class QuestionGenerationContext
{
    public List<int> Last3InstanceIds { get; set; } = new();
    public HashSet<int> ExcludedByInstanceQuestionIds { get; set; } = new();
    public HashSet<int> UsedQuestionIds { get; set; } = new();
    public List<Question> SubjectQuestions { get; set; } = new();
    public Dictionary<int, int?> EffectiveChapterIdByChapterId { get; set; } = new();
}
