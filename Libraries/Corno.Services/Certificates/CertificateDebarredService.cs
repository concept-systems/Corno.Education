using System;
using System.Collections.Generic;
using System.Linq;
using Corno.Data.Corno.Certificates;
using Corno.Data.Core;
using Corno.Services.Certificates.Interfaces;
using Corno.Services.Core.Interfaces;

namespace Corno.Services.Certificates;

public interface ICertificateDebarredService
{
    void UpsertFromCertificateSave(Certificate certificate, IEnumerable<CertificateSubjectDetail> details, string mobile, string email);
    void MarkLinkSent(int certificateId);
    void MarkPaymentSuccess(Certificate certificate);
}

public class CertificateDebarredService : ICertificateDebarredService
{
    private readonly ICoreService _coreService;

    public CertificateDebarredService(ICoreService coreService)
    {
        _coreService = coreService;
    }

    public void UpsertFromCertificateSave(Certificate certificate, IEnumerable<CertificateSubjectDetail> details, string mobile, string email)
    {
        if (certificate == null || certificate.CertificateTypeId != 7)
            return;

        var detailList = details?.ToList() ?? new List<CertificateSubjectDetail>();
        var row = FindOrCreate(certificate);
        ApplyCommonFields(row, certificate);
        row.Num_FK_COPRT_NO = ResolveCoursePart(detailList);
        row.Description = BuildDescription(detailList);
        row.Meeting_Date = certificate.MeetingDate;
        row.Punishment = certificate.Punishment;
        row.Meeting_Type = certificate.MeetingType;
        row.Num_MOBILE = Truncate(mobile, 20);
        row.Chr_Student_Email = Truncate(email, 100);
        row.Checked_and_Verified_by = Truncate(certificate.CheckedAndVerifiedBy, 200);
        row.Fine_Amount = certificate.FeeAmount;
        row.Dtm_DTE_UP = DateTime.Now;

        Persist(row);
    }

    public void MarkLinkSent(int certificateId)
    {
        var row = _coreService.Tbl_STUDENT_DEBARRED_Repository
            .FirstOrDefault(d => d.CertificateId == certificateId, d => d);
        if (row == null)
            return;

        row.Link_sent_date = DateTime.Now;
        row.Dtm_DTE_UP = DateTime.Now;
        _coreService.Tbl_STUDENT_DEBARRED_Repository.Update(row);
        _coreService.Save();
    }

    public void MarkPaymentSuccess(Certificate certificate)
    {
        if (certificate == null || certificate.CertificateTypeId != 7)
            return;

        var row = FindOrCreate(certificate);
        ApplyCommonFields(row, certificate);
        row.Transaction_ID = Truncate(certificate.TransactionId, 50);
        row.Transaction_Date = certificate.PaymentDate ?? DateTime.Now;
        row.Transaction_Amount = certificate.PaidAmount;
        row.Fine_Amount = certificate.PaidAmount ?? certificate.FeeAmount;
        row.Dtm_DTE_UP = DateTime.Now;

        Persist(row);
    }

    private void Persist(Tbl_STUDENT_DEBARRED row)
    {
        if (row.Id <= 0)
        {
            row.Dtm_DTE_CR = DateTime.Now;
            _coreService.Tbl_STUDENT_DEBARRED_Repository.Add(row);
        }
        else
        {
            _coreService.Tbl_STUDENT_DEBARRED_Repository.Update(row);
        }

        _coreService.Save();
    }

    private static void ApplyCommonFields(Tbl_STUDENT_DEBARRED row, Certificate certificate)
    {
        row.Chr_FK_PRN_NO = Truncate(certificate.PrnNo, 10);
        row.Num_FK_INST_NO = ToSmallInt(certificate.InstanceId);
        row.CertificateId = certificate.Id;
        row.Num_PK_CO_CD = certificate.CourseId;
        row.Num_PK_FA_CD = certificate.FacultyId;
        row.Num_PK_COLLEGE_CD = certificate.CollegeId;
        row.Num_PK_DistCenter_ID = certificate.CentreId;
        row.Num_PK_BR_CD = certificate.BranchId;
    }

    private Tbl_STUDENT_DEBARRED FindOrCreate(Certificate certificate)
    {
        // Prefer CertificateId so we never overwrite legacy debar rows that share PRN/instance.
        var existing = _coreService.Tbl_STUDENT_DEBARRED_Repository
            .FirstOrDefault(d => d.CertificateId == certificate.Id, d => d);
        return existing ?? new Tbl_STUDENT_DEBARRED();
    }

    private static short? ResolveCoursePart(IEnumerable<CertificateSubjectDetail> details)
    {
        var coursePartId = details?
            .Where(d => d.IsSelected != false && d.CoursePartId.HasValue)
            .Select(d => d.CoursePartId.Value)
            .FirstOrDefault();
        return ToSmallInt(coursePartId);
    }

    private static short? ToSmallInt(int? value)
    {
        if (!value.HasValue || value.Value <= 0 || value.Value > short.MaxValue)
            return null;
        return (short)value.Value;
    }

    private static string BuildDescription(IEnumerable<CertificateSubjectDetail> details)
    {
        if (details == null)
            return null;

        var parts = details
            .Where(d => d.IsSelected != false)
            .Select(d =>
            {
                var text = string.IsNullOrWhiteSpace(d.Description) ? d.CopyAttempted : d.Description;
                return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
            })
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .ToList();

        return parts.Count == 0 ? null : Truncate(string.Join("; ", parts), 1000);
    }

    private static string Truncate(string value, int maxLength)
    {
        if (string.IsNullOrEmpty(value) || value.Length <= maxLength)
            return value;
        return value.Substring(0, maxLength);
    }
}
