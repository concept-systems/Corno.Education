using Corno.Data.Corno.Question_Bank;
using Corno.Services.Corno.Interfaces;
using System.Collections.Generic;
using Corno.Data.Corno.Question_Bank.Dtos;
using Corno.Data.Corno.Question_Bank.Models;
using Corno.Services.Corno.Question_Bank.Models;

namespace Corno.Services.Corno.Question_Bank.Interfaces;

public interface IQuestionService : IMainService<Question>
{
    #region -- Methods --

    void ValidateFields(Question question);
    //List<QuestionIndexDto> GetQuestions(QuestionBankViewModel bankViewModel);

    //void Save(Question question);
    void Accept(Question question);
    void Reject(Question question);

    // Common create/edit save logic moved to service
    void SaveQuestion(Question question, int staffId, int instanceId, bool isEdit);
    void EnsureQuestionIsNotDuplicate(Question question, bool isEdit);
    void EnsureNotDuplicateInPaper(string candidateHtml, IEnumerable<string> otherDescriptionsInPaper);

    void MarkQuestionsUsed(IEnumerable<int> questionIds, int instanceId, int? paperId, string userId, string remarks);

    void ReleaseQuestionsFromPaper(int paperId, int instanceId, IEnumerable<int> questionIds, string userId);

    // Smart candidate selection for automatic generation with FIFO and reuse rules
    Question GetNextEligibleQuestionForGeneration(int? subjectId, int? paperCategoryId, int? questionTypeId,
        int? chapterId, int? difficultyLevel, int instanceId, IEnumerable<int> excludedQuestionIds = null,
        IEnumerable<int> usedSubUnitIdsForGroup = null);

    QuestionEligibilityResult ExplainEligibilityForGeneration(int? subjectId, int? paperCategoryId,
        int? questionTypeId, int? chapterId, int? difficultyLevel, int instanceId,
        QuestionEligibilityCriteria criteria, IEnumerable<int> excludedQuestionIds = null,
        IEnumerable<int> usedSubUnitIdsForGroup = null, bool hadDescriptionMismatch = false,
        QuestionGenerationContext generationContext = null);

    QuestionGenerationContext BuildGenerationContext(int? subjectId, int? paperCategoryId, int instanceId,
        IEnumerable<int> chapterIds = null);

    // Filtered candidate list for manual selection with reuse rules
    IEnumerable<Question> GetEligibleQuestionsForManualSelection(int instanceId, int subjectId, 
        int paperCategoryId, int questionTypeId, int chapterId);

    #endregion
}