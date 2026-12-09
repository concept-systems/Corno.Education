using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;
using Corno.Data.Common;
using Corno.Globals.Constants;

namespace Corno.Data.Corno.Certificates;

public class Certificate : BaseModel
{
    public Certificate()
    {
        CertificateSubjectDetails = new HashSet<CertificateSubjectDetail>();
        CertificatePayments = new HashSet<CertificatePayment>();
        PaymentStatus = StatusConstants.InProcess;
        SmsSentStatus = "N";
    }

    public int CertificateTypeId { get; set; }
    public string OutwardNo { get; set; }
    public int? InstanceId { get; set; }

    public string PrnNo { get; set; }
    public int? CollegeId { get; set; }
    public int? CentreId { get; set; }
    public int? CourseId { get; set; }
    public int? BranchId { get; set; }
    public int? FacultyId { get; set; }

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

    public string SmsSentStatus { get; set; }
    public DateTime? SmsSentDate { get; set; }
    public string SmsResponse { get; set; }

    public string PaymentUrl { get; set; }
    public DateTime? PaymentLinkCreatedDate { get; set; }
    public string TransactionId { get; set; }
    public string PaymentStatus { get; set; }
    public double? FeeAmount { get; set; }
    public double? PaidAmount { get; set; }
    public DateTime? PaymentDate { get; set; }
    public DateTime? SettlementDate { get; set; }

    public virtual ICollection<CertificateSubjectDetail> CertificateSubjectDetails { get; set; }
    public virtual ICollection<CertificatePayment> CertificatePayments { get; set; }

    [NotMapped]
    public bool IsPaid => PaymentStatus == StatusConstants.Paid;
}
