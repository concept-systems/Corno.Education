-- =============================================
-- Extend legacy Tbl_STUDENT_DEBARRED for Certificate malpractice dual-write
-- Database: BHVEDPSNET (CoreContext)
-- =============================================

USE [BHVEDPSNET]
GO

SET QUOTED_IDENTIFIER ON;
GO

-- Identity primary key for EF GenericRepositoryCore Update([Key])
IF COL_LENGTH('dbo.Tbl_STUDENT_DEBARRED', 'Id') IS NULL
BEGIN
    ALTER TABLE [dbo].[Tbl_STUDENT_DEBARRED] ADD [Id] INT IDENTITY(1,1) NOT NULL;
END
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.key_constraints
    WHERE parent_object_id = OBJECT_ID(N'dbo.Tbl_STUDENT_DEBARRED')
      AND type = 'PK'
)
BEGIN
    ALTER TABLE [dbo].[Tbl_STUDENT_DEBARRED]
        ADD CONSTRAINT [PK_Tbl_STUDENT_DEBARRED] PRIMARY KEY CLUSTERED ([Id]);
END
GO

-- Allow certificate inserts when course-part is unknown
IF EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID(N'dbo.Tbl_STUDENT_DEBARRED')
      AND name = 'Num_FK_COPRT_NO'
      AND is_nullable = 0
)
BEGIN
    ALTER TABLE [dbo].[Tbl_STUDENT_DEBARRED] ALTER COLUMN [Num_FK_COPRT_NO] SMALLINT NULL;
END
GO

IF COL_LENGTH('dbo.Tbl_STUDENT_DEBARRED', 'CertificateId') IS NULL ALTER TABLE [dbo].[Tbl_STUDENT_DEBARRED] ADD [CertificateId] INT NULL;
IF COL_LENGTH('dbo.Tbl_STUDENT_DEBARRED', 'Num_PK_CO_CD') IS NULL ALTER TABLE [dbo].[Tbl_STUDENT_DEBARRED] ADD [Num_PK_CO_CD] INT NULL;
IF COL_LENGTH('dbo.Tbl_STUDENT_DEBARRED', 'Num_PK_FA_CD') IS NULL ALTER TABLE [dbo].[Tbl_STUDENT_DEBARRED] ADD [Num_PK_FA_CD] INT NULL;
IF COL_LENGTH('dbo.Tbl_STUDENT_DEBARRED', 'Num_PK_COLLEGE_CD') IS NULL ALTER TABLE [dbo].[Tbl_STUDENT_DEBARRED] ADD [Num_PK_COLLEGE_CD] INT NULL;
IF COL_LENGTH('dbo.Tbl_STUDENT_DEBARRED', 'Num_PK_DistCenter_ID') IS NULL ALTER TABLE [dbo].[Tbl_STUDENT_DEBARRED] ADD [Num_PK_DistCenter_ID] INT NULL;
IF COL_LENGTH('dbo.Tbl_STUDENT_DEBARRED', 'Num_PK_BR_CD') IS NULL ALTER TABLE [dbo].[Tbl_STUDENT_DEBARRED] ADD [Num_PK_BR_CD] INT NULL;
IF COL_LENGTH('dbo.Tbl_STUDENT_DEBARRED', 'Description') IS NULL ALTER TABLE [dbo].[Tbl_STUDENT_DEBARRED] ADD [Description] NVARCHAR(1000) NULL;
IF COL_LENGTH('dbo.Tbl_STUDENT_DEBARRED', 'Meeting_Date') IS NULL ALTER TABLE [dbo].[Tbl_STUDENT_DEBARRED] ADD [Meeting_Date] DATETIME NULL;
IF COL_LENGTH('dbo.Tbl_STUDENT_DEBARRED', 'Punishment') IS NULL ALTER TABLE [dbo].[Tbl_STUDENT_DEBARRED] ADD [Punishment] NVARCHAR(500) NULL;
IF COL_LENGTH('dbo.Tbl_STUDENT_DEBARRED', 'Link_sent_date') IS NULL ALTER TABLE [dbo].[Tbl_STUDENT_DEBARRED] ADD [Link_sent_date] DATETIME NULL;
IF COL_LENGTH('dbo.Tbl_STUDENT_DEBARRED', 'Fine_Amount') IS NULL ALTER TABLE [dbo].[Tbl_STUDENT_DEBARRED] ADD [Fine_Amount] FLOAT NULL;
IF COL_LENGTH('dbo.Tbl_STUDENT_DEBARRED', 'Transaction_ID') IS NULL ALTER TABLE [dbo].[Tbl_STUDENT_DEBARRED] ADD [Transaction_ID] NVARCHAR(50) NULL;
IF COL_LENGTH('dbo.Tbl_STUDENT_DEBARRED', 'Transaction_Date') IS NULL ALTER TABLE [dbo].[Tbl_STUDENT_DEBARRED] ADD [Transaction_Date] DATETIME NULL;
IF COL_LENGTH('dbo.Tbl_STUDENT_DEBARRED', 'Transaction_Amount') IS NULL ALTER TABLE [dbo].[Tbl_STUDENT_DEBARRED] ADD [Transaction_Amount] FLOAT NULL;
IF COL_LENGTH('dbo.Tbl_STUDENT_DEBARRED', 'Num_MOBILE') IS NULL ALTER TABLE [dbo].[Tbl_STUDENT_DEBARRED] ADD [Num_MOBILE] NVARCHAR(20) NULL;
IF COL_LENGTH('dbo.Tbl_STUDENT_DEBARRED', 'Chr_Student_Email') IS NULL ALTER TABLE [dbo].[Tbl_STUDENT_DEBARRED] ADD [Chr_Student_Email] NVARCHAR(100) NULL;
IF COL_LENGTH('dbo.Tbl_STUDENT_DEBARRED', 'Checked_and_Verified_by') IS NULL ALTER TABLE [dbo].[Tbl_STUDENT_DEBARRED] ADD [Checked_and_Verified_by] NVARCHAR(200) NULL;
IF COL_LENGTH('dbo.Tbl_STUDENT_DEBARRED', 'Meeting_Type') IS NULL ALTER TABLE [dbo].[Tbl_STUDENT_DEBARRED] ADD [Meeting_Type] NVARCHAR(50) NULL;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_Tbl_STUDENT_DEBARRED_CertificateId'
      AND object_id = OBJECT_ID(N'dbo.Tbl_STUDENT_DEBARRED')
)
BEGIN
    CREATE INDEX [IX_Tbl_STUDENT_DEBARRED_CertificateId]
        ON [dbo].[Tbl_STUDENT_DEBARRED]([CertificateId]);
END
GO

-- Migrate any rows previously written to the temporary certificate table
IF OBJECT_ID(N'dbo.Tbl_CERTIFICATE_DEBARRED', N'U') IS NOT NULL
BEGIN
    INSERT INTO [dbo].[Tbl_STUDENT_DEBARRED] (
        [Chr_FK_PRN_NO], [Num_FK_INST_NO], [CertificateId], [Num_PK_CO_CD], [Num_PK_FA_CD],
        [Num_PK_COLLEGE_CD], [Num_PK_DistCenter_ID], [Num_PK_BR_CD], [Description],
        [Meeting_Date], [Punishment], [Link_sent_date], [Fine_Amount], [Transaction_ID],
        [Transaction_Date], [Transaction_Amount], [Num_MOBILE], [Chr_Student_Email],
        [Checked_and_Verified_by], [Meeting_Type], [Var_USR_NM], [Dtm_DTE_CR], [Dtm_DTE_UP]
    )
    SELECT
        LEFT(c.[Chr_FK_PRN_NO], 10), c.[Num_FK_INST_NO], c.[CertificateId], c.[Num_PK_CO_CD], c.[Num_PK_FA_CD],
        c.[Num_PK_COLLEGE_CD], c.[Num_PK_DistCenter_ID], c.[Num_PK_BR_CD], c.[Description],
        c.[Meeting_Date], c.[Punishment], c.[Link_sent_date], c.[Fine_Amount], c.[Transaction_ID],
        c.[Transaction_Date], c.[Transaction_Amount], c.[Num_MOBILE], c.[Chr_Student_Email],
        c.[Checked_and_Verified_by], c.[Meeting_Type], LEFT(c.[Var_USR_NM], 12), c.[Dtm_DTE_CR], c.[Dtm_DTE_UP]
    FROM [dbo].[Tbl_CERTIFICATE_DEBARRED] c
    WHERE c.[CertificateId] IS NOT NULL
      AND NOT EXISTS (
          SELECT 1 FROM [dbo].[Tbl_STUDENT_DEBARRED] s
          WHERE s.[CertificateId] = c.[CertificateId]
      );
END
GO
