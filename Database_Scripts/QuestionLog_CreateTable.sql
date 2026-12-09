IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[QuestionLog]') AND type IN (N'U'))
BEGIN
	CREATE TABLE [dbo].[QuestionLog]
	(
		[Id] INT IDENTITY(1,1) NOT NULL,
		[CompanyId] INT NULL,
		[SerialNo] INT NULL,
		[Code] NVARCHAR(MAX) NULL,
		[Status] NVARCHAR(MAX) NULL,
		[CreatedBy] NVARCHAR(MAX) NULL,
		[CreatedDate] DATETIME NULL,
		[ModifiedBy] NVARCHAR(MAX) NULL,
		[ModifiedDate] DATETIME NULL,
		[DeletedBy] NVARCHAR(MAX) NULL,
		[DeletedDate] DATETIME NULL,

		[QuestionId] INT NOT NULL,
		[InstanceId] INT NULL,
		[Date] DATETIME NULL,
		[Remarks] NVARCHAR(MAX) NULL,

		CONSTRAINT [PK_QuestionLog] PRIMARY KEY CLUSTERED ([Id] ASC),
		CONSTRAINT [FK_QuestionLog_Question] FOREIGN KEY ([QuestionId]) REFERENCES [dbo].[Question]([Id])
	);

	CREATE NONCLUSTERED INDEX [IX_QuestionLog_QuestionId] ON [dbo].[QuestionLog]([QuestionId]);
	CREATE NONCLUSTERED INDEX [IX_QuestionLog_InstanceId] ON [dbo].[QuestionLog]([InstanceId]);
	CREATE NONCLUSTERED INDEX [IX_QuestionLog_Date] ON [dbo].[QuestionLog]([Date]);
END
GO
