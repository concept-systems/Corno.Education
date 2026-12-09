using Corno.Data.Common;

namespace Corno.Data.Corno.Certificates;

public class CertificateFee : BaseModel
{
    public int FormType { get; set; }
    public double Fee { get; set; }
}
