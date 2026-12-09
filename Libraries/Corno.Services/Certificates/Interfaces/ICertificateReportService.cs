using Corno.Services.Certificates.Models;

namespace Corno.Services.Certificates.Interfaces;

public interface ICertificateReportService
{
    CertificateReportModel GetReportModel(int certificateId, CertificateReportVariant variant = CertificateReportVariant.Standard);
}
