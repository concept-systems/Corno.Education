using Corno.Data.Common;

namespace Corno.Data.Corno.Certificates;

public class CertificateSubjectDetail : BaseModel
{
    public int CertificateId { get; set; }
    public int? CoursePartId { get; set; }
    public int? SubjectId { get; set; }
    public string MarksObtained { get; set; }
    public string Remark { get; set; }
    public double? Sgpa { get; set; }
    public double? ProportionalPercent { get; set; }
    public string CopyAttempted { get; set; }
    public string Description { get; set; }
    public bool? IsSelected { get; set; }

    public virtual Certificate Certificate { get; set; }
}
