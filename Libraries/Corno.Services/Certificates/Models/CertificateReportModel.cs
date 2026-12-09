using System;
using System.Collections.Generic;

namespace Corno.Services.Certificates.Models;

public class CertificateReportModel
{
    public string ReportTitle { get; set; }
    public string CertificateTypeName { get; set; }
    public string OutwardNo { get; set; }
    public string PrnNo { get; set; }
    public string StudentName { get; set; }
    public string Gender { get; set; }
    public string CollegeName { get; set; }
    public string CourseName { get; set; }
    public string BranchName { get; set; }
    public string AdmissionYear { get; set; }
    public string YearOfPassing { get; set; }
    public string PassingSession { get; set; }
    public string ProgrammeDuration { get; set; }
    public string ModeOfStudy { get; set; }
    public string GradeClass { get; set; }
    public double? Cgpa { get; set; }
    public double? ProportionalPercentage { get; set; }
    public string Remark { get; set; }
    public string ReceiverName { get; set; }
    public string Designation { get; set; }
    public string CompanyName { get; set; }
    public string Address1 { get; set; }
    public string City { get; set; }
    public string PinCode { get; set; }
    public string LetterReferenceNo { get; set; }
    public string AwardOfDegree { get; set; }
    public string CheckedAndVerifiedBy { get; set; }
    public DateTime? MeetingDate { get; set; }
    public string Punishment { get; set; }
    public string MeetingType { get; set; }
    public double? FeeAmount { get; set; }
    public double? PaidAmount { get; set; }
    public DateTime? PaymentDate { get; set; }
    public string PaymentStatus { get; set; }
    public string BodyText { get; set; }
    public string DetailLines { get; set; }
    public IList<CertificateReportDetailLine> DetailRows { get; set; } = new List<CertificateReportDetailLine>();
}

public class CertificateReportDetailLine
{
    public int SerialNo { get; set; }
    public string Column1 { get; set; }
    public string Column2 { get; set; }
    public string Column3 { get; set; }
    public string Column4 { get; set; }
    public string Column5 { get; set; }
}
