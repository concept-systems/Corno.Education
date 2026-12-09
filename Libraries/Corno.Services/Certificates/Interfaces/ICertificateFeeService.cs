using Corno.Data.Corno.Certificates;
using Corno.Services.Corno.Interfaces;

namespace Corno.Services.Certificates.Interfaces;

public interface ICertificateFeeService : IMainService<CertificateFee>
{
    CertificateFee GetFee(int formType);
}
