# Question Reuse Rules Implementation

## Overview
This document describes the implementation of question reuse rules for both automatic and manual paper generation in the legacy Question Bank module.

## Requirements Implemented

### 1. Prioritize Never-Used Questions
- Questions that have never been marked as "Used" in the QuestionLog table are selected first
- This ensures fresh questions are utilized before reusing older questions

### 2. FIFO Ordering
- Questions are ordered by `Question.CreatedDate` ascending (oldest first)
- Tie-breaking is done using `Question.Id` ascending
- This ensures consistent, predictable selection order

### 3. Last-3-Instance Exclusion
- Questions used in the last 3 instances are excluded from selection
- Instance ordering uses `InstanceId` descending to identify the most recent sessions
- Only instances prior to the current instance are considered (InstanceId < currentInstanceId)
- This prevents over-exposure of questions in recent examinations

## Implementation Details

### Service Layer Changes

#### IQuestionService Interface
Added two new methods:

```csharp
Question GetNextEligibleQuestionForGeneration(
	int? subjectId, 
	int? paperCategoryId, 
	int? questionTypeId,
	int? chapterId, 
	int? difficultyLevel, 
	int instanceId);

IEnumerable<Question> GetEligibleQuestionsForManualSelection(
	int instanceId, 
	int subjectId,
	int paperCategoryId, 
	int questionTypeId, 
	int chapterId);
```

#### QuestionService Implementation

Both methods implement the same reuse logic:

1. **Identify Last 3 Instances**: Query QuestionLog for the 3 most recent instance IDs where questions were marked as "Used", ordered by InstanceId descending, excluding the current instance

2. **Build Exclusion List**: Collect all question IDs that were used in those 3 instances

3. **Identify All Used Questions**: Collect all question IDs that have ever been marked as "Used"

4. **Apply Filters**: Filter questions by the specified criteria (subject, paper category, question type, chapter, difficulty level)

5. **Exclude Recent Usage**: Remove questions from the candidate list if they appear in the last-3-instance exclusion list

6. **Prioritize Never-Used**: Separate candidates into:
   - Never-used questions (not in the all-used list)
   - Previously-used questions (in the all-used list but not in last-3-instances)

7. **Apply FIFO Ordering**: Order both groups by CreatedDate ascending, then Id ascending

8. **Return Results**:
   - `GetNextEligibleQuestionForGeneration`: Returns the first eligible question (for automatic generation)
   - `GetEligibleQuestionsForManualSelection`: Returns all eligible questions, never-used first (for manual selection)

### Controller Layer Changes

#### PaperGenerationController

##### Automatic Generation (Generate Method)
**Before**: Used a simple query with status filters and ordered by CreatedDate descending
```csharp
var bestQuestion = _questionService.Get(p =>
	p.SubjectId == existingPaper.SubjectId &&
	p.PaperCategoryId == existingPaper.PaperCategoryId &&
	p.QuestionTypeId == detail.QuestionTypeId &&
	p.ChapterId == detail.ChapterId &&
	p.DifficultyLevel == detail.DifficultyLevel &&
	(p.Status == StatusConstants.Active ||
	 p.Status == StatusConstants.Created ||
	 p.Status == StatusConstants.Modified ||
	 p.Status == StatusConstants.Used), p => p,
	p => p.OrderByDescending(q => q.CreatedDate))
	.FirstOrDefault();
```

**After**: Calls the new service method with reuse rules
```csharp
var bestQuestion = _questionService.GetNextEligibleQuestionForGeneration(
	existingPaper.SubjectId,
	existingPaper.PaperCategoryId,
	detail.QuestionTypeId,
	detail.ChapterId,
	detail.DifficultyLevel,
	instanceId);
```

##### Manual Selection (GetAvailableQuestions Method)
**Before**: Retrieved questions with basic filters ordered by CreatedDate descending
```csharp
var questions = _questionService.Get(p =>
	p.InstanceId == sessionData.InstanceId &&
	p.SubjectId == subjectId &&
	(paperCategoryId <= 0 || p.PaperCategoryId == paperCategoryId) &&
	(questionTypeId <= 0 || p.QuestionTypeId == questionTypeId) &&
	(chapterId <= 0 || p.ChapterId == chapterId), p => p,
	p => p.OrderByDescending(q => q.CreatedDate))
	.Take(100)
	.ToList();
```

**After**: Calls the new eligibility service method
```csharp
var questions = _questionService.GetEligibleQuestionsForManualSelection(
	sessionData.InstanceId,
	subjectId,
	paperCategoryId,
	questionTypeId,
	chapterId)
	.Take(100)
	.ToList();
```

##### Manual Question Assignment (UpdatePaperDetail Method)
**Enhancement**: Now marks manually selected questions as "Used" in the QuestionLog
```csharp
// Mark question as used
if (Session[User.Identity.Name] is SessionData sessionData && question.Id.HasValue)
{
	_questionService.MarkQuestionsUsed(
		new[] { question.Id.Value },
		sessionData.InstanceId,
		User.Identity.Name,
		$"Question manually selected for paper. PaperId: {paper.Id}, PaperDetailId: {paperDetailId}");
}
```

## Benefits

### 1. Centralized Business Logic
- Reuse rules are implemented once in the service layer
- Both automatic and manual flows use the same logic
- Easier to maintain and modify in the future

### 2. Fair Question Distribution
- Never-used questions get first priority
- FIFO ensures oldest questions are used first
- Prevents "favorites" from being overused

### 3. Reduced Question Fatigue
- Last-3-instance exclusion prevents students from seeing the same questions repeatedly
- Maintains exam integrity across sessions

### 4. Audit Trail
- All question usage is logged in QuestionLog with status "Used"
- Manual and automatic selection both create audit records
- Enables future analytics and reporting

## Testing Recommendations

1. **Test Never-Used Priority**: Create new questions and verify they are selected before older used questions
2. **Test FIFO Ordering**: Verify questions are selected in creation date order
3. **Test Last-3-Instance Exclusion**: Use questions in 3 consecutive instances and verify they are excluded in the 4th
4. **Test Manual Selection**: Verify manual selection shows the same eligible questions as automatic generation
5. **Test Edge Cases**: 
   - No eligible questions available
   - All questions used in last 3 instances
   - Only never-used questions available

## Future Enhancements

1. **Configurable Exclusion Window**: Allow administrators to configure the number of instances (currently hardcoded to 3)
2. **Subject-Specific Rules**: Different reuse rules for different subjects or question types
3. **Usage Analytics**: Dashboard showing question usage patterns and reuse statistics
4. **Weighted Selection**: Consider factors like question quality, difficulty balance, etc.
