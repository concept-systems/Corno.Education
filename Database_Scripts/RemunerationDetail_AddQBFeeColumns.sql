-- Add Question Bank fee columns to RemunerationDetail (same type as Fee)
IF NOT EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID(N'dbo.RemunerationDetail') AND name = N'QB_QuestionFee')
BEGIN
    ALTER TABLE dbo.RemunerationDetail ADD QB_QuestionFee FLOAT NULL;
END
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID(N'dbo.RemunerationDetail') AND name = N'QB_QuestionModelAnswerFee')
BEGIN
    ALTER TABLE dbo.RemunerationDetail ADD QB_QuestionModelAnswerFee FLOAT NULL;
END
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID(N'dbo.RemunerationDetail') AND name = N'QB_ModeratorFee')
BEGIN
    ALTER TABLE dbo.RemunerationDetail ADD QB_ModeratorFee FLOAT NULL;
END
GO

-- QB_ModeratorModelAnswerFee is not used; ModelAnswers column already exists.
IF EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID(N'dbo.RemunerationDetail') AND name = N'QB_ModeratorModelAnswerFee')
BEGIN
    ALTER TABLE dbo.RemunerationDetail DROP COLUMN QB_ModeratorModelAnswerFee;
END
GO
