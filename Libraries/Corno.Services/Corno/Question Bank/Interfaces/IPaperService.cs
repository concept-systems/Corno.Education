using Corno.Data.Corno.Question_Bank;
using Corno.Data.Corno.Question_Bank.Models;
using Corno.Data.ViewModels.Appointment;
using Corno.Services.Corno.Interfaces;
using Corno.Services.Corno.Question_Bank.Models;
using DevExpress.XtraRichEdit;
using System.Collections.Generic;
using System.Web;
using Telerik.Windows.Documents.Flow.Model;

namespace Corno.Services.Corno.Question_Bank.Interfaces;

public interface IPaperService : IMainService<Paper>
{
    #region -- Methods --

    Paper GetById(int id);
    Paper GetQuestions(Paper questionBankModel);

    void ValidateFields(Paper paper, bool validateDetails = true);

    int GetTaxonomy(string question);
    void UpdateTaxonomy(Paper paper);
    void Save(Paper paper);

    void ApplyGeneratedQuestions(IReadOnlyList<(int PaperDetailId, Question Question)> assignments);

    void ReleasePaperQuestions(int paperId, string userId);

    RadFlowDocument Draw(Paper paper);
    RichEditDocumentServer DrawRichEdit(Paper paper, bool includeModelAnswers = false, bool compactSpacing = false);
    byte[] ExportPaperPdf(int paperId, bool includeModelAnswers = false, bool compactSpacing = false);
    string GetPaperExportFileName(int paperId, bool includeModelAnswers = false);
    PaperAnalysisDto BuildAnalysis(int paperId);
    void DrawPaper(int paperId, bool requireDocumentContent);
    string GetQuestionTypeName(int? questionTypeId);

    void Create(ReportModel reportModel, int setsToBeDrawn);

    void UploadModelAnswer(HttpPostedFileBase pdfModelAnswer, string basePath, Paper paer);

    #endregion
}