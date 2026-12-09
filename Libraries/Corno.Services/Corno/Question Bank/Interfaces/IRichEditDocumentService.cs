using Corno.Data.Corno.Question_Bank.Models;
using Corno.Services.Corno.Interfaces;
using DevExpress.XtraRichEdit;

namespace Corno.Services.Corno.Question_Bank.Interfaces;

public interface IRichEditDocumentService : IBaseService
{
    #region -- Methods --

    RichEditDocumentServer CreateWordFile(Paper paper, bool includeModelAnswers = false, bool compactSpacing = false);
    string ConvertByteArrayToHtml(PaperDetail paperDetail, bool bForeDocumentBytes = false);
    byte[] ConvertHtmlToByteArray(string htmlContent);
    string ConvertByteArrayToPlainText(byte[] bytes);

    #endregion
}