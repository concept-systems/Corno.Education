namespace Corno.Education.Areas.Certificates.Dtos;

public class CertificateFeeRowDto
{
    public int? Id { get; set; }
    public int FormType { get; set; }
    public string FormTypeName { get; set; }
    public double Fee { get; set; }
    public string Status { get; set; }
}
