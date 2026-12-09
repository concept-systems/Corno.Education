-- =============================================
-- Stored Procedure: TransferExamToAppTemp (OPENQUERY / EXEC AT version)
-- Purpose: Transfer Exam entries and ExamSubjects from Exam table to App_Temp tables
-- Database: BHVEDPSNET (on server 192.168.100.50)
-- Source Database: Corno.Bharati.OnlineExam (on server 192.168.100.146)
-- Parameters: @InstanceId, @CollegeId, @CoursePartId
--
-- Behavior:
--   1) Stages Paid Exam + ExamSubject locally via EXEC ... AT linked server (2 remote pulls)
--   2) Inserts missing Tbl_APP_TEMP
--   3) Backfills missing Tbl_APP_TEMP_SUB for newly inserted and existing App_Temp
--      (per SubjectCode / Num_FK_SUB_CD — inserts only codes not already present)
--
-- NOTE: Requires Linked Server from 192.168.100.50 to 192.168.100.146
-- NOTE: Prefer TransferExamToAppTemp_Production.sql (includes Num_FK_SUB_CD SMALLINT->INT alter).
--       SubjectCode values like 32772 require Num_FK_SUB_CD as INT.
-- =============================================

USE [BHVEDPSNET]
GO

-- ONE-TIME: widen Num_FK_SUB_CD if still SMALLINT
IF EXISTS (
    SELECT 1
    FROM sys.columns c
    INNER JOIN sys.types t ON c.user_type_id = t.user_type_id
    WHERE c.object_id = OBJECT_ID(N'dbo.Tbl_APP_TEMP_SUB')
      AND c.name = N'Num_FK_SUB_CD'
      AND t.name = N'smallint'
)
BEGIN
    DECLARE @PkName SYSNAME;
    SELECT @PkName = kc.name
    FROM sys.key_constraints kc
    WHERE kc.parent_object_id = OBJECT_ID(N'dbo.Tbl_APP_TEMP_SUB')
      AND kc.type = 'PK';

    IF @PkName IS NOT NULL
        EXEC(N'ALTER TABLE dbo.Tbl_APP_TEMP_SUB DROP CONSTRAINT [' + @PkName + N']');

    ALTER TABLE dbo.Tbl_APP_TEMP_SUB ALTER COLUMN Num_FK_SUB_CD INT NOT NULL;

    IF @PkName IS NOT NULL
        EXEC(N'ALTER TABLE dbo.Tbl_APP_TEMP_SUB ADD CONSTRAINT [' + @PkName + N'] PRIMARY KEY
            (Num_FK_ENTRY_ID, Num_FK_INST_NO, Num_FK_COPRT_NO, Num_FK_SUB_CD, Chr_DELETE_FLG)');

    PRINT 'Altered dbo.Tbl_APP_TEMP_SUB.Num_FK_SUB_CD to INT.';
END
GO

IF EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[TransferExamToAppTemp]') AND type in (N'P', N'PC'))
    DROP PROCEDURE [dbo].[TransferExamToAppTemp]
GO

CREATE PROCEDURE [dbo].[TransferExamToAppTemp]
    @InstanceId INT,
    @CollegeId INT,
    @CoursePartId INT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @ErrorMessage NVARCHAR(4000);
    DECLARE @ErrorSeverity INT;
    DECLARE @ErrorState INT;
    DECLARE @AppTempCount INT = 0;
    DECLARE @AppTempSubCount INT = 0;
    DECLARE @SQL NVARCHAR(MAX);

    IF OBJECT_ID('tempdb..#PaidExams') IS NOT NULL DROP TABLE #PaidExams;
    CREATE TABLE #PaidExams (
        ExamId INT NOT NULL PRIMARY KEY,
        PrnNo NVARCHAR(50) NOT NULL,
        FormNo NVARCHAR(50),
        CoursePartId INT,
        BranchId INT,
        CentreId INT,
        Bundle NVARCHAR(50),
        AadharNo NVARCHAR(50),
        ExamFee FLOAT,
        CapFee FLOAT,
        StatementOfMarksFee FLOAT,
        LateFee FLOAT,
        SuperLateFee FLOAT,
        OthersFee FLOAT,
        CertificateOfPassingFee FLOAT,
        DissertationFee FLOAT,
        BacklogFee FLOAT,
        Total FLOAT,
        TransactionId NVARCHAR(50),
        PaidAmount FLOAT,
        PaymentDate DATETIME,
        CreatedDate DATETIME,
        ModifiedDate DATETIME
    );
    CREATE NONCLUSTERED INDEX IX_PaidExams_PrnNo ON #PaidExams (PrnNo);

    IF OBJECT_ID('tempdb..#ExamSubjects') IS NOT NULL DROP TABLE #ExamSubjects;
    CREATE TABLE #ExamSubjects (
        ExamId INT NOT NULL,
        CoursePartId INT,
        SubjectCode INT NOT NULL,
        SubjectType NVARCHAR(100)
    );
    CREATE NONCLUSTERED INDEX IX_ExamSubjects_ExamId ON #ExamSubjects (ExamId);

    DECLARE @NewAppTempWithPRN TABLE (
        Num_PK_ENTRY_ID INT,
        PrnNo NVARCHAR(50)
    );

    DECLARE @AppTempMap TABLE (
        Num_PK_ENTRY_ID INT NOT NULL,
        ExamId INT NOT NULL,
        PRIMARY KEY (Num_PK_ENTRY_ID, ExamId)
    );

    BEGIN TRY
        -- Remote pull 1: Paid Exams (executed on remote server)
        SET @SQL = N'
        SELECT
            e.Id AS ExamId,
            e.PrnNo,
            e.FormNo,
            e.CoursePartId,
            e.BranchId,
            e.CentreId,
            e.Bundle,
            e.AadharNo,
            e.ExamFee,
            e.CapFee,
            e.StatementOfMarksFee,
            e.LateFee,
            e.SuperLateFee,
            e.OthersFee,
            e.CertificateOfPassingFee,
            e.DissertationFee,
            e.BacklogFee,
            e.Total,
            e.TransactionId,
            e.PaidAmount,
            e.PaymentDate,
            e.CreatedDate,
            e.ModifiedDate
        FROM [Corno.Bharati.OnlineExam].[dbo].[Exam] e
        WHERE e.InstanceId = ' + CAST(@InstanceId AS NVARCHAR(10)) + N'
            AND e.CollegeId = ' + CAST(@CollegeId AS NVARCHAR(10)) + N'
            AND e.CoursePartId = ' + CAST(@CoursePartId AS NVARCHAR(10)) + N'
            AND e.Status = ''Paid''
            AND e.PrnNo IS NOT NULL;';

        INSERT INTO #PaidExams (
            ExamId, PrnNo, FormNo, CoursePartId, BranchId, CentreId, Bundle, AadharNo,
            ExamFee, CapFee, StatementOfMarksFee, LateFee, SuperLateFee, OthersFee,
            CertificateOfPassingFee, DissertationFee, BacklogFee, Total,
            TransactionId, PaidAmount, PaymentDate, CreatedDate, ModifiedDate
        )
        EXEC (@SQL) AT [192.168.100.146];

        -- Remote pull 2: ExamSubjects for those Paid Exams
        SET @SQL = N'
        SELECT
            es.ExamId,
            es.CoursePartId,
            es.SubjectCode,
            es.SubjectType
        FROM [Corno.Bharati.OnlineExam].[dbo].[ExamSubject] es
        INNER JOIN [Corno.Bharati.OnlineExam].[dbo].[Exam] e ON e.Id = es.ExamId
        WHERE e.InstanceId = ' + CAST(@InstanceId AS NVARCHAR(10)) + N'
            AND e.CollegeId = ' + CAST(@CollegeId AS NVARCHAR(10)) + N'
            AND e.CoursePartId = ' + CAST(@CoursePartId AS NVARCHAR(10)) + N'
            AND e.Status = ''Paid''
            AND es.SubjectCode IS NOT NULL
            AND es.SubjectCode > 0;';

        INSERT INTO #ExamSubjects (ExamId, CoursePartId, SubjectCode, SubjectType)
        EXEC (@SQL) AT [192.168.100.146];

        BEGIN TRANSACTION;

        INSERT INTO Tbl_APP_TEMP (
            Num_FORM_ID,
            Chr_APP_VALID_FLG,
            DELETE_FLG,
            Chr_APP_PRN_NO,
            Num_FK_COPRT_NO,
            Num_FK_INST_NO,
            Num_FK_BR_CD,
            Num_FK_COLLEGE_CD,
            Num_FK_CENTER_CD,
            Num_FK_DistCenter_ID,
            Chr_BUNDAL_NO,
            AadharNo,
            Num_FK_STACTV_CD,
            Num_FK_STUDCAT_CD,
            Var_USR_NM,
            Dtm_DTE_CR,
            Dtm_DTE_UP,
            Chr_REPEATER_FLG,
            Chr_IMPROVEMENT_FLG,
            Num_ExamFee,
            Num_CAPFee,
            Num_StatementFee,
            Num_LateFee,
            Num_SuperLateFee,
            Num_Fine,
            Num_PassingCertificateFee,
            Num_DissertationFee,
            Num_BacklogFee,
            Num_TotalFee,
            Num_Transaction_Id,
            PaidAmount,
            PaymentDate
        )
        OUTPUT
            INSERTED.Num_PK_ENTRY_ID,
            INSERTED.Chr_APP_PRN_NO
        INTO @NewAppTempWithPRN (Num_PK_ENTRY_ID, PrnNo)
        SELECT
            CAST(ISNULL(pe.FormNo, '0') AS INT),
            'A',
            'N',
            pe.PrnNo,
            CAST(ISNULL(pe.CoursePartId, 0) AS SMALLINT),
            CAST(@InstanceId AS SMALLINT),
            CAST(ISNULL(pe.BranchId, 0) AS SMALLINT),
            CAST(@CollegeId AS SMALLINT),
            CAST(0 AS SMALLINT),
            CAST(ISNULL(pe.CentreId, 0) AS SMALLINT),
            ISNULL(pe.Bundle, ''),
            pe.AadharNo,
            CAST(0 AS SMALLINT),
            CAST(0 AS SMALLINT),
            SYSTEM_USER,
            ISNULL(pe.CreatedDate, GETDATE()),
            ISNULL(pe.ModifiedDate, GETDATE()),
            'N',
            'N',
            ISNULL(pe.ExamFee, 0),
            ISNULL(pe.CapFee, 0),
            ISNULL(pe.StatementOfMarksFee, 0),
            ISNULL(pe.LateFee, 0),
            ISNULL(pe.SuperLateFee, 0),
            ISNULL(pe.OthersFee, 0),
            ISNULL(pe.CertificateOfPassingFee, 0),
            ISNULL(pe.DissertationFee, 0),
            ISNULL(pe.BacklogFee, 0),
            ISNULL(pe.Total, 0),
            pe.TransactionId,
            ISNULL(pe.PaidAmount, 0),
            pe.PaymentDate
        FROM #PaidExams pe
        WHERE NOT EXISTS (
            SELECT 1
            FROM BHVEDPSNET.dbo.Tbl_APP_TEMP at
            WHERE at.Num_FK_INST_NO = @InstanceId
                AND at.Num_FK_COLLEGE_CD = @CollegeId
                AND at.Num_FK_COPRT_NO = @CoursePartId
                AND at.Chr_APP_PRN_NO = pe.PrnNo
        );

        SET @AppTempCount = @@ROWCOUNT;

        INSERT INTO @AppTempMap (Num_PK_ENTRY_ID, ExamId)
        SELECT n.Num_PK_ENTRY_ID, pe.ExamId
        FROM @NewAppTempWithPRN n
        INNER JOIN #PaidExams pe ON pe.PrnNo = n.PrnNo;

        -- Map every existing App_Temp -> ExamId (local joins only).
        -- Missing subjects are decided later by Num_FK_SUB_CD NOT EXISTS.
        INSERT INTO @AppTempMap (Num_PK_ENTRY_ID, ExamId)
        SELECT at.Num_PK_ENTRY_ID, pe.ExamId
        FROM BHVEDPSNET.dbo.Tbl_APP_TEMP at
        INNER JOIN #PaidExams pe ON pe.PrnNo = at.Chr_APP_PRN_NO
        WHERE at.Num_FK_INST_NO = @InstanceId
            AND at.Num_FK_COLLEGE_CD = @CollegeId
            AND at.Num_FK_COPRT_NO = @CoursePartId
            AND NOT EXISTS (
                SELECT 1
                FROM @AppTempMap m
                WHERE m.Num_PK_ENTRY_ID = at.Num_PK_ENTRY_ID
                    AND m.ExamId = pe.ExamId
            );

        INSERT INTO Tbl_APP_TEMP_SUB (
            Num_FK_ENTRY_ID,
            Num_FK_INST_NO,
            Num_FK_COPRT_NO,
            Num_FK_SUB_CD,
            Chr_DELETE_FLG,
            Chr_REPH_FLG
        )
        SELECT
            m.Num_PK_ENTRY_ID,
            CAST(@InstanceId AS SMALLINT),
            CAST(ISNULL(es.CoursePartId, 0) AS SMALLINT),
            CAST(es.SubjectCode AS INT),
            'N',
            CASE WHEN es.SubjectType = 'BackLog' THEN 'R' ELSE NULL END
        FROM @AppTempMap m
        INNER JOIN #ExamSubjects es ON es.ExamId = m.ExamId
        WHERE NOT EXISTS (
            SELECT 1
            FROM BHVEDPSNET.dbo.Tbl_APP_TEMP_SUB ats
            WHERE ats.Num_FK_ENTRY_ID = m.Num_PK_ENTRY_ID
                AND ats.Num_FK_SUB_CD = es.SubjectCode
                AND (ats.Num_FK_COPRT_NO = ISNULL(es.CoursePartId, 0) OR es.CoursePartId IS NULL)
        );

        SET @AppTempSubCount = @@ROWCOUNT;

        COMMIT TRANSACTION;

        SELECT
            'Success' AS Status,
            @AppTempCount AS AppTempRecordsInserted,
            @AppTempSubCount AS AppTempSubRecordsInserted,
            @InstanceId AS InstanceId,
            @CollegeId AS CollegeId,
            @CoursePartId AS CoursePartId,
            GETDATE() AS TransferDate;

    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0
            ROLLBACK TRANSACTION;

        SELECT
            'Error' AS Status,
            ERROR_NUMBER() AS ErrorNumber,
            ERROR_SEVERITY() AS ErrorSeverity,
            ERROR_STATE() AS ErrorState,
            ERROR_PROCEDURE() AS ErrorProcedure,
            ERROR_LINE() AS ErrorLine,
            ERROR_MESSAGE() AS ErrorMessage;

        SET @ErrorMessage = ERROR_MESSAGE();
        SET @ErrorSeverity = ERROR_SEVERITY();
        SET @ErrorState = ERROR_STATE();

        RAISERROR(@ErrorMessage, @ErrorSeverity, @ErrorState);
    END CATCH;
END;
GO

PRINT 'Stored Procedure [dbo].[TransferExamToAppTemp] created successfully.'
GO
