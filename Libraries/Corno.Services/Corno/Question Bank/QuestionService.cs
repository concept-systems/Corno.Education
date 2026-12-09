using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web;
using Corno.Data.Corno.Question_Bank.Models;
using Corno.Data.Helpers;
using Corno.Globals.Constants;
using Corno.Globals.Enums;
using Corno.Logger;
using Corno.Services.Corno.Masters.Interfaces;
using Corno.Services.Corno.Question_Bank.Interfaces;
using Corno.Services.Corno.Question_Bank.Models;
using ServiceBootstrapper = Corno.Services.Bootstrapper.Bootstrapper;

namespace Corno.Services.Corno.Question_Bank;

public class QuestionService : MainService<Question>, IQuestionService
{
    #region -- Constructors --
    public QuestionService(ISubjectService subjectService, IPaperService paperService, IQuestionAppointmentService appointmentService)
    {
        _subjectService = subjectService;
        _paperService = paperService;
        _appointmentService = appointmentService;
    }
    #endregion

    #region -- Data Members --

    private readonly ISubjectService _subjectService;
    private readonly IPaperService _paperService;
    private readonly IQuestionAppointmentService _appointmentService;
    private readonly MainService<QuestionLog> _questionLogService = new MainService<QuestionLog>();

    #endregion

    #region -- Private Methods --

    private static void ValidateHeader(Question question)
    {
        if ((question.SubjectId ?? 0) <= 0)
            throw new Exception("Invalid Subject.");
    }

    private Question GetExisting(Question question)
    {
        return GetById(question.Id);
    }

    private void ValidateSubUnitDiversity(Question question, int instanceId, bool isEdit)
    {
        var effectiveInstanceId = question.InstanceId ?? instanceId;
        if (effectiveInstanceId <= 0)
            return;

        var appointment = _appointmentService.FirstOrDefault(p => p.InstanceId == effectiveInstanceId &&
                                                                  p.SubjectId == question.SubjectId &&
                                                                  p.QuestionAppointmentDetails.Any(d => d.StaffId == question.StaffId), p => p);
        if (null == appointment)
            throw new Exception("Appointment not found for the question.");

        var appointmentTypeDetail = appointment.QuestionAppointmentTypeDetails.FirstOrDefault(d =>
            d.QuestionTypeId == question.QuestionTypeId);
        if (null == appointmentTypeDetail)
            throw new Exception("Appointment type detail not found for the question.");

        var questionCount = appointmentTypeDetail.QuestionCount ?? 0;
        if (questionCount <= 1)
            return;

        var existingQuestions = Get(p => p.InstanceId == effectiveInstanceId &&
                                         p.SubjectId == question.SubjectId &&
                                         p.QuestionTypeId == question.QuestionTypeId &&
                                         p.ChapterId == question.ChapterId /*&&
                                         p.Status == StatusConstants.Active*/, p => p)
            .ToList();
        if (isEdit)
            existingQuestions = existingQuestions.Where(q => q.Id != question.Id).ToList();

        var totalCount = existingQuestions.Count() + 1;
        if (totalCount < questionCount)
            return;

        var existingSubUnitIds = existingQuestions
            .Select(q => q.SubUnitId)
            .Where(id => id.HasValue)
            .Distinct()
            .ToList();

        if (existingSubUnitIds.Count == 1 && existingSubUnitIds[0] == question.SubUnitId)
            throw new Exception("Questions should not be from the same Sub Unit.");
    }

    private static string ToPlainText(string html)
    {
        if (string.IsNullOrWhiteSpace(html)) return string.Empty;

        // Remove non-content blocks first. DevExpress/RichEdit HTML includes large shared
        // <style>/<head> payloads; stripping only tags leaves that CSS as "text" and
        // falsely inflates similarity above the duplicate threshold.
        var withoutBlocks = Regex.Replace(
            html,
            @"<(script|style|head)[^>]*>.*?</\1>",
            " ",
            RegexOptions.IgnoreCase | RegexOptions.Singleline);
        withoutBlocks = Regex.Replace(
            withoutBlocks,
            @"<!--.*?-->",
            " ",
            RegexOptions.Singleline);

        var noTags = Regex.Replace(withoutBlocks, "<.*?>", " ");
        var decoded = HttpUtility.HtmlDecode(noTags) ?? string.Empty;
        return Regex.Replace(decoded, @"\s+", " ").Trim();
    }

    private const double QuestionSimilarityThreshold = 0.80;

    private static string NormalizeForSimilarity(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return string.Empty;

        var normalized = text.ToLowerInvariant();
        normalized = Regex.Replace(normalized, @"[^\p{L}\p{N}\s]", " ");
        normalized = Regex.Replace(normalized, @"\s+", " ").Trim();
        return normalized;
    }

    private static double GetTokenJaccard(string left, string right)
    {
        var leftTokens = left.Split([' '], StringSplitOptions.RemoveEmptyEntries).ToHashSet();
        var rightTokens = right.Split([' '], StringSplitOptions.RemoveEmptyEntries).ToHashSet();
        if (leftTokens.Count == 0 || rightTokens.Count == 0)
            return 0;

        var intersection = leftTokens.Intersect(rightTokens).Count();
        var union = leftTokens.Union(rightTokens).Count();
        return union == 0 ? 0 : (double)intersection / union;
    }

    private static double GetTokenCosine(string left, string right)
    {
        var leftTokens = left.Split([' '], StringSplitOptions.RemoveEmptyEntries);
        var rightTokens = right.Split([' '], StringSplitOptions.RemoveEmptyEntries);
        if (leftTokens.Length == 0 || rightTokens.Length == 0)
            return 0;

        var leftCounts = leftTokens.GroupBy(t => t).ToDictionary(g => g.Key, g => g.Count());
        var rightCounts = rightTokens.GroupBy(t => t).ToDictionary(g => g.Key, g => g.Count());

        double dot = 0;
        foreach (var pair in leftCounts)
        {
            if (rightCounts.TryGetValue(pair.Key, out var rightCount))
                dot += pair.Value * rightCount;
        }

        double leftNorm = Math.Sqrt(leftCounts.Values.Sum(v => v * v));
        double rightNorm = Math.Sqrt(rightCounts.Values.Sum(v => v * v));
        if (leftNorm <= 0 || rightNorm <= 0)
            return 0;

        return dot / (leftNorm * rightNorm);
    }

    private static HashSet<string> GetCharacterTrigrams(string text)
    {
        var trigrams = new HashSet<string>();
        if (string.IsNullOrEmpty(text) || text.Length < 3)
        {
            if (!string.IsNullOrEmpty(text))
                trigrams.Add(text);
            return trigrams;
        }

        for (var i = 0; i <= text.Length - 3; i++)
            trigrams.Add(text.Substring(i, 3));
        return trigrams;
    }

    private static double GetTrigramDice(string left, string right)
    {
        var leftGrams = GetCharacterTrigrams(left.Replace(" ", string.Empty));
        var rightGrams = GetCharacterTrigrams(right.Replace(" ", string.Empty));
        if (leftGrams.Count == 0 || rightGrams.Count == 0)
            return 0;

        var intersection = leftGrams.Intersect(rightGrams).Count();
        return (2.0 * intersection) / (leftGrams.Count + rightGrams.Count);
    }

    private static double GetSimilarity(string left, string right)
    {
        // Context match: take the strongest of token overlap, bag-of-words cosine, and character trigrams.
        return Math.Max(
            Math.Max(GetTokenJaccard(left, right), GetTokenCosine(left, right)),
            GetTrigramDice(left, right));
    }

    public void EnsureQuestionIsNotDuplicate(Question question, bool isEdit)
    {
        // TODO: Re-enable duplicate check when required.
        return;
#pragma warning disable CS0162
        var plainText = ToPlainText(question.Description);
        var normalized = NormalizeForSimilarity(plainText);
        if (string.IsNullOrWhiteSpace(normalized))
            return;

        var existingQuestions = Get(
                p => p.SubjectId == question.SubjectId && p.Status != StatusConstants.Deleted,
                p => new { p.Id, p.Description })
            .AsEnumerable();
        if (isEdit)
            existingQuestions = existingQuestions.Where(q => q.Id != question.Id);

        foreach (var existing in existingQuestions)
        {
            var existingNormalized = NormalizeForSimilarity(ToPlainText(existing.Description));
            if (string.IsNullOrWhiteSpace(existingNormalized))
                continue;

            if (string.Equals(existingNormalized, normalized, StringComparison.Ordinal) ||
                GetSimilarity(normalized, existingNormalized) >= QuestionSimilarityThreshold)
                throw new Exception("Question already exists.");
        }
#pragma warning restore CS0162
    }

    public void EnsureNotDuplicateInPaper(string candidateHtml, IEnumerable<string> otherDescriptionsInPaper)
    {
        // TODO: Re-enable duplicate check when required.
        return;
#pragma warning disable CS0162
        var normalized = NormalizeForSimilarity(ToPlainText(candidateHtml));
        if (string.IsNullOrWhiteSpace(normalized))
            return;

        foreach (var other in otherDescriptionsInPaper ?? Enumerable.Empty<string>())
        {
            var otherNormalized = NormalizeForSimilarity(ToPlainText(other));
            if (string.IsNullOrWhiteSpace(otherNormalized))
                continue;

            if (string.Equals(otherNormalized, normalized, StringComparison.Ordinal) ||
                GetSimilarity(normalized, otherNormalized) >= QuestionSimilarityThreshold)
                throw new Exception("Question is already exist in this paper set");
        }
#pragma warning restore CS0162
    }

    private static string GetCurrentUserId(Question question)
    {
        return question?.GetSessionData()?.UserId
               ?? HttpContext.Current?.User?.Identity?.Name
               ?? string.Empty;
    }

    private int? GetEffectiveChapterId(int? subjectId, int? chapterId)
    {
        var effectiveChapterId = chapterId;
        if (subjectId.ToInt() <= 0 || chapterId.ToInt() <= 0)
            return effectiveChapterId;

        var subject = _subjectService.GetById(subjectId);
        var hasDirectChapterIdMatch = subject?.SubjectChapterDetails?.Any(c => c.Id == chapterId) == true;

        if (hasDirectChapterIdMatch)
            return effectiveChapterId;

        var chapterBySerialNo = subject?.SubjectChapterDetails?
            .FirstOrDefault(c => c.SerialNo == chapterId);

        if ((chapterBySerialNo?.Id ?? 0) > 0)
            effectiveChapterId = chapterBySerialNo.Id;

        return effectiveChapterId;
    }

    private void AddQuestionLog(int questionId, int? instanceId, int? paperId, string status, string userId, string remarks)
    {
        var now = DateTime.Now;
        var questionLog = new QuestionLog
        {
            QuestionId = questionId,
            InstanceId = instanceId,
            PaperId = paperId,
            Date = now,
            Remarks = remarks,
            Status = status,
            CreatedDate = now,
            CreatedBy = userId,
            ModifiedDate = now,
            ModifiedBy = userId
        };

        _questionLogService.AddAndSave(questionLog);
    }

    private static void SetQuestionAsModifiedFirstTime(Question question, string userId)
    {
        if (question == null)
            return;

        if (question.Status == StatusConstants.Modified || question.Status == StatusConstants.Used)
            return;

        question.Status = StatusConstants.Modified;
        question.ModifiedBy = userId;
        question.ModifiedDate = DateTime.Now;
    }

    private static void SetQuestionAsUsedFirstTime(Question question, string userId)
    {
        if (question == null)
            return;

        if (question.Status == StatusConstants.Modified || question.Status == StatusConstants.Used)
            return;

        question.Status = StatusConstants.Used;
        question.ModifiedBy = userId;
        question.ModifiedDate = DateTime.Now;
    }

    private void ValidateQuestionCountCap(Question question, int instanceId, bool isEdit)
    {
        var effectiveInstanceId = question.InstanceId ?? instanceId;
        if (effectiveInstanceId <= 0)
            return;

        // Get appointment for the question
        var appointment = _appointmentService.FirstOrDefault(
            p => p.InstanceId == effectiveInstanceId &&
                 p.SubjectId == question.SubjectId &&
                 p.QuestionAppointmentDetails.Any(d => d.StaffId == question.StaffId),
            p => p);

        if (null == appointment)
            throw new Exception("Appointment not found for the question.");

        var setsToBeDrawn = appointment.SetsToBeDrawn ?? 1;

        // Get structure for the paper category
        var structureService = ServiceBootstrapper.Get<IStructureService>();
        var structure = structureService.FirstOrDefault(
            p => p.SubjectId == question.SubjectId && p.PaperCategoryId == question.PaperCategoryId,
            p => p);

        if (structure == null)
            throw new Exception($"No structure found for SubjectId: {question.SubjectId}, PaperCategoryId: {question.PaperCategoryId}");

        // Get subject with chapter details
        var subject = _subjectService.GetById(question.SubjectId ?? 0);
        var chapters = subject?.SubjectChapterDetails;

        // Find the chapter serial number for the question's ChapterId
        var questionChapter = chapters?.FirstOrDefault(c => c.Id == question.ChapterId);
        if (questionChapter == null)
            throw new Exception($"Chapter not found for ChapterId: {question.ChapterId}");

        var questionChapterSerialNo = questionChapter.SerialNo;

        // Find relevant structure details for this QuestionType
        var relevantStructureDetails = structure.StructureDetails
            .Where(d => d.QuestionTypeId == question.QuestionTypeId)
            .ToList();

        // Compute allowed count for this QuestionType + Chapter combination
        int allowedCount = 0;
        foreach (var detail in relevantStructureDetails)
        {
            var chapterSerialNos = (detail.ChapterNos ?? string.Empty)
                .Split(',')
                .Select(s => s.Trim())
                .Where(s => int.TryParse(s, out _))
                .Select(int.Parse)
                .ToList();

            // Count occurrences of the question's chapter in this structure detail
            var occurrenceCount = chapterSerialNos.Count(serialNo => serialNo == questionChapterSerialNo);
            allowedCount += setsToBeDrawn * occurrenceCount;
        }

        if (allowedCount <= 0)
            throw new Exception($"No allocation found for QuestionType: {question.QuestionTypeId}, Chapter: {questionChapter.Name}");

        // Count existing questions for this QuestionType + Chapter combination
        var existingQuestions = Get(
            q => q.InstanceId == effectiveInstanceId &&
                 q.StaffId == question.StaffId &&
                 q.SubjectId == question.SubjectId &&
                 q.PaperCategoryId == question.PaperCategoryId &&
                 q.QuestionTypeId == question.QuestionTypeId &&
                 q.ChapterId == question.ChapterId &&
                 q.Status != StatusConstants.Deleted,
            q => q).ToList();

        // Exclude current question when editing
        if (isEdit)
            existingQuestions = existingQuestions.Where(q => q.Id != question.Id).ToList();

        var currentCount = existingQuestions.Count;

        // Validate: current + 1 (for new) should not exceed allowed
        var projectedCount = isEdit ? currentCount + 1 : currentCount + 1;
        if (projectedCount > allowedCount)
        {
            throw new Exception(
                $"Question count limit reached for QuestionType: {((QuestionType)(question.QuestionTypeId ?? 0)).ToString()}, " +
                $"Unit: {questionChapter.Name}. " +
                $"Required: {allowedCount}, Current: {currentCount}. Cannot add more questions.");
        }
    }
    #endregion

    #region -- Public Methods --

    public void ValidateFields(Question question)
    {
        // Validate header
        ValidateHeader(question);

        if(string.IsNullOrEmpty(question.Description))
            throw new Exception("Question cannot be empty.");
        if(string.IsNullOrEmpty(question.ModelAnswer))
            throw new Exception("Model Answer cannot be empty.");

        if ((question.ChapterId ?? 0) <= 0)
            throw new Exception("Invalid Unit.");
        if ((question.SubUnitId ?? 0) <= 0)
            throw new Exception("Invalid SubUnit.");
        if ((question.DifficultyLevel ?? 0) <= 0)
            throw new Exception("Invalid Difficulty level.");
        if ((question.QuestionTypeId ?? 0) <= 0)
            throw new Exception("Invalid Question Type.");
        if ((question.LearningPriorityId ?? 0) <= 0)
            throw new Exception("Invalid Learning Priority.");
        if ((question.Marks ?? 0) <= 0)
            throw new Exception("Invalid Marks.");
    }

    public void SaveQuestion(Question question, int staffId, int instanceId, bool isEdit)
    {
        // Validate
        ValidateFields(question);

        // Assign staff
        question.StaffId = staffId;

        question.InstanceId ??= instanceId;

        // Compute taxonomy
        var plainText = ToPlainText(question.Description);
        question.TaxonomySerialNo = _paperService.GetTaxonomy(plainText);

        // Duplicate check
        EnsureQuestionIsNotDuplicate(question, isEdit);

        // Validate Sub unit diversity
        ValidateSubUnitDiversity(question, instanceId, isEdit);

        // Validate question count cap (QuestionType + Chapter)
        ValidateQuestionCountCap(question, instanceId, isEdit);

        // Update appointment completed count only for create
        if (!isEdit)
            _appointmentService.UpdateCompletedCount(question, instanceId);

        // Persist
        var userId = GetCurrentUserId(question);
        var now = DateTime.Now;

        if (isEdit)
        {
            var existing = GetExisting(question);
            if (existing == null)
                throw new Exception("Question not found.");

            question.CreatedBy = existing.CreatedBy;
            question.CreatedDate = existing.CreatedDate;
            question.ModifiedBy = userId;
            question.ModifiedDate = now;
            question.Status = existing.Status;

            SetQuestionAsModifiedFirstTime(question, userId);

            UpdateAndSave(question);

            AddQuestionLog(question.Id ?? 0, question.InstanceId, null,
                StatusConstants.Modified, userId,
                "Question modified.");
        }
        else
        {
            question.Status = StatusConstants.Created;
            question.CreatedBy = userId;
            question.CreatedDate = now;
            question.ModifiedBy = userId;
            question.ModifiedDate = now;

            AddAndSave(question);

            AddQuestionLog(question.Id ?? 0, question.InstanceId, null,
                StatusConstants.Created, userId,
                "Question created.");
        }
    }

    public void MarkQuestionsUsed(IEnumerable<int> questionIds, int instanceId, int? paperId, string userId, string remarks)
    {
        if (questionIds == null)
            return;

        var distinctQuestionIds = questionIds.Where(id => id > 0).Distinct().ToList();
        if (!distinctQuestionIds.Any())
            return;

        foreach (var questionId in distinctQuestionIds)
        {
            var question = GetById(questionId);
            if (question == null)
                continue;

            AddQuestionLog(questionId, instanceId, paperId, StatusConstants.Used, userId,
                string.IsNullOrWhiteSpace(remarks) ? "Question used in paper generation." : remarks);

            var oldStatus = question.Status;
            SetQuestionAsUsedFirstTime(question, userId);

            if (!string.Equals(oldStatus, question.Status, StringComparison.OrdinalIgnoreCase))
                UpdateAndSave(question);
        }
    }

    public void ReleaseQuestionsFromPaper(int paperId, int instanceId, IEnumerable<int> questionIds, string userId)
    {
        if (paperId <= 0 || instanceId <= 0 || questionIds == null)
            return;

        var ids = questionIds.Where(id => id > 0).Distinct().ToList();
        if (!ids.Any())
            return;

        // Delete Used logs for this paper+instance so the questions are released.
        var logsToDelete = _questionLogService.GetQuery()
            .Where(l => l.QuestionId.HasValue && ids.Contains(l.QuestionId.Value) &&
                        l.PaperId == paperId &&
                        l.InstanceId == instanceId &&
                        l.Status == StatusConstants.Used)
            .ToList();

        foreach (var log in logsToDelete)
            _questionLogService.Delete(log);

        if (logsToDelete.Any())
            _questionLogService.Save();

        foreach (var id in ids)
        {
            var q = GetById(id);
            if (q == null)
                continue;

            // If the question is still used elsewhere (any remaining Used log), keep it Used.
            var hasAnyUsedLog = _questionLogService.GetQuery()
                .Any(l => l.QuestionId == id && l.Status == StatusConstants.Used);

            if (hasAnyUsedLog)
                continue;

            // Otherwise revert to latest Created/Modified log if available.
            var latestNonUsedLogStatus = _questionLogService.GetQuery()
                .Where(l => l.QuestionId == id &&
                            (l.Status == StatusConstants.Modified || l.Status == StatusConstants.Created))
                .OrderByDescending(l => l.Date ?? l.ModifiedDate ?? l.CreatedDate)
                .Select(l => l.Status)
                .FirstOrDefault();

            var newStatus = !string.IsNullOrWhiteSpace(latestNonUsedLogStatus)
                ? latestNonUsedLogStatus
                : StatusConstants.Modified;

            if (!string.Equals(q.Status, newStatus, StringComparison.OrdinalIgnoreCase))
            {
                q.Status = newStatus;
                q.ModifiedBy = userId;
                q.ModifiedDate = DateTime.Now;
                UpdateAndSave(q);
            }
        }
    }

    public Question GetNextEligibleQuestionForGeneration(int? subjectId, int? paperCategoryId, int? questionTypeId,
        int? chapterId, int? difficultyLevel, int instanceId, IEnumerable<int> excludedQuestionIds = null,
        IEnumerable<int> usedSubUnitIdsForGroup = null)
    {
        var criteria = new QuestionEligibilityCriteria
        {
            ChapterId = chapterId ?? 0,
            DifficultyLevel = difficultyLevel
        };

        var context = BuildGenerationContext(subjectId, paperCategoryId, instanceId,
            chapterId.HasValue ? new[] { chapterId.Value } : null);

        return ExplainEligibilityForGeneration(
            subjectId, paperCategoryId, questionTypeId, chapterId, difficultyLevel, instanceId,
            criteria, excludedQuestionIds, usedSubUnitIdsForGroup, false, context)?.SelectedQuestion;
    }

    public QuestionGenerationContext BuildGenerationContext(int? subjectId, int? paperCategoryId, int instanceId,
        IEnumerable<int> chapterIds = null)
    {
        // Build exclusion window: last 3 instances + current instance
        var last3InstanceIds = _questionLogService
            .Get(p => p.Status == StatusConstants.Used && p.InstanceId < instanceId, p => p.InstanceId)
            .Where(id => id.HasValue)
            .Distinct()
            .OrderByDescending(id => id.Value)
            .Take(3)
            .Select(id => id.Value)
            .ToList();

        var excludedInstanceIds = last3InstanceIds.Concat(new[] { instanceId })
            .Distinct()
            .ToList();

        var excludedByInstanceQuestionIds = excludedInstanceIds.Any()
            ? _questionLogService
                .Get(p => p.Status == StatusConstants.Used && excludedInstanceIds.Contains(p.InstanceId.Value),
                    p => p.QuestionId)
                .Where(id => id.HasValue)
                .Select(id => id.Value)
                .Distinct()
                .ToHashSet()
            : new HashSet<int>();

        var usedQuestionIds = _questionLogService
            .Get(p => p.Status == StatusConstants.Used, p => p.QuestionId)
            .Where(id => id.HasValue)
            .Select(id => id.Value)
            .Distinct()
            .ToHashSet();

        var subjectQuestions = Get(p =>
                p.SubjectId == subjectId &&
                p.PaperCategoryId == paperCategoryId &&
                p.Status != StatusConstants.Deleted &&
                p.Status != StatusConstants.Rejected,
            p => p).ToList();

        var effectiveChapterMap = new Dictionary<int, int?>();
        if (chapterIds != null)
        {
            foreach (var chapterId in chapterIds.Where(id => id > 0).Distinct())
                effectiveChapterMap[chapterId] = GetEffectiveChapterId(subjectId, chapterId);
        }

        return new QuestionGenerationContext
        {
            Last3InstanceIds = excludedInstanceIds,
            ExcludedByInstanceQuestionIds = excludedByInstanceQuestionIds,
            UsedQuestionIds = usedQuestionIds,
            SubjectQuestions = subjectQuestions,
            EffectiveChapterIdByChapterId = effectiveChapterMap
        };
    }

    public QuestionEligibilityResult ExplainEligibilityForGeneration(int? subjectId, int? paperCategoryId,
        int? questionTypeId, int? chapterId, int? difficultyLevel, int instanceId,
        QuestionEligibilityCriteria criteria, IEnumerable<int> excludedQuestionIds = null,
        IEnumerable<int> usedSubUnitIdsForGroup = null, bool hadDescriptionMismatch = false,
        QuestionGenerationContext generationContext = null)
    {
        var context = generationContext ?? BuildGenerationContext(subjectId, paperCategoryId, instanceId,
            chapterId.HasValue ? new[] { chapterId.Value } : null);

        var effectiveChapterId = ResolveEffectiveChapterId(context, subjectId, chapterId);

        var baseCandidates = context.SubjectQuestions.AsEnumerable();

        if (questionTypeId.ToInt() is > 0)
            baseCandidates = baseCandidates.Where(q => q.QuestionTypeId == questionTypeId);
        if (effectiveChapterId.ToInt() is > 0)
            baseCandidates = baseCandidates.Where(q => q.ChapterId == effectiveChapterId);
        if (difficultyLevel.ToInt() is > 0)
            baseCandidates = baseCandidates.Where(q => q.DifficultyLevel == difficultyLevel);

        var baseCandidateList = baseCandidates.ToList();
        var totalInBank = baseCandidateList.Count;
        var last3InstanceIds = context.Last3InstanceIds;

        if (!baseCandidateList.Any())
        {
            var reasonCode = hadDescriptionMismatch
                ? QuestionEligibilityReasonCodes.DescriptionMatchFailed
                : QuestionEligibilityReasonCodes.NoQuestionsInBank;

            return new QuestionEligibilityResult
            {
                IsEligible = false,
                ReasonCode = reasonCode,
                FailureReason = QuestionEligibilityMessageBuilder.BuildFailureMessage(
                    reasonCode, criteria, totalInBank, 0, 0, last3InstanceIds, hadDescriptionMismatch),
                TotalInBank = totalInBank,
                Last3InstanceIds = last3InstanceIds
            };
        }

        var afterInstanceExclusion = baseCandidateList
            .Where(q => !context.ExcludedByInstanceQuestionIds.Contains(q.Id ?? 0))
            .ToList();

        var excludedByLast3 = baseCandidateList.Count - afterInstanceExclusion.Count;
        if (!afterInstanceExclusion.Any())
        {
            return new QuestionEligibilityResult
            {
                IsEligible = false,
                ReasonCode = QuestionEligibilityReasonCodes.ExcludedLast3Instances,
                FailureReason = QuestionEligibilityMessageBuilder.BuildFailureMessage(
                    QuestionEligibilityReasonCodes.ExcludedLast3Instances, criteria, totalInBank,
                    excludedByLast3, 0, last3InstanceIds, hadDescriptionMismatch),
                TotalInBank = totalInBank,
                ExcludedByLast3Instances = excludedByLast3,
                Last3InstanceIds = last3InstanceIds
            };
        }

        var localExcludedQuestionIds = excludedQuestionIds?.Where(id => id > 0).Distinct().ToHashSet() ?? new HashSet<int>();
        var afterDuplicateExclusion = afterInstanceExclusion
            .Where(q => !localExcludedQuestionIds.Contains(q.Id ?? 0))
            .ToList();

        var excludedAsDuplicate = afterInstanceExclusion.Count - afterDuplicateExclusion.Count;
        if (!afterDuplicateExclusion.Any())
        {
            return new QuestionEligibilityResult
            {
                IsEligible = false,
                ReasonCode = QuestionEligibilityReasonCodes.ExcludedDuplicateInPaper,
                FailureReason = QuestionEligibilityMessageBuilder.BuildFailureMessage(
                    QuestionEligibilityReasonCodes.ExcludedDuplicateInPaper, criteria, totalInBank,
                    excludedByLast3, afterInstanceExclusion.Count, last3InstanceIds, hadDescriptionMismatch),
                TotalInBank = totalInBank,
                ExcludedByLast3Instances = excludedByLast3,
                ExcludedAsDuplicateInPaper = afterInstanceExclusion.Count,
                Last3InstanceIds = last3InstanceIds
            };
        }

        var usedSubUnits = usedSubUnitIdsForGroup?.Where(id => id > 0).Distinct().ToHashSet() ?? new HashSet<int>();
        var subUnitsInCandidates = afterDuplicateExclusion
            .Where(q => q.SubUnitId.HasValue && q.SubUnitId.Value > 0)
            .Select(q => q.SubUnitId.Value)
            .Distinct()
            .ToList();

        List<Question> preferredCandidates = afterDuplicateExclusion;
        if (usedSubUnits.Any() && subUnitsInCandidates.Count > 1)
        {
            var unusedSubUnitCandidates = afterDuplicateExclusion
                .Where(q => q.SubUnitId.HasValue && !usedSubUnits.Contains(q.SubUnitId.Value))
                .ToList();

            if (unusedSubUnitCandidates.Any())
                preferredCandidates = unusedSubUnitCandidates;
            else
            {
                return new QuestionEligibilityResult
                {
                    IsEligible = false,
                    ReasonCode = QuestionEligibilityReasonCodes.ExcludedSubUnit,
                    FailureReason = QuestionEligibilityMessageBuilder.BuildFailureMessage(
                        QuestionEligibilityReasonCodes.ExcludedSubUnit, criteria, totalInBank,
                        excludedByLast3, excludedAsDuplicate, last3InstanceIds, hadDescriptionMismatch),
                    TotalInBank = totalInBank,
                    ExcludedByLast3Instances = excludedByLast3,
                    ExcludedAsDuplicateInPaper = excludedAsDuplicate,
                    Last3InstanceIds = last3InstanceIds
                };
            }
        }

        var neverUsed = preferredCandidates.Where(q => !context.UsedQuestionIds.Contains(q.Id ?? 0))
            .OrderBy(q => q.CreatedDate)
            .ThenBy(q => q.Id)
            .FirstOrDefault();

        var selected = neverUsed ?? preferredCandidates.OrderBy(q => q.CreatedDate)
            .ThenBy(q => q.Id)
            .FirstOrDefault();

        if (selected == null)
        {
            var reasonCode = hadDescriptionMismatch
                ? QuestionEligibilityReasonCodes.DescriptionMatchFailed
                : QuestionEligibilityReasonCodes.NoQuestionsInBank;

            return new QuestionEligibilityResult
            {
                IsEligible = false,
                ReasonCode = reasonCode,
                FailureReason = QuestionEligibilityMessageBuilder.BuildFailureMessage(
                    reasonCode, criteria, totalInBank, excludedByLast3, excludedAsDuplicate,
                    last3InstanceIds, hadDescriptionMismatch),
                TotalInBank = totalInBank,
                ExcludedByLast3Instances = excludedByLast3,
                ExcludedAsDuplicateInPaper = excludedAsDuplicate,
                Last3InstanceIds = last3InstanceIds
            };
        }

        return new QuestionEligibilityResult
        {
            IsEligible = true,
            SelectedQuestion = selected,
            TotalInBank = totalInBank,
            ExcludedByLast3Instances = excludedByLast3,
            ExcludedAsDuplicateInPaper = excludedAsDuplicate,
            Last3InstanceIds = last3InstanceIds
        };
    }

    private int? ResolveEffectiveChapterId(QuestionGenerationContext context, int? subjectId, int? chapterId)
    {
        if (!chapterId.HasValue || chapterId.Value <= 0)
            return chapterId;

        if (context.EffectiveChapterIdByChapterId.TryGetValue(chapterId.Value, out var cached))
            return cached;

        var effectiveChapterId = GetEffectiveChapterId(subjectId, chapterId);
        context.EffectiveChapterIdByChapterId[chapterId.Value] = effectiveChapterId;
        return effectiveChapterId;
    }

    public IEnumerable<Question> GetEligibleQuestionsForManualSelection(int instanceId, int subjectId,
        int paperCategoryId, int questionTypeId, int chapterId)
    {
        var effectiveChapterId = GetEffectiveChapterId(subjectId, chapterId);

        LogHandler.LogInfo(
            $"[QuestionService.GetEligibleQuestionsForManualSelection] Started. InstanceId={instanceId}, SubjectId={subjectId}, PaperCategoryId={paperCategoryId}, QuestionTypeId={questionTypeId}, ChapterId={chapterId}, EffectiveChapterId={effectiveChapterId}");

        // Get last 3 instance IDs (descending order, excluding current instance)
        var last3InstanceIds = _questionLogService.Get(p => p.Status == StatusConstants.Used && p.InstanceId < instanceId, p => p.InstanceId)
            .Where(id => id.HasValue)
            .Distinct()
            .OrderByDescending(id => id.Value)
            .Take(3)
            .Select(id => id.Value)
            .ToList();

        LogHandler.LogInfo(
            $"[QuestionService.GetEligibleQuestionsForManualSelection] Last3InstanceIds=[{string.Join(",", last3InstanceIds)}]");

        // Get question IDs used in the last 3 instances
        var excludedQuestionIds = last3InstanceIds.Any()
            ? _questionLogService.Get(p => p.Status == StatusConstants.Used && last3InstanceIds.Contains(p.InstanceId.Value),
                p => p.QuestionId).Where(id => id.HasValue).Select(id => id.Value).Distinct().ToList()
            : new List<int>();

        // Get all question IDs that have been used
        var usedQuestionIds = _questionLogService.Get(p => p.Status == StatusConstants.Used, p => p.QuestionId)
            .Where(id => id.HasValue)
            .Select(id => id.Value)
            .Distinct()
            .ToList();

        LogHandler.LogInfo(
            $"[QuestionService.GetEligibleQuestionsForManualSelection] ExcludedQuestionIdsCount={excludedQuestionIds.Count}, UsedQuestionIdsCount={usedQuestionIds.Count}");

        // Build the filtered query
        var candidates = Get(p => p.SubjectId == subjectId &&
                                  p.PaperCategoryId == paperCategoryId &&
                                  p.QuestionTypeId == questionTypeId &&
                                  p.ChapterId == effectiveChapterId &&
                                  p.Status != StatusConstants.Deleted &&
                                  p.Status != StatusConstants.Rejected, p => p)
            .ToList();

        LogHandler.LogInfo(
            $"[QuestionService.GetEligibleQuestionsForManualSelection] CandidatesBeforeExclusion={candidates.Count}");

        // Exclude questions used in last 3 instances
        candidates = candidates.Where(q => !excludedQuestionIds.Contains(q.Id ?? 0)).ToList();

        LogHandler.LogInfo(
            $"[QuestionService.GetEligibleQuestionsForManualSelection] CandidatesAfterExclusion={candidates.Count}");

        if (!candidates.Any())
        {
            LogHandler.LogInfo(
                $"[QuestionService.GetEligibleQuestionsForManualSelection] No candidates after applying filters. InstanceId={instanceId}, SubjectId={subjectId}, PaperCategoryId={paperCategoryId}, QuestionTypeId={questionTypeId}, ChapterId={chapterId}, EffectiveChapterId={effectiveChapterId}");
        }

        // Separate never-used and previously-used questions
        var neverUsed = candidates.Where(q => !usedQuestionIds.Contains(q.Id ?? 0))
            .OrderBy(q => q.CreatedDate)
            .ThenBy(q => q.Id)
            .ToList();

        var previouslyUsed = candidates.Where(q => usedQuestionIds.Contains(q.Id ?? 0))
            .OrderBy(q => q.CreatedDate)
            .ThenBy(q => q.Id)
            .ToList();

        var finalResult = neverUsed.Concat(previouslyUsed).ToList();
        var sampleQuestionIds = finalResult.Take(10).Select(q => q.Id ?? 0).ToList();

        LogHandler.LogInfo(
            $"[QuestionService.GetEligibleQuestionsForManualSelection] NeverUsedCount={neverUsed.Count}, PreviouslyUsedCount={previouslyUsed.Count}, FinalCount={finalResult.Count}, SampleQuestionIds=[{string.Join(",", sampleQuestionIds)}]");

        // Return never-used first, then previously-used (all in FIFO order)
        return finalResult;
    }

    public void Accept(Question question)
    {
        // Validate fields
        ValidateFields(question);

        var existing = GetExisting(question);
        if (null == existing)
            throw new Exception("Question not found.");

        existing.ModifiedDate = DateTime.Now;
        existing.Status = StatusConstants.Accepted;

        UpdateAndSave(existing);
    }

    public void Reject(Question question)
    {
        // Validate fields
        ValidateFields(question);

        var existing = GetExisting(question);
        if (null == existing)
            throw new Exception("Question not found.");

        existing.ModifiedDate = DateTime.Now;
        existing.DeletedDate = DateTime.Now;
        existing.Status = StatusConstants.Rejected;

        UpdateAndSave(existing);
    }
    #endregion
}