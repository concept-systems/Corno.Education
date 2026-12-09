using System.Collections.Generic;
using System.Web.Mvc;
using Corno.Data.Corno.Certificates;
using Corno.Services.Certificates.Models;
using Corno.Services.Corno.Interfaces;

namespace Corno.Services.Certificates.Interfaces;

public interface ICertificateService : IMainService<Certificate>
{
    Certificate GetLatest(string prn, int certificateTypeId);
    Certificate GetByPrnInstance(string prn, int certificateTypeId, int? instanceId);
    bool IsStudentCertificatePending(string prn, int certificateTypeId);
    void SaveCertificate(Certificate certificate, IEnumerable<CertificateSubjectDetail> details);
    void MarkLinkSent(int certificateId, string smsResponse);
    string CreatePaymentLink(Certificate certificate, string successUrl, string failureUrl, string productInfo);
    void RecordPaymentAttempt(FormCollection form, string callbackSource, Payment.Interfaces.IEaseBuzzService easeBuzzService);
    double ResolveFeeAmount(int formType);
    IList<CertificateSubjectDetail> GetSubjectDetails(int certificateId);
    IList<MalpracticeExcelRowDto> GetMalpracticeExcelRows(int instanceId, int collegeId);
}
