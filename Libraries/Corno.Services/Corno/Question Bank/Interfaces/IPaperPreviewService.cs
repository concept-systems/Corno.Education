using Corno.Data.Corno.Question_Bank.Models;
using Corno.Services.Corno.Interfaces;
using System.IO;
using Telerik.Windows.Documents.Flow.Model;

namespace Corno.Services.Corno.Question_Bank.Interfaces;

public interface IPaperPreviewService : IBaseService
{
    #region -- Methods --

    RadFlowDocument CreateWordFile(Paper paper);
    byte[] ExportToPdf(RadFlowDocument document);
    //string ConvertByteArrayToHtml(byte[] bytes);

    #endregion
}
