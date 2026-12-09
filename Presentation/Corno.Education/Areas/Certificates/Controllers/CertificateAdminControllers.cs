using System;
using System.Linq;
using System.Web.Mvc;
using Corno.Education.Areas.Certificates.Config;
using Corno.Globals.Constants;
using Corno.Logger;
using Corno.Services.Bootstrapper;
using Corno.Services.Certificates.Interfaces;
using Corno.Services.Certificates.Models;
using Corno.Services.Corno.Masters.Interfaces;
using Corno.Services.File.Interfaces;



namespace Corno.Education.Areas.Certificates.Controllers;



public class BacklogCertificateController : CertificateBaseController

{

    public BacklogCertificateController(

        ICertificateService certificateService,

        ICertificateLookupService lookupService,

        ICertificateSmsService smsService,

        ICertificateReportService reportService)

        : base(certificateService, lookupService, smsService, reportService, CertificateType.Backlog) { }



    protected override string GetControllerName() => "BacklogCertificate";

}



public class ConversionCertificateController : CertificateBaseController

{

    public ConversionCertificateController(

        ICertificateService certificateService,

        ICertificateLookupService lookupService,

        ICertificateSmsService smsService,

        ICertificateReportService reportService)

        : base(certificateService, lookupService, smsService, reportService, CertificateType.Conversion) { }



    protected override string GetControllerName() => "ConversionCertificate";

}



public class FirstAttemptCertificateController : CertificateBaseController

{

    public FirstAttemptCertificateController(

        ICertificateService certificateService,

        ICertificateLookupService lookupService,

        ICertificateSmsService smsService,

        ICertificateReportService reportService)

        : base(certificateService, lookupService, smsService, reportService, CertificateType.FirstAttempt) { }

    protected override string GetControllerName() => "FirstAttemptCertificate";
}



public class LanguageCertificateController : CertificateBaseController
{
    public LanguageCertificateController(

        ICertificateService certificateService,

        ICertificateLookupService lookupService,

        ICertificateSmsService smsService,

        ICertificateReportService reportService)

        : base(certificateService, lookupService, smsService, reportService, CertificateType.Language) { }



    protected override string GetControllerName() => "LanguageCertificate";

}



public class ProvisionalCertificateController : CertificateBaseController

{

    public ProvisionalCertificateController(

        ICertificateService certificateService,

        ICertificateLookupService lookupService,

        ICertificateSmsService smsService,

        ICertificateReportService reportService)

        : base(certificateService, lookupService, smsService, reportService, CertificateType.Provisional) { }



    protected override string GetControllerName() => "ProvisionalCertificate";

}



public class VerificationCertificateController : CertificateBaseController

{

    public VerificationCertificateController(

        ICertificateService certificateService,

        ICertificateLookupService lookupService,

        ICertificateSmsService smsService,

        ICertificateReportService reportService)

        : base(certificateService, lookupService, smsService, reportService, CertificateType.Verification) { }



    protected override string GetControllerName() => "VerificationCertificate";

}



public class MalpracticeCertificateController : CertificateBaseController
{
    public MalpracticeCertificateController(
        ICertificateService certificateService,
        ICertificateLookupService lookupService,
        ICertificateSmsService smsService,
        ICertificateReportService reportService)
        : base(certificateService, lookupService, smsService, reportService, CertificateType.Malpractices) { }

    protected override string GetControllerName() => "MalpracticeCertificate";

    public ActionResult ExcelReport()
    {
        BindExcelReportViewBag();
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public ActionResult ExportExcel(int? collegeId)
    {
        try
        {
            var instanceId = HttpContext.Session[ModelConstants.InstanceId] as int?;
            if (!instanceId.HasValue)
            {
                var rawInstance = HttpContext.Session[ModelConstants.InstanceId];
                if (rawInstance != null)
                    instanceId = Convert.ToInt32(rawInstance);
            }
            if (instanceId == null || instanceId.Value <= 0)
                throw new Exception("Login instance is not available. Please login again.");

            if (collegeId == null || collegeId.Value <= 0)
                throw new Exception("Please select a college.");

            var rows = _certificateService.GetMalpracticeExcelRows(instanceId.Value, collegeId.Value);
            if (rows == null || rows.Count == 0)
                throw new Exception("No malpractice records found for the selected college and login instance.");

            var excelFileService = Bootstrapper.Get<IExcelFileService<MalpracticeExcelRowDto>>();
            var stream = excelFileService.GetMemoryStream(rows);
            return File(
                stream.ToArray(),
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                $"MalpracticesReport_{collegeId.Value}_{instanceId.Value}.xlsx");
        }
        catch (Exception exception)
        {
            LogHandler.LogError(exception);
            TempData[ModelConstants.Error] = exception.Message;
            BindExcelReportViewBag();
            return View("ExcelReport");
        }
    }

    private void BindExcelReportViewBag()
    {
        var collegeService = Bootstrapper.Get<ICollegeService>();
        ViewBag.Colleges = collegeService.GetViewModelList().OrderBy(c => c.Id).ToList();
        ViewBag.InstanceId = HttpContext.Session[ModelConstants.InstanceId];
        ViewBag.InstanceName = HttpContext.Session[ModelConstants.InstanceName];
    }
}


