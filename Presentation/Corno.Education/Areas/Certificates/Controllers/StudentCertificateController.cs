using System;
using System.Web.Mvc;
using Corno.Education.Areas.Certificates.Config;
using Corno.Education.Areas.Certificates.Dtos;
using Corno.Education.Controllers;
using Corno.Globals;
using Corno.Globals.Constants;
using Corno.Logger;
using Corno.Services.Certificates.Interfaces;
using Corno.Services.Payment.Interfaces;

namespace Corno.Education.Areas.Certificates.Controllers;

[Authorize]
public class StudentCertificateController : CornoController
{
    private readonly ICertificateService _certificateService;
    private readonly ICertificateLookupService _lookupService;
    private readonly ICertificateSmsService _smsService;
    private readonly IEaseBuzzService _easeBuzzService;
    private const string CreatePath = "~/Areas/Certificates/Views/StudentCertificate/Create.cshtml";
    private const string PaymentResultPath = "~/Areas/Certificates/Views/StudentCertificate/PaymentResult.cshtml";

    public StudentCertificateController(
        ICertificateService certificateService,
        ICertificateLookupService lookupService,
        ICertificateSmsService smsService,
        IEaseBuzzService easeBuzzService)
    {
        _certificateService = certificateService;
        _lookupService = lookupService;
        _smsService = smsService;
        _easeBuzzService = easeBuzzService;
    }

    public ActionResult Create(int certificateType)
    {
        var session = GetSession();
        if (session == null)
            throw new Exception("Invalid session.");

        var certificate = _certificateService.GetLatest(session.Prn, certificateType);
        if (certificate == null)
            throw new Exception("No certificate application found.");

        if (!_certificateService.IsStudentCertificatePending(session.Prn, certificateType) && certificate.IsPaid)
            return View(PaymentResultPath, BuildResultModel(certificate, true));

        return View(CreatePath, MapToStudentView(certificate, certificateType));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public ActionResult Pay(int certificateId)
    {
        try
        {
            var certificate = _certificateService.GetById(certificateId);
            if (certificate == null)
                throw new Exception("Certificate not found.");
            if (certificate.IsPaid)
                return View(PaymentResultPath, BuildResultModel(certificate, true));

            var successUrl = Url.Action("OnPaymentSuccess", "StudentCertificate", new { area = "Certificates" }, Request?.Url?.Scheme);
            var failureUrl = Url.Action("OnPaymentFailure", "StudentCertificate", new { area = "Certificates" }, Request?.Url?.Scheme);
            var productInfo = CertificateTypeHelper.GetDisplayName((CertificateType)certificate.CertificateTypeId);

            var paymentUrl = _certificateService.CreatePaymentLink(certificate, successUrl, failureUrl, productInfo);
            return Redirect(paymentUrl);
        }
        catch (Exception ex)
        {
            HandleControllerException(ex);
            TempData[ModelConstants.Error] = ex.Message;
            return RedirectToAction("Create", new { certificateType = _certificateService.GetById(certificateId)?.CertificateTypeId ?? 0 });
        }
    }

    [AllowAnonymous]
    public ActionResult StartPayment(int id)
    {
        var certificate = _certificateService.GetById(id);
        if (certificate == null)
            return View(PaymentResultPath, new CertificatePaymentResultDto { Success = false, Message = "Invalid payment link." });

        if (certificate.IsPaid)
            return View(PaymentResultPath, BuildResultModel(certificate, true));

        if (string.IsNullOrEmpty(certificate.PaymentUrl))
        {
            var successUrl = Url.Action("OnPaymentSuccess", "StudentCertificate", new { area = "Certificates" }, Request?.Url?.Scheme);
            var failureUrl = Url.Action("OnPaymentFailure", "StudentCertificate", new { area = "Certificates" }, Request?.Url?.Scheme);
            var productInfo = CertificateTypeHelper.GetDisplayName((CertificateType)certificate.CertificateTypeId);
            var paymentUrl = _certificateService.CreatePaymentLink(certificate, successUrl, failureUrl, productInfo);
            return Redirect(paymentUrl);
        }

        return Redirect(certificate.PaymentUrl);
    }

    [AllowAnonymous]
    public ActionResult OnPaymentSuccess(FormCollection form)
    {
        try
        {
            LogHandler.LogInfo($"Certificate OnPaymentSuccess PRN:{form[EaseBuzzConstants.Udf1]} Txn:{form[EaseBuzzConstants.TransactionId]}");
            _certificateService.RecordPaymentAttempt(form, "Surl", _easeBuzzService);

            var certificateIdStr = form[EaseBuzzConstants.Udf6];
            Corno.Data.Corno.Certificates.Certificate certificate = null;
            if (!string.IsNullOrEmpty(certificateIdStr) && int.TryParse(certificateIdStr, out var certificateId))
                certificate = _certificateService.GetById(certificateId);

            if (certificate?.IsPaid == true)
            {
                try
                {
                    string mobile = null;
                    try { mobile = _lookupService.GetStudentByPrn(certificate.PrnNo)?.StudentMobile; }
                    catch { /* SMS optional when lookup fails */ }

                    _smsService.SendCertificatePaymentSms(
                        mobile,
                        certificate.PrnNo,
                        CertificateTypeHelper.GetDisplayName((CertificateType)certificate.CertificateTypeId),
                        certificate.TransactionId,
                        certificate.PaidAmount ?? certificate.FeeAmount ?? 0);
                }
                catch (Exception smsEx)
                {
                    LogHandler.LogError(smsEx);
                }
            }

            if (certificate != null && User.Identity.IsAuthenticated)
                return RedirectToAction("Create", new { certificateType = certificate.CertificateTypeId });

            return View(PaymentResultPath, BuildResultModel(certificate, true, form[EaseBuzzConstants.TransactionId]));
        }
        catch (Exception ex)
        {
            LogHandler.LogError(ex);
            return View(PaymentResultPath, new CertificatePaymentResultDto { Success = false, Message = ex.Message });
        }
    }

    [AllowAnonymous]
    public ActionResult OnPaymentFailure(FormCollection form)
    {
        try
        {
            LogHandler.LogInfo($"Certificate OnPaymentFailure PRN:{form[EaseBuzzConstants.Udf1]} Txn:{form[EaseBuzzConstants.TransactionId]}");
            _certificateService.RecordPaymentAttempt(form, "Furl", _easeBuzzService);
        }
        catch (Exception ex)
        {
            LogHandler.LogError(ex);
        }

        return View(PaymentResultPath, new CertificatePaymentResultDto
        {
            Success = false,
            Message = "Payment failed. Please try again or contact the exam office.",
            TransactionId = form[EaseBuzzConstants.TransactionId]
        });
    }

    [AllowAnonymous]
    public ActionResult OnWebHook(FormCollection form)
    {
        try
        {
            if (form["status"] != StatusConstants.Success)
                return Content("ignored");

            _certificateService.RecordPaymentAttempt(form, "WebHook", _easeBuzzService);
            return Content("ok");
        }
        catch (Exception ex)
        {
            LogHandler.LogError(ex);
            return Content("error");
        }
    }

    private CertificateFormDto MapToStudentView(Corno.Data.Corno.Certificates.Certificate certificate, int certificateType)
    {
        string studentName = null;
        string collegeName = null;
        string courseName = null;
        try
        {
            var student = _lookupService.GetStudentByPrn(certificate.PrnNo);
            studentName = student?.StudentName;
            collegeName = student?.CollegeName;
            courseName = student?.CourseName;
        }
        catch
        {
            // Fall back to PRN-only view when lookup fails.
        }

        return new CertificateFormDto
        {
            Id = certificate.Id,
            CertificateTypeId = certificateType,
            PrnNo = certificate.PrnNo,
            StudentName = studentName,
            CollegeName = collegeName,
            CourseName = courseName,
            FeeAmount = certificate.FeeAmount,
            PaymentStatus = certificate.PaymentStatus,
            IsPaid = certificate.IsPaid,
            Remark = certificate.Remark
        };
    }

    private static CertificatePaymentResultDto BuildResultModel(
        Corno.Data.Corno.Certificates.Certificate certificate,
        bool success,
        string transactionId = null)
    {
        return new CertificatePaymentResultDto
        {
            Success = success,
            Message = success ? "Payment completed successfully." : "Payment could not be completed.",
            PrnNo = certificate?.PrnNo,
            CertificateName = certificate != null
                ? CertificateTypeHelper.GetDisplayName((CertificateType)certificate.CertificateTypeId)
                : string.Empty,
            TransactionId = transactionId ?? certificate?.TransactionId,
            Amount = certificate?.PaidAmount ?? certificate?.FeeAmount,
            PaymentDate = certificate?.PaymentDate
        };
    }
}

public class CertificatePaymentResultDto
{
    public bool Success { get; set; }
    public string Message { get; set; }
    public string PrnNo { get; set; }
    public string CertificateName { get; set; }
    public string TransactionId { get; set; }
    public double? Amount { get; set; }
    public DateTime? PaymentDate { get; set; }
}
