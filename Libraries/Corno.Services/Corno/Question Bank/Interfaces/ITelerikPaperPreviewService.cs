using Corno.Data.Corno.Question_Bank.Models;
using Corno.Services.Corno.Interfaces;
using Telerik.Windows.Documents.Flow.Model;

namespace Corno.Services.Corno.Question_Bank.Interfaces;

public interface ITelerikPaperPreviewService : IBaseService
{
    RadFlowDocument CreateWordFile(Paper paper, bool includeModelAnswers = false);
    byte[] ExportToPdf(RadFlowDocument document);
    byte[] ExportPaperPdf(Paper paper, bool includeModelAnswers = false);
}
