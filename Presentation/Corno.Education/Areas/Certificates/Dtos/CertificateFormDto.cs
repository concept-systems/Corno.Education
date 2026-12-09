using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace Corno.Education.Areas.Certificates.Dtos;

public class CertificateFormDto
{
    public int? Id { get; set; }
    public int CertificateTypeId { get; set; }

    [Display(Name = "Outward No.")]
    public string OutwardNo { get; set; }

    [Display(Name = "Instance")]
    public int? InstanceId { get; set; }

    [Display(Name = "PRN / Seat No")]
    public string PrnNo { get; set; }

    [Display(Name = "Student Name")]
    public string StudentName { get; set; }

    [Display(Name = "Gender")]
    public string Gender { get; set; }

    public int? CollegeId { get; set; }

    [Display(Name = "College")]
    public string CollegeName { get; set; }

    public int? CentreId { get; set; }
    public int? CourseId { get; set; }

    [Display(Name = "Programme")]
    public string CourseName { get; set; }

    public int? BranchId { get; set; }

    [Display(Name = "Branch")]
    public string BranchName { get; set; }

    public int? FacultyId { get; set; }

    [Display(Name = "Mobile")]
    public string StudentMobile { get; set; }

    [Display(Name = "Email")]
    public string StudentEmail { get; set; }

    [Display(Name = "Photo")]
    public string Photo { get; set; }

    [Display(Name = "Semester")]
    public string CoursePartName { get; set; }

    [Display(Name = "Admission Year")]
    public string AdmissionYear { get; set; }

    [Display(Name = "Year of Passing")]
    public string YearOfPassing { get; set; }

    [Display(Name = "Passing Session")]
    public string PassingSession { get; set; }

    [Display(Name = "Programme Duration")]
    public string ProgrammeDuration { get; set; }

    [Display(Name = "Mode of Study")]
    public string ModeOfStudy { get; set; }

    [Display(Name = "Grade / Class")]
    public string GradeClass { get; set; }

    [Display(Name = "CGPA")]
    public double? Cgpa { get; set; }

    [Display(Name = "Proportional Percentage")]
    public double? ProportionalPercentage { get; set; }

    [Display(Name = "Remark")]
    public string Remark { get; set; }

    [Display(Name = "Receiver Name")]
    public string ReceiverName { get; set; }

    [Display(Name = "Designation")]
    public string Designation { get; set; }

    [Display(Name = "Company Name")]
    public string CompanyName { get; set; }

    [Display(Name = "Address")]
    public string Address1 { get; set; }

    [Display(Name = "City")]
    public string City { get; set; }

    [Display(Name = "Pin Code")]
    public string PinCode { get; set; }

    [Display(Name = "Letter Reference No.")]
    public string LetterReferenceNo { get; set; }

    [Display(Name = "Award of Degree")]
    public string AwardOfDegree { get; set; }

    [Display(Name = "Checked and Verified by")]
    public string CheckedAndVerifiedBy { get; set; }

    [Display(Name = "Meeting Date")]
    public DateTime? MeetingDate { get; set; }

    [Display(Name = "Punishment")]
    public string Punishment { get; set; }

    [Display(Name = "Meeting Type")]
    public string MeetingType { get; set; }

    [Display(Name = "Fee Amount")]
    public double? FeeAmount { get; set; }

    [Display(Name = "Payment Status")]
    public string PaymentStatus { get; set; }

    public bool IsPaid { get; set; }

    [Display(Name = "Transaction ID")]
    public string TransactionId { get; set; }

    [Display(Name = "Transaction Date")]
    public DateTime? TransactionDate { get; set; }

    public IList<CertificateSubjectRowDto> SubjectRows { get; set; } = new List<CertificateSubjectRowDto>();
    public IList<CertificateSemesterRowDto> SemesterRows { get; set; } = new List<CertificateSemesterRowDto>();
}

public class CertificateSubjectRowDto
{
    public int SerialNo { get; set; }
    public int? CoursePartId { get; set; }
    public string CoursePartName { get; set; }
    public int? SubjectId { get; set; }
    public string SubjectCode { get; set; }
    public string SubjectName { get; set; }
    public string SessionName { get; set; }
    public string MarksObtained { get; set; }
    public string Remark { get; set; }
    public string CopyAttempted { get; set; }
    public string Description { get; set; }
    public bool IsSelected { get; set; }
}

public class CertificateSemesterRowDto
{
    public int SerialNo { get; set; }
    public int? CoursePartId { get; set; }
    public string CoursePartName { get; set; }
    public double? Sgpa { get; set; }
    public double? ProportionalPercent { get; set; }
    public bool IsSelected { get; set; }
}
