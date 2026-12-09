using System;
using System.Collections.Generic;
using Ganss.Excel;

namespace Corno.Services.Certificates.Models;

public class CertificateStudentDto
{
    public string PrnNo { get; set; }
    public string StudentName { get; set; }
    public string Gender { get; set; }
    public int? CollegeId { get; set; }
    public string CollegeName { get; set; }
    public int? CentreId { get; set; }
    public int? CourseId { get; set; }
    public string CourseName { get; set; }
    public int? BranchId { get; set; }
    public string BranchName { get; set; }
    public int? FacultyId { get; set; }
    public string StudentMobile { get; set; }
    public string StudentEmail { get; set; }
    public string Photo { get; set; }
    public string CoursePartName { get; set; }
    public string AdmissionYear { get; set; }
    public string YearOfPassing { get; set; }
    public string PassingSession { get; set; }
    public string ProgrammeDuration { get; set; }
    public string ModeOfStudy { get; set; }
    public string GradeClass { get; set; }
    public double? Cgpa { get; set; }
    public double? ProportionalPercentage { get; set; }
}

public class BacklogSubjectRowDto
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
    public bool IsSelected { get; set; }
}

public class SemesterSgpaRowDto
{
    public int SerialNo { get; set; }
    public int? CoursePartId { get; set; }
    public string CoursePartName { get; set; }
    public double? Sgpa { get; set; }
    public double? ProportionalPercent { get; set; }
    public bool IsSelected { get; set; }
}

public class MalpracticeSubjectRowDto
{
    public int SerialNo { get; set; }
    public int? CoursePartId { get; set; }
    public string CoursePartName { get; set; }
    public int? SubjectId { get; set; }
    public string SubjectCode { get; set; }
    public string SubjectName { get; set; }
    public string CopyAttempted { get; set; }
    public string Description { get; set; }
    public bool IsSelected { get; set; }
}

public class MalpracticeExcelRowDto
{
    [Column("Sr.")]
    public int SerialNo { get; set; }

    [Column("FacyltyID")]
    public int? FacultyId { get; set; }

    [Column("Faculty Name")]
    public string FacultyName { get; set; }

    [Column("College Id")]
    public int? CollegeId { get; set; }

    [Column("College Name")]
    public string CollegeName { get; set; }

    [Column("PRN")]
    public string Prn { get; set; }

    [Column("Seat No.")]
    public string SeatNo { get; set; }

    [Column("Student Name")]
    public string StudentName { get; set; }

    [Column("Programme ID")]
    public int? ProgrammeId { get; set; }

    [Column("Programme Name")]
    public string ProgrammeName { get; set; }

    [Column("PartID")]
    public int? PartId { get; set; }

    [Column("Part Name")]
    public string PartName { get; set; }

    [Column("Subject Id")]
    public int? SubjectId { get; set; }

    [Column("Subject Name")]
    public string SubjectName { get; set; }

    [Column("Nature of Unfairmeans")]
    public string NatureOfUnfairmeans { get; set; }

    [Column("Description")]
    public string Description { get; set; }

    [Column("Instance")]
    public int? Instance { get; set; }

    [Column("Session")]
    public string Session { get; set; }

    [Column("Debar ID")]
    public int? DebarId { get; set; }

    [Column("Gender")]
    public string Gender { get; set; }

    [Column("Mail")]
    public string Mail { get; set; }

    [Column("Mobile")]
    public string Mobile { get; set; }

    [Column("Meeting Date")]
    public DateTime? MeetingDate { get; set; }

    [Column("Meeting Mode")]
    public string MeetingMode { get; set; }
}
