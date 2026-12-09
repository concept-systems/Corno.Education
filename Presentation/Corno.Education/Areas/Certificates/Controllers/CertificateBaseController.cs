using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.Mvc;
using Corno.Data.Corno.Certificates;
using Corno.Education.Areas.Certificates.Config;
using Corno.Education.Areas.Certificates.Dtos;
using Corno.Education.Areas.Certificates.Reports;
using Corno.Education.Controllers;
using Corno.Globals;
using Corno.Globals.Constants;
using Corno.Logger;
using Corno.Services.Bootstrapper;
using Corno.Services.Certificates;
using Corno.Services.Certificates.Interfaces;
using Corno.Services.Certificates.Models;
using Telerik.Reporting;

namespace Corno.Education.Areas.Certificates.Controllers;

[Authorize]
public abstract class CertificateBaseController : CornoController
{
    protected CertificateBaseController(
        ICertificateService certificateService,
        ICertificateLookupService lookupService,
        ICertificateSmsService smsService,
        ICertificateReportService reportService,
        CertificateType certificateType)
    {
        _certificateService = certificateService;
        _lookupService = lookupService;
        _smsService = smsService;
        _reportService = reportService;
        CertificateType = certificateType;
        ViewPath = "~/Areas/Certificates/Views/Shared/_CertificateCreate.cshtml";
    }

    protected readonly ICertificateService _certificateService;
    protected readonly ICertificateLookupService _lookupService;
    protected readonly ICertificateSmsService _smsService;
    protected readonly ICertificateReportService _reportService;
    protected readonly CertificateType CertificateType;
    protected readonly string ViewPath;

    protected abstract string GetControllerName();
    protected virtual string GetProductInfo() => CertificateTypeHelper.GetDisplayName(CertificateType);

    public virtual ActionResult Create(int? id)
    {
        if (id.HasValue)
        {
            var certificate = _certificateService.GetById(id.Value);
            if (certificate != null)
                return View(ViewPath, MapToForm(certificate));
        }

        return View(ViewPath, new CertificateFormDto { CertificateTypeId = (int)CertificateType });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public virtual ActionResult Create(CertificateFormDto model, string submitType, string reportType)
    {
        try
        {
            switch (submitType)
            {
                case "Search":
                    if (string.IsNullOrWhiteSpace(model.PrnNo))
                        throw new Exception("Enter PRN or Seat No.");
                    model.PrnNo = _lookupService.ResolvePrn(model.PrnNo);
                    var existingOnSearch = FindExistingForCurrentContext(model.PrnNo);
                    if (existingOnSearch != null)
                        return RedirectToAction("Create", new { id = existingOnSearch.Id });
                    var student = _lookupService.GetStudentByPrn(model.PrnNo);
                    ApplyStudent(model, student);
                    ApplyTypeSpecificData(model);
                    ModelState.Clear();
                    return View(ViewPath, model);
                case "Save":
                    SaveCertificate(model);
                    TempData[ModelConstants.Success] = "Certificate saved successfully.";
                    return RedirectToAction("Create", new { id = model.Id });
                case "SendLink":
                    SaveCertificate(model);
                    var smsInfo = SendPaymentLink(model.Id ?? 0);
                    TempData[ModelConstants.Success] = smsInfo;
                    return RedirectToAction("Create", new { id = model.Id });
                case "Report":
                    return ShowReport(model, reportType);
            }

            return View(ViewPath, model);
        }
        catch (Exception ex)
        {
            HandleControllerException(ex);
            ModelState.AddModelError(string.Empty, GetDeepestMessage(ex));
            return View(ViewPath, model);
        }
    }

    private static string GetDeepestMessage(Exception ex)
    {
        while (ex?.InnerException != null)
            ex = ex.InnerException;
        return ex?.Message ?? "An unexpected error occurred.";
    }

    [HttpGet]
    public JsonResult GetStudentDetails(string prn)
    {
        try
        {
            prn = _lookupService.ResolvePrn(prn);
            var existing = FindExistingForCurrentContext(prn);
            if (existing != null)
            {
                return Json(new
                {
                    success = true,
                    existing = true,
                    certificateId = existing.Id,
                    redirectUrl = Url.Action("Create", GetControllerName(), new { area = "Certificates", id = existing.Id })
                }, JsonRequestBehavior.AllowGet);
            }

            var model = new CertificateFormDto
            {
                PrnNo = prn,
                CertificateTypeId = (int)CertificateType,
                InstanceId = (int?)HttpContext.Session[ModelConstants.InstanceId]
            };
            var student = _lookupService.GetStudentByPrn(model.PrnNo);
            ApplyStudent(model, student);
            ApplyTypeSpecificData(model);

            return Json(new
            {
                success = true,
                existing = false,
                student,
                subjectRows = model.SubjectRows,
                semesterRows = model.SemesterRows,
                cgpa = model.Cgpa,
                proportionalPercentage = model.ProportionalPercentage,
                feeAmount = model.FeeAmount,
                remark = model.Remark
            }, JsonRequestBehavior.AllowGet);
        }
        catch (Exception ex)
        {
            return Json(new { success = false, message = ex.Message }, JsonRequestBehavior.AllowGet);
        }
    }

    protected Certificate FindExistingForCurrentContext(string prn)
    {
        if (string.IsNullOrWhiteSpace(prn))
            return null;

        var instanceId = (int?)HttpContext.Session[ModelConstants.InstanceId];
        return _certificateService.GetByPrnInstance(prn.Trim(), (int)CertificateType, instanceId);
    }

    protected virtual void ApplyTypeSpecificData(CertificateFormDto model)
    {
        model.FeeAmount = _certificateService.ResolveFeeAmount((int)CertificateType);

        switch (CertificateType)
        {
            case CertificateType.Backlog:
                model.SubjectRows = _lookupService.GetBacklogSubjects(model.PrnNo)
                    .Select(r => new CertificateSubjectRowDto
                    {
                        SerialNo = r.SerialNo,
                        CoursePartId = r.CoursePartId,
                        CoursePartName = r.CoursePartName,
                        SubjectId = r.SubjectId,
                        SubjectCode = r.SubjectCode,
                        SubjectName = r.SubjectName,
                        SessionName = r.SessionName,
                        MarksObtained = r.MarksObtained,
                        Remark = r.Remark,
                        IsSelected = r.IsSelected
                    }).ToList();
                break;
            case CertificateType.Conversion:
                model.SemesterRows = _lookupService.GetConversionSemesters(model.PrnNo)
                    .Select(r => new CertificateSemesterRowDto
                    {
                        SerialNo = r.SerialNo,
                        CoursePartId = r.CoursePartId,
                        CoursePartName = r.CoursePartName,
                        Sgpa = r.Sgpa,
                        ProportionalPercent = r.ProportionalPercent,
                        IsSelected = r.IsSelected
                    }).ToList();
                model.Cgpa = _lookupService.GetCgpa(model.PrnNo);
                model.ProportionalPercentage = model.Cgpa.HasValue ? (model.Cgpa.Value - 0.5) * 10 : null;
                break;
            case CertificateType.FirstAttempt:
                model.Remark = "This is to certify that the student has passed all subjects in first attempt.";
                break;
            case CertificateType.Malpractices:
                var instanceId = (int)(HttpContext.Session[ModelConstants.InstanceId] ?? 0);
                model.SubjectRows = _lookupService.GetMalpracticeSubjects(model.PrnNo, instanceId)
                    .Select(r => new CertificateSubjectRowDto
                    {
                        SerialNo = r.SerialNo,
                        CoursePartId = r.CoursePartId,
                        CoursePartName = r.CoursePartName,
                        SubjectId = r.SubjectId,
                        SubjectCode = r.SubjectCode,
                        SubjectName = r.SubjectName,
                        CopyAttempted = r.CopyAttempted,
                        Description = r.Description,
                        IsSelected = r.IsSelected
                    }).ToList();
                break;
        }
    }

    protected void SaveCertificate(CertificateFormDto model)
    {
        if (string.IsNullOrWhiteSpace(model.PrnNo))
            throw new Exception("PRN or Seat No is required.");

        model.PrnNo = _lookupService.ResolvePrn(model.PrnNo);
        model.CertificateTypeId = (int)CertificateType;
        model.InstanceId = model.InstanceId ?? (int?)HttpContext.Session[ModelConstants.InstanceId];
        model.FeeAmount = _certificateService.ResolveFeeAmount(model.CertificateTypeId);
        EnsureDetailRows(model);

        var certificate = MapToEntity(model);
        var details = MapDetails(model).ToList();
        _certificateService.SaveCertificate(certificate, details);
        model.Id = certificate.Id;

        if (CertificateType == CertificateType.Malpractices)
        {
            Bootstrapper.Get<ICertificateDebarredService>()
                .UpsertFromCertificateSave(certificate, details, model.StudentMobile, model.StudentEmail);
        }
    }

    protected void EnsureDetailRows(CertificateFormDto model)
    {
        switch (CertificateType)
        {
            case CertificateType.Backlog:
            case CertificateType.Malpractices:
                if (model.SubjectRows == null || !model.SubjectRows.Any())
                    ApplyTypeSpecificData(model);
                break;
            case CertificateType.Conversion:
                if (model.SemesterRows == null || !model.SemesterRows.Any())
                    ApplyTypeSpecificData(model);
                break;
        }
    }

    protected string SendPaymentLink(int certificateId)
    {
        var certificate = _certificateService.GetById(certificateId);
        if (certificate == null)
            throw new Exception("Certificate not found.");
        if (certificate.IsPaid)
            throw new Exception("Certificate is already paid.");

        var student = _lookupService.GetStudentByPrn(certificate.PrnNo);
        if (string.IsNullOrWhiteSpace(student?.StudentMobile))
            throw new Exception("Student mobile number not found. Cannot send payment link SMS.");

        var successUrl = Url.Action("OnPaymentSuccess", "StudentCertificate", new { area = "Certificates" }, Request?.Url?.Scheme);
        var failureUrl = Url.Action("OnPaymentFailure", "StudentCertificate", new { area = "Certificates" }, Request?.Url?.Scheme);

        // Create EaseBuzz payment link and store it on the certificate.
        var paymentUrl = _certificateService.CreatePaymentLink(certificate, successUrl, failureUrl, GetProductInfo());
        if (string.IsNullOrWhiteSpace(paymentUrl))
            throw new Exception("Payment gateway did not return a payment link.");

        // SMS the EaseBuzz URL (absolute HTTPS). Localhost StartPayment links are not reachable on student phones.
        var smsResponse = _smsService.SendCertificateLinkSms(
            student.StudentMobile,
            certificate.PrnNo,
            GetProductInfo(),
            certificate.FeeAmount ?? 0,
            paymentUrl);

        _certificateService.MarkLinkSent(certificateId, $"{smsResponse} | Mobile:{student.StudentMobile}");

        if (CertificateType == CertificateType.Malpractices)
            Bootstrapper.Get<ICertificateDebarredService>().MarkLinkSent(certificateId);

        var mobile = new string((student.StudentMobile ?? string.Empty).Where(char.IsDigit).ToArray());
        if (mobile.Length >= 10)
            mobile = mobile.Substring(mobile.Length - 10);
        return $"Payment link SMS sent to {mobile}. Gateway ref: {smsResponse}";
    }

    protected ActionResult ShowReport(CertificateFormDto model, string reportType = null)
    {
        if (!model.Id.HasValue || model.Id <= 0)
            throw new Exception("Save certificate before generating report.");

        var report = CreateReport(model.Id.Value, reportType);
        if (report == null)
            throw new Exception("Report could not be generated.");

        Session[ModelConstants.Report] = report;
        return RedirectToAction("Details", "Report", new
        {
            area = "Reports",
            reportName = ResolveReportName(reportType),
            description = GetProductInfo()
        });
    }

    protected virtual Report CreateReport(int certificateId, string reportType = null)
    {
        var variant = ResolveReportVariant(reportType);
        var reportModel = _reportService.GetReportModel(certificateId, variant);

        switch (CertificateType)
        {
            case CertificateType.Verification:
                return new VerificationCertificateRpt(reportModel);
            case CertificateType.Provisional:
                return new ProvisionalCertificateRpt(reportModel);
            case CertificateType.Language:
                return new LanguageCertificateRpt(reportModel);
            case CertificateType.Backlog:
                return new BacklogCertificateRpt(reportModel);
            case CertificateType.Conversion:
                return new ConversionCertificateRpt(reportModel);
            case CertificateType.FirstAttempt:
                return new FirstAttemptCertificateRpt(reportModel);
            case CertificateType.Malpractices:
                return CreateMalpracticeReport(reportModel, variant);
            default:
                return new CertificateDocumentRpt(reportModel);
        }
    }

    protected virtual Report CreateMalpracticeReport(CertificateReportModel reportModel, CertificateReportVariant variant)
    {
        switch (variant)
        {
            case CertificateReportVariant.MalpracticeCollegeLetter:
                return new MalpracticeCollegeLetterRpt(reportModel);
            case CertificateReportVariant.MalpracticeMeetingMinutes:
                return new MalpracticeMeetingMinutesRpt(reportModel);
            case CertificateReportVariant.MalpracticePunishmentOrder:
                return new MalpracticePunishmentOrderRpt(reportModel);
            case CertificateReportVariant.MalpracticeSubjectDetail:
                return new MalpracticeSubjectDetailRpt(reportModel);
            case CertificateReportVariant.MalpracticeCommitteeReport:
                return new MalpracticeCommitteeReportRpt(reportModel);
            case CertificateReportVariant.MalpracticePaymentReceipt:
                return new MalpracticePaymentReceiptRpt(reportModel);
            default:
                return new MalpracticeNoticeRpt(reportModel);
        }
    }

    protected virtual CertificateReportVariant ResolveReportVariant(string reportType)
    {
        if (CertificateType != CertificateType.Malpractices)
            return CertificateReportVariant.Standard;

        switch (reportType)
        {
            case ReportName.MalpracticeCollegeLetterRpt:
                return CertificateReportVariant.MalpracticeCollegeLetter;
            case ReportName.MalpracticeMeetingMinutesRpt:
                return CertificateReportVariant.MalpracticeMeetingMinutes;
            case ReportName.MalpracticePunishmentOrderRpt:
                return CertificateReportVariant.MalpracticePunishmentOrder;
            case ReportName.MalpracticeSubjectDetailRpt:
                return CertificateReportVariant.MalpracticeSubjectDetail;
            case ReportName.MalpracticeCommitteeReportRpt:
                return CertificateReportVariant.MalpracticeCommitteeReport;
            case ReportName.MalpracticePaymentReceiptRpt:
                return CertificateReportVariant.MalpracticePaymentReceipt;
            default:
                return CertificateReportVariant.MalpracticeNotice;
        }
    }

    protected virtual string ResolveReportName(string reportType)
    {
        if (CertificateType == CertificateType.Malpractices && !string.IsNullOrWhiteSpace(reportType))
            return reportType;

        switch (CertificateType)
        {
            case CertificateType.Verification:
                return ReportName.VerificationCertificateRpt;
            case CertificateType.Provisional:
                return ReportName.ProvisionalCertificateRpt;
            case CertificateType.Language:
                return ReportName.LanguageCertificateRpt;
            case CertificateType.Backlog:
                return ReportName.BacklogCertificateRpt;
            case CertificateType.Conversion:
                return ReportName.ConversionCertificateRpt;
            case CertificateType.FirstAttempt:
                return ReportName.FirstAttemptCertificateRpt;
            case CertificateType.Malpractices:
                return ReportName.MalpracticeNoticeRpt;
            default:
                return ReportName.Certificate;
        }
    }

    protected static void ApplyStudent(CertificateFormDto model, CertificateStudentDto student)
    {
        model.PrnNo = student.PrnNo;
        model.StudentName = student.StudentName;
        model.Gender = student.Gender;
        model.CollegeId = student.CollegeId;
        model.CollegeName = student.CollegeName;
        model.CentreId = student.CentreId;
        model.CourseId = student.CourseId;
        model.CourseName = student.CourseName;
        model.BranchId = student.BranchId;
        model.BranchName = student.BranchName;
        model.FacultyId = student.FacultyId;
        model.StudentMobile = student.StudentMobile;
        model.StudentEmail = student.StudentEmail;
        model.Photo = student.Photo;
        model.CoursePartName = student.CoursePartName;
        model.AdmissionYear = student.AdmissionYear;
        model.Cgpa = student.Cgpa;
        model.ProportionalPercentage = student.ProportionalPercentage;
    }

    protected Certificate MapToEntity(CertificateFormDto model)
    {
        var entity = model.Id > 0 ? _certificateService.GetById(model.Id) ?? new Certificate() : new Certificate();
        entity.CertificateTypeId = model.CertificateTypeId;
        entity.OutwardNo = model.OutwardNo;
        entity.InstanceId = model.InstanceId;
        entity.PrnNo = model.PrnNo;
        entity.CollegeId = model.CollegeId;
        entity.CentreId = model.CentreId;
        entity.CourseId = model.CourseId;
        entity.BranchId = model.BranchId;
        entity.FacultyId = model.FacultyId;
        entity.YearOfPassing = model.YearOfPassing;
        entity.PassingSession = model.PassingSession;
        entity.ProgrammeDuration = model.ProgrammeDuration;
        entity.ModeOfStudy = model.ModeOfStudy;
        entity.GradeClass = model.GradeClass;
        entity.Cgpa = model.Cgpa;
        entity.ProportionalPercentage = model.ProportionalPercentage;
        entity.Remark = model.Remark;
        entity.ReceiverName = model.ReceiverName;
        entity.Designation = model.Designation;
        entity.CompanyName = model.CompanyName;
        entity.Address1 = model.Address1;
        entity.City = model.City;
        entity.PinCode = model.PinCode;
        entity.LetterReferenceNo = model.LetterReferenceNo;
        entity.AwardOfDegree = model.AwardOfDegree;
        entity.CheckedAndVerifiedBy = model.CheckedAndVerifiedBy;
        entity.MeetingDate = model.MeetingDate;
        entity.Punishment = model.Punishment;
        entity.MeetingType = model.MeetingType;
        entity.FeeAmount = model.FeeAmount;
        return entity;
    }

    protected IEnumerable<CertificateSubjectDetail> MapDetails(CertificateFormDto model)
    {
        var details = new List<CertificateSubjectDetail>();

        if (model.SubjectRows != null)
        {
            foreach (var row in model.SubjectRows.Where(r => r.IsSelected))
            {
                details.Add(new CertificateSubjectDetail
                {
                    SerialNo = row.SerialNo,
                    CoursePartId = row.CoursePartId,
                    SubjectId = row.SubjectId,
                    MarksObtained = row.MarksObtained,
                    Remark = row.Remark,
                    CopyAttempted = string.IsNullOrWhiteSpace(row.CopyAttempted) ? "Yes" : row.CopyAttempted,
                    Description = row.Description,
                    IsSelected = true
                });
            }
        }

        if (model.SemesterRows != null)
        {
            foreach (var row in model.SemesterRows.Where(r => r.IsSelected))
            {
                details.Add(new CertificateSubjectDetail
                {
                    SerialNo = row.SerialNo,
                    CoursePartId = row.CoursePartId,
                    Sgpa = row.Sgpa,
                    ProportionalPercent = row.ProportionalPercent,
                    IsSelected = row.IsSelected
                });
            }
        }

        return details;
    }

    protected CertificateFormDto MapToForm(Certificate certificate)
    {
        CertificateStudentDto student = null;
        try
        {
            student = _lookupService.GetStudentByPrn(certificate.PrnNo);
        }
        catch
        {
            // Display can continue with certificate ids only.
        }

        var model = new CertificateFormDto
        {
            Id = certificate.Id,
            CertificateTypeId = certificate.CertificateTypeId,
            OutwardNo = certificate.OutwardNo,
            InstanceId = certificate.InstanceId,
            PrnNo = certificate.PrnNo,
            StudentName = student?.StudentName,
            Gender = student?.Gender,
            CollegeId = certificate.CollegeId,
            CollegeName = student?.CollegeName,
            CentreId = certificate.CentreId,
            CourseId = certificate.CourseId,
            CourseName = student?.CourseName,
            BranchId = certificate.BranchId,
            BranchName = student?.BranchName,
            FacultyId = certificate.FacultyId ?? student?.FacultyId,
            StudentMobile = student?.StudentMobile,
            StudentEmail = student?.StudentEmail,
            Photo = student?.Photo,
            CoursePartName = student?.CoursePartName,
            AdmissionYear = student?.AdmissionYear,
            YearOfPassing = certificate.YearOfPassing,
            PassingSession = certificate.PassingSession,
            ProgrammeDuration = certificate.ProgrammeDuration,
            ModeOfStudy = certificate.ModeOfStudy,
            GradeClass = certificate.GradeClass,
            Cgpa = certificate.Cgpa,
            ProportionalPercentage = certificate.ProportionalPercentage,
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
            PaymentStatus = certificate.PaymentStatus,
            IsPaid = certificate.IsPaid,
            TransactionId = certificate.TransactionId,
            TransactionDate = certificate.PaymentDate
        };

        var details = _certificateService.GetSubjectDetails(certificate.Id ?? 0);
        if (certificate.CertificateTypeId == (int)CertificateType.Conversion)
        {
            if (details.Any())
            {
                model.SemesterRows = details.Select(d =>
                {
                    var part = d.CoursePartId.HasValue
                        ? _lookupService.GetConversionSemesters(certificate.PrnNo)
                            .FirstOrDefault(s => s.CoursePartId == d.CoursePartId)
                        : null;
                    return new CertificateSemesterRowDto
                    {
                        SerialNo = d.SerialNo ?? 0,
                        CoursePartId = d.CoursePartId,
                        CoursePartName = part?.CoursePartName,
                        Sgpa = d.Sgpa,
                        ProportionalPercent = d.ProportionalPercent,
                        IsSelected = d.IsSelected ?? true
                    };
                }).ToList();
            }
            else
            {
                model.PrnNo = certificate.PrnNo;
                ApplyTypeSpecificData(model);
            }
        }
        else if (certificate.CertificateTypeId == (int)CertificateType.Backlog
                 || certificate.CertificateTypeId == (int)CertificateType.Malpractices)
        {
            // Always load live subjects so the grid is populated; merge saved selection/edits.
            model.PrnNo = certificate.PrnNo;
            model.InstanceId = certificate.InstanceId;
            ApplyTypeSpecificData(model);

            if (details.Any() && model.SubjectRows != null)
            {
                foreach (var row in model.SubjectRows)
                {
                    var saved = details.FirstOrDefault(d => d.SubjectId == row.SubjectId
                                                            && (!row.CoursePartId.HasValue || d.CoursePartId == row.CoursePartId));
                    if (saved == null)
                        continue;

                    row.IsSelected = saved.IsSelected == true
                                     || string.Equals(saved.CopyAttempted, "Yes", StringComparison.OrdinalIgnoreCase)
                                     || string.Equals(saved.CopyAttempted, "Y", StringComparison.OrdinalIgnoreCase)
                                     || string.Equals(saved.CopyAttempted, "true", StringComparison.OrdinalIgnoreCase);
                    row.CopyAttempted = saved.CopyAttempted;
                    row.Description = saved.Description;
                    row.MarksObtained = saved.MarksObtained ?? row.MarksObtained;
                    row.Remark = saved.Remark ?? row.Remark;
                }
            }
        }
        else if (details.Any())
        {
            model.SubjectRows = details.Select(d => new CertificateSubjectRowDto
            {
                SerialNo = d.SerialNo ?? 0,
                CoursePartId = d.CoursePartId,
                SubjectId = d.SubjectId,
                SubjectCode = d.SubjectId?.ToString(),
                SubjectName = d.SubjectId.HasValue ? $"Subject {d.SubjectId}" : null,
                MarksObtained = d.MarksObtained,
                Remark = d.Remark,
                CopyAttempted = d.CopyAttempted,
                Description = d.Description,
                IsSelected = d.IsSelected ?? true
            }).ToList();
        }

        return model;
    }
}
