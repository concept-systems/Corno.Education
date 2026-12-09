using System.Linq;
using Corno.Data.Corno.Certificates;
using Corno.Services.Certificates.Interfaces;
using Corno.Services.Corno;

namespace Corno.Services.Certificates;

public class CertificateFeeService : MainService<CertificateFee>, ICertificateFeeService
{
    public CertificateFee GetFee(int formType)
    {
        return GetQuery().FirstOrDefault(f => f.FormType == formType);
    }
}
