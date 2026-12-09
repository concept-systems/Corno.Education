-- Add Grade Obtained column to Value Added Course table
IF NOT EXISTS (
    SELECT 1
    FROM sys.columns
    WHERE object_id = OBJECT_ID(N'dbo.TBL_VALUE_ADDED_COURSE')
      AND name = N'Chr_Grade_Obtained'
)
BEGIN
    ALTER TABLE dbo.TBL_VALUE_ADDED_COURSE
    ADD Chr_Grade_Obtained VARCHAR(10) NULL;
END
GO
