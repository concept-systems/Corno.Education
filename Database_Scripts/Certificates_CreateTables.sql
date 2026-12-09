-- =============================================
-- CERTIFICATES MODULE - DATABASE TABLES
-- Database: Corno.Bharati.OnlineExam (DefaultConnection)
-- =============================================

USE [Corno.Bharati.OnlineExam]
GO

IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[CertificateFee]') AND type IN (N'U'))
BEGIN
    CREATE TABLE [dbo].[CertificateFee] (
        [Id] INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        [CompanyId] INT NULL,
        [SerialNo] INT NULL,
        [Code] NVARCHAR(50) NULL,
        [Status] NVARCHAR(50) NULL,
        [CreatedBy] NVARCHAR(100) NULL,
        [CreatedDate] DATETIME NULL,
        [ModifiedBy] NVARCHAR(100) NULL,
        [ModifiedDate] DATETIME NULL,
        [DeletedBy] NVARCHAR(100) NULL,
        [DeletedDate] DATETIME NULL,
        [FormType] INT NOT NULL,
        [Fee] FLOAT NOT NULL
    );
    CREATE UNIQUE INDEX [UQ_CertificateFee_FormType] ON [dbo].[CertificateFee]([FormType]);
END
GO

IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[Certificate]') AND type IN (N'U'))
BEGIN
    CREATE TABLE [dbo].[Certificate] (
        [Id] INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        [CompanyId] INT NULL,
        [SerialNo] INT NULL,
        [Code] NVARCHAR(50) NULL,
        [CertificateTypeId] INT NOT NULL,
        [OutwardNo] NVARCHAR(50) NULL,
        [InstanceId] INT NULL,
        [PrnNo] NVARCHAR(20) NOT NULL,
        [CollegeId] INT NULL,
        [CentreId] INT NULL,
        [CourseId] INT NULL,
        [BranchId] INT NULL,
        [FacultyId] INT NULL,
        [YearOfPassing] NVARCHAR(20) NULL,
        [PassingSession] NVARCHAR(50) NULL,
        [ProgrammeDuration] NVARCHAR(50) NULL,
        [ModeOfStudy] NVARCHAR(50) NULL,
        [GradeClass] NVARCHAR(50) NULL,
        [Cgpa] FLOAT NULL,
        [ProportionalPercentage] FLOAT NULL,
        [Remark] NVARCHAR(500) NULL,
        [ReceiverName] NVARCHAR(200) NULL,
        [Designation] NVARCHAR(100) NULL,
        [CompanyName] NVARCHAR(200) NULL,
        [Address1] NVARCHAR(300) NULL,
        [City] NVARCHAR(100) NULL,
        [PinCode] NVARCHAR(10) NULL,
        [LetterReferenceNo] NVARCHAR(50) NULL,
        [AwardOfDegree] NVARCHAR(200) NULL,
        [CheckedAndVerifiedBy] NVARCHAR(200) NULL,
        [MeetingDate] DATETIME NULL,
        [Punishment] NVARCHAR(500) NULL,
        [MeetingType] NVARCHAR(100) NULL,
        [SmsSentStatus] NVARCHAR(1) NULL,
        [SmsSentDate] DATETIME NULL,
        [SmsResponse] NVARCHAR(MAX) NULL,
        [PaymentUrl] NVARCHAR(500) NULL,
        [PaymentLinkCreatedDate] DATETIME NULL,
        [TransactionId] NVARCHAR(50) NULL,
        [PaymentStatus] NVARCHAR(50) NULL,
        [FeeAmount] FLOAT NULL,
        [PaidAmount] FLOAT NULL,
        [PaymentDate] DATETIME NULL,
        [SettlementDate] DATETIME NULL,
        [Status] NVARCHAR(50) NULL,
        [CreatedBy] NVARCHAR(100) NULL,
        [CreatedDate] DATETIME NULL,
        [ModifiedBy] NVARCHAR(100) NULL,
        [ModifiedDate] DATETIME NULL,
        [DeletedBy] NVARCHAR(100) NULL,
        [DeletedDate] DATETIME NULL
    );
    CREATE INDEX [IX_Certificate_PrnNo_CertificateTypeId] ON [dbo].[Certificate]([PrnNo], [CertificateTypeId]);
END
GO

IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[CertificateSubjectDetail]') AND type IN (N'U'))
BEGIN
    CREATE TABLE [dbo].[CertificateSubjectDetail] (
        [Id] INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        [CompanyId] INT NULL,
        [SerialNo] INT NULL,
        [Code] NVARCHAR(50) NULL,
        [CertificateId] INT NOT NULL,
        [CoursePartId] INT NULL,
        [SubjectId] INT NULL,
        [MarksObtained] NVARCHAR(50) NULL,
        [Remark] NVARCHAR(200) NULL,
        [Sgpa] FLOAT NULL,
        [ProportionalPercent] FLOAT NULL,
        [CopyAttempted] NVARCHAR(50) NULL,
        [Description] NVARCHAR(500) NULL,
        [IsSelected] BIT NULL,
        [Status] NVARCHAR(50) NULL,
        [CreatedBy] NVARCHAR(100) NULL,
        [CreatedDate] DATETIME NULL,
        [ModifiedBy] NVARCHAR(100) NULL,
        [ModifiedDate] DATETIME NULL,
        [DeletedBy] NVARCHAR(100) NULL,
        [DeletedDate] DATETIME NULL
        CONSTRAINT [FK_CertificateSubjectDetail_Certificate] FOREIGN KEY ([CertificateId])
            REFERENCES [dbo].[Certificate]([Id])
    );
    CREATE INDEX [IX_CertificateSubjectDetail_CertificateId] ON [dbo].[CertificateSubjectDetail]([CertificateId]);
END
GO

IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[CertificatePayment]') AND type IN (N'U'))
BEGIN
    CREATE TABLE [dbo].[CertificatePayment] (
        [Id] INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        [CompanyId] INT NULL,
        [SerialNo] INT NULL,
        [Code] NVARCHAR(50) NULL,
        [CertificateId] INT NOT NULL,
        [TransactionId] NVARCHAR(50) NULL,
        [Amount] FLOAT NULL,
        [PaymentStatus] NVARCHAR(50) NULL,
        [PaymentDate] DATETIME NULL,
        [CallbackSource] NVARCHAR(20) NULL,
        [EaseBuzzStatus] NVARCHAR(50) NULL,
        [IsPrimaryPayment] BIT NOT NULL DEFAULT 0,
        [Remarks] NVARCHAR(500) NULL,
        [Status] NVARCHAR(50) NULL,
        [CreatedBy] NVARCHAR(100) NULL,
        [CreatedDate] DATETIME NULL,
        [ModifiedBy] NVARCHAR(100) NULL,
        [ModifiedDate] DATETIME NULL,
        [DeletedBy] NVARCHAR(100) NULL,
        [DeletedDate] DATETIME NULL,
        CONSTRAINT [FK_CertificatePayment_Certificate] FOREIGN KEY ([CertificateId])
            REFERENCES [dbo].[Certificate]([Id])
    );
    CREATE INDEX [IX_CertificatePayment_CertificateId] ON [dbo].[CertificatePayment]([CertificateId]);
    CREATE INDEX [IX_CertificatePayment_TransactionId] ON [dbo].[CertificatePayment]([TransactionId]);
END
GO

IF NOT EXISTS (SELECT 1 FROM [dbo].[CertificateFee])
BEGIN
    INSERT INTO [dbo].[CertificateFee] ([FormType], [Fee], [Status], [CreatedDate], [CompanyId], [SerialNo])
    VALUES (1, 500, 'Active', GETDATE(), 1, 0), (2, 500, 'Active', GETDATE(), 1, 0),
           (3, 500, 'Active', GETDATE(), 1, 0), (4, 500, 'Active', GETDATE(), 1, 0),
           (5, 500, 'Active', GETDATE(), 1, 0), (6, 500, 'Active', GETDATE(), 1, 0),
           (7, 500, 'Active', GETDATE(), 1, 0);
END
GO
