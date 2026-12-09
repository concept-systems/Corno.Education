-- =============================================
-- Slim Certificate / CertificateSubjectDetail columns
-- Database: Corno.Bharati.OnlineExam (DefaultConnection)
-- =============================================

USE [Corno.Bharati.OnlineExam]
GO

IF COL_LENGTH('dbo.Certificate', 'StudentName') IS NOT NULL ALTER TABLE [dbo].[Certificate] DROP COLUMN [StudentName];
IF COL_LENGTH('dbo.Certificate', 'Gender') IS NOT NULL ALTER TABLE [dbo].[Certificate] DROP COLUMN [Gender];
IF COL_LENGTH('dbo.Certificate', 'StudentMobile') IS NOT NULL ALTER TABLE [dbo].[Certificate] DROP COLUMN [StudentMobile];
IF COL_LENGTH('dbo.Certificate', 'StudentEmail') IS NOT NULL ALTER TABLE [dbo].[Certificate] DROP COLUMN [StudentEmail];
IF COL_LENGTH('dbo.Certificate', 'Photo') IS NOT NULL ALTER TABLE [dbo].[Certificate] DROP COLUMN [Photo];
IF COL_LENGTH('dbo.Certificate', 'AdmissionYear') IS NOT NULL ALTER TABLE [dbo].[Certificate] DROP COLUMN [AdmissionYear];
GO

IF COL_LENGTH('dbo.Certificate', 'FacultyId') IS NULL
    ALTER TABLE [dbo].[Certificate] ADD [FacultyId] INT NULL;
GO

IF COL_LENGTH('dbo.CertificateSubjectDetail', 'SubjectId') IS NULL
    ALTER TABLE [dbo].[CertificateSubjectDetail] ADD [SubjectId] INT NULL;
GO

IF COL_LENGTH('dbo.CertificateSubjectDetail', 'SubjectName') IS NOT NULL ALTER TABLE [dbo].[CertificateSubjectDetail] DROP COLUMN [SubjectName];
IF COL_LENGTH('dbo.CertificateSubjectDetail', 'SessionName') IS NOT NULL ALTER TABLE [dbo].[CertificateSubjectDetail] DROP COLUMN [SessionName];
IF COL_LENGTH('dbo.CertificateSubjectDetail', 'CoursePartName') IS NOT NULL ALTER TABLE [dbo].[CertificateSubjectDetail] DROP COLUMN [CoursePartName];
IF COL_LENGTH('dbo.CertificateSubjectDetail', 'SubjectCode') IS NOT NULL ALTER TABLE [dbo].[CertificateSubjectDetail] DROP COLUMN [SubjectCode];
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'UX_Certificate_Type_Prn_Instance'
      AND object_id = OBJECT_ID(N'dbo.Certificate')
)
BEGIN
    SET QUOTED_IDENTIFIER ON;
    CREATE UNIQUE INDEX [UX_Certificate_Type_Prn_Instance]
        ON [dbo].[Certificate]([CertificateTypeId], [PrnNo], [InstanceId])
        WHERE [DeletedDate] IS NULL;
END
GO
