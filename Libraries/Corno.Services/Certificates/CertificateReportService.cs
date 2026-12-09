using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Corno.Data.Corno.Certificates;
using Corno.Globals.Constants;
using Corno.Services.Certificates.Interfaces;
using Corno.Services.Certificates.Models;

namespace Corno.Services.Certificates;

public class CertificateReportService : ICertificateReportService
{
    private readonly ICertificateService _certificateService;
    private readonly ICertificateLookupService _lookupService;

    public CertificateReportService(ICertificateService certificateService, ICertificateLookupService lookupService)
    {
        _certificateService = certificateService;
        _lookupService = lookupService;
    }

    public CertificateReportModel GetReportModel(int certificateId, CertificateReportVariant variant = CertificateReportVariant.Standard)
    {
        var certificate = _certificateService.GetById(certificateId);
        if (certificate == null)
            throw new Exception("Certificate not found.");

        CertificateStudentDto student = null;
        try
        {
            student = _lookupService.GetStudentByPrn(certificate.PrnNo);
        }
        catch
        {
            // Report can still render when PRN lookup fails.
        }

        var details = _certificateService.GetSubjectDetails(certificateId);
        var detailRows = BuildDetailRows(certificate, details);
        var typeName = GetCertificateTypeName(certificate.CertificateTypeId);
        var studentName = student?.StudentName ?? certificate.PrnNo;

        return new CertificateReportModel
        {
            CertificateTypeName = typeName,
            ReportTitle = ResolveReportTitle(certificate.CertificateTypeId, variant, typeName),
            OutwardNo = certificate.OutwardNo,
            PrnNo = certificate.PrnNo,
            StudentName = studentName,
            Gender = student?.Gender,
            CollegeName = student?.CollegeName,
            CourseName = student?.CourseName,
            BranchName = student?.BranchName,
            AdmissionYear = student?.AdmissionYear,
            YearOfPassing = certificate.YearOfPassing,
            PassingSession = certificate.PassingSession,
            ProgrammeDuration = certificate.ProgrammeDuration,
            ModeOfStudy = certificate.ModeOfStudy,
            GradeClass = certificate.GradeClass,
            Cgpa = certificate.Cgpa ?? student?.Cgpa,
            ProportionalPercentage = certificate.ProportionalPercentage ?? student?.ProportionalPercentage,
            Remark = certificate.Remark,
            ReceiverName = certificate.ReceiverName,
            Designation = certificate.Designation,
            CompanyName = certificate.CompanyName,
            Address1 = certificate.Address1,
            City = certificate.City,
            PinCode = certificate.PinCode,
            LetterReferenceNo = certificate.LetterReferenceNo,
            AwardOfDegree = certificate.AwardOfDegree,
            CheckedAndVerifiedBy = certificate.CheckedAndVerifiedBy,
            MeetingDate = certificate.MeetingDate,
            Punishment = certificate.Punishment,
            MeetingType = certificate.MeetingType,
            FeeAmount = certificate.FeeAmount,
            PaidAmount = certificate.PaidAmount,
            PaymentDate = certificate.PaymentDate,
            PaymentStatus = certificate.PaymentStatus,
            DetailRows = detailRows,
            DetailLines = BuildDetailLines(detailRows),
            BodyText = BuildBodyText(certificate, variant, typeName, studentName, detailRows)
        };
    }

    private static string GetCertificateTypeName(int certificateTypeId)
    {
        switch (certificateTypeId)
        {
            case 1: return "Verification Certificate";
            case 2: return "Provisional Certificate";
            case 3: return "Language Certificate";
            case 4: return "Backlog Certificate";
            case 5: return "Conversion Certificate";
            case 6: return "First Attempt Certificate";
            case 7: return "Malpractices Certificate";
            default: return "Certificate";
        }
    }

    private static string ResolveReportTitle(int certificateTypeId, CertificateReportVariant variant, string typeName)
    {
        switch (variant)
        {
            case CertificateReportVariant.MalpracticeNotice:
                return "Notice to Student - Malpractice";
            case CertificateReportVariant.MalpracticeCollegeLetter:
                return "Letter to College - Malpractice";
            case CertificateReportVariant.MalpracticeMeetingMinutes:
                return "Malpractice Meeting Minutes";
            case CertificateReportVariant.MalpracticePunishmentOrder:
                return "Malpractice Punishment Order";
            case CertificateReportVariant.MalpracticeSubjectDetail:
                return "Malpractice Subject Details";
            case CertificateReportVariant.MalpracticeCommitteeReport:
                return "Malpractice Committee Report";
            case CertificateReportVariant.MalpracticePaymentReceipt:
                return "Malpractice Payment Receipt";
            default:
                return typeName;
        }
    }

    private static string BuildBodyText(
        Certificate certificate,
        CertificateReportVariant variant,
        string typeName,
        string studentName,
        IList<CertificateReportDetailLine> detailRows)
    {
        if (certificate.CertificateTypeId == 7)
            return BuildMalpracticeBody(certificate, variant, studentName, detailRows);

        switch (certificate.CertificateTypeId)
        {
            case 1:
                return $"This is to certify that the academic records of {studentName} (PRN: {certificate.PrnNo}) have been verified as requested by {certificate.ReceiverName}, {certificate.Designation}, {certificate.CompanyName}, {certificate.Address1}, {certificate.City} - {certificate.PinCode}. Reference No.: {certificate.LetterReferenceNo}. Verified by: {certificate.CheckedAndVerifiedBy}.";
            case 2:
                return $"This is to certify that {studentName} (PRN: {certificate.PrnNo}) is provisionally awarded {certificate.AwardOfDegree}.";
            case 3:
                return $"This is to certify that {studentName} (PRN: {certificate.PrnNo}) has fulfilled the language certificate requirements of the University.";
            case 4:
                return $"This is to certify that {studentName} (PRN: {certificate.PrnNo}) has the following backlog subject(s) as detailed below.";
            case 5:
                return $"This is to certify that {studentName} (PRN: {certificate.PrnNo}) has CGPA {(certificate.Cgpa.HasValue ? certificate.Cgpa.Value.ToString("0.00") : "-")} and proportional percentage {(certificate.ProportionalPercentage.HasValue ? certificate.ProportionalPercentage.Value.ToString("0.00") : "-")}%. Semester-wise details are listed below.";
            case 6:
                return string.IsNullOrWhiteSpace(certificate.Remark)
                    ? $"This is to certify that {studentName} (PRN: {certificate.PrnNo}) has passed all subjects in the first attempt."
                    : certificate.Remark;
            default:
                return certificate.Remark ?? typeName;
        }
    }

    private static string BuildMalpracticeBody(
        Certificate certificate,
        CertificateReportVariant variant,
        string studentName,
        IList<CertificateReportDetailLine> detailRows)
    {
        var subjectSummary = string.Join(", ",
            detailRows.Select(d => d.Column1).Where(s => !string.IsNullOrWhiteSpace(s)));
        var meetingDate = certificate.MeetingDate?.ToString("dd/MM/yyyy") ?? "-";

        switch (variant)
        {
            case CertificateReportVariant.MalpracticeNotice:
                return $"You are hereby informed that a case of malpractice involving subject(s) {subjectSummary} has been recorded against you (PRN: {certificate.PrnNo}). Meeting held on {meetingDate}. Punishment: {certificate.Punishment}.";
            case CertificateReportVariant.MalpracticeCollegeLetter:
                return $"Please note that student {studentName} (PRN: {certificate.PrnNo}) was involved in malpractice in subject(s) {subjectSummary}. Meeting type: {certificate.MeetingType}. Meeting date: {meetingDate}. Punishment awarded: {certificate.Punishment}.";
            case CertificateReportVariant.MalpracticeMeetingMinutes:
                return $"Minutes of {certificate.MeetingType} meeting held on {meetingDate} regarding malpractice case of {studentName} (PRN: {certificate.PrnNo}). Subjects: {subjectSummary}. Decision: {certificate.Punishment}.";
            case CertificateReportVariant.MalpracticePunishmentOrder:
                return $"Punishment order for {studentName} (PRN: {certificate.PrnNo}) after {certificate.MeetingType} on {meetingDate}: {certificate.Punishment}.";
            case CertificateReportVariant.MalpracticeSubjectDetail:
                return $"Subject-wise malpractice details for {studentName} (PRN: {certificate.PrnNo}). See table below.";
            case CertificateReportVariant.MalpracticeCommitteeReport:
                return $"Malpractice committee report for {studentName} (PRN: {certificate.PrnNo}). Meeting date: {meetingDate}. Remarks: {certificate.Remark}.";
            case CertificateReportVariant.MalpracticePaymentReceipt:
                var paidOn = certificate.PaymentDate?.ToString("dd/MM/yyyy") ?? "-";
                return $"Payment receipt for malpractice certificate fee. PRN: {certificate.PrnNo}. Amount paid: Rs. {certificate.PaidAmount ?? certificate.FeeAmount:0.00}. Payment date: {paidOn}. Status: {certificate.PaymentStatus ?? StatusConstants.InProcess}.";
            default:
                return $"Malpractice record for {studentName} (PRN: {certificate.PrnNo}). Meeting date: {meetingDate}. Punishment: {certificate.Punishment}.";
        }
    }

    private static string BuildDetailLines(IList<CertificateReportDetailLine> detailRows)
    {
        if (detailRows == null || detailRows.Count == 0)
            return string.Empty;

        var builder = new StringBuilder();
        foreach (var row in detailRows)
        {
            var parts = new[] { row.Column1, row.Column2, row.Column3, row.Column4, row.Column5 }
                .Where(p => !string.IsNullOrWhiteSpace(p));
            builder.AppendLine($"{row.SerialNo}. {string.Join(" | ", parts)}");
        }

        return builder.ToString().Trim();
    }

    private IList<CertificateReportDetailLine> BuildDetailRows(
        Certificate certificate,
        IList<CertificateSubjectDetail> details)
    {
        if (details == null || details.Count == 0)
            return new List<CertificateReportDetailLine>();

        switch (certificate.CertificateTypeId)
        {
            case 4:
                {
                    var live = SafeBacklog(certificate.PrnNo);
                    return details.Select(d =>
                    {
                        var match = live.FirstOrDefault(s => s.SubjectId == d.SubjectId
                                                             && (!d.CoursePartId.HasValue || s.CoursePartId == d.CoursePartId));
                        return new CertificateReportDetailLine
                        {
                            SerialNo = d.SerialNo ?? 0,
                            Column1 = match?.SubjectName ?? (d.SubjectId.HasValue ? $"Subject {d.SubjectId}" : null),
                            Column2 = match?.SubjectCode,
                            Column3 = match?.SessionName,
                            Column4 = d.MarksObtained,
                            Column5 = d.Remark
                        };
                    }).ToList();
                }
            case 5:
                {
                    var live = SafeSemesters(certificate.PrnNo);
                    return details.Select(d =>
                    {
                        var match = live.FirstOrDefault(s => s.CoursePartId == d.CoursePartId);
                        return new CertificateReportDetailLine
                        {
                            SerialNo = d.SerialNo ?? 0,
                            Column1 = match?.CoursePartName ?? (d.CoursePartId.HasValue ? $"Part {d.CoursePartId}" : null),
                            Column2 = d.Sgpa?.ToString("0.00"),
                            Column3 = d.ProportionalPercent?.ToString("0.00"),
                            Column4 = string.Empty,
                            Column5 = string.Empty
                        };
                    }).ToList();
                }
            case 7:
                {
                    var live = SafeMalpractice(certificate.PrnNo, certificate.InstanceId ?? 0);
                    return details.Select(d =>
                    {
                        var match = live.FirstOrDefault(s => s.SubjectId == d.SubjectId
                                                             && (!d.CoursePartId.HasValue || s.CoursePartId == d.CoursePartId));
                        return new CertificateReportDetailLine
                        {
                            SerialNo = d.SerialNo ?? 0,
                            Column1 = match?.SubjectName ?? (d.SubjectId.HasValue ? $"Subject {d.SubjectId}" : null),
                            Column2 = match?.SubjectCode,
                            Column3 = d.CopyAttempted,
                            Column4 = d.Description,
                            Column5 = string.Empty
                        };
                    }).ToList();
                }
            default:
                return new List<CertificateReportDetailLine>();
        }
    }

    private IList<BacklogSubjectRowDto> SafeBacklog(string prn)
    {
        try { return _lookupService.GetBacklogSubjects(prn); }
        catch { return new List<BacklogSubjectRowDto>(); }
    }

    private IList<SemesterSgpaRowDto> SafeSemesters(string prn)
    {
        try { return _lookupService.GetConversionSemesters(prn); }
        catch { return new List<SemesterSgpaRowDto>(); }
    }

    private IList<MalpracticeSubjectRowDto> SafeMalpractice(string prn, int instanceId)
    {
        try { return _lookupService.GetMalpracticeSubjects(prn, instanceId); }
        catch { return new List<MalpracticeSubjectRowDto>(); }
    }
}
