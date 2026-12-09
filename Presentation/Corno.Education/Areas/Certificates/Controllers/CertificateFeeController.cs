using System;
using System.Linq;
using System.Web.Mvc;
using Corno.Data.Corno.Certificates;
using Corno.Education.Areas.Certificates.Config;
using Corno.Education.Areas.Certificates.Dtos;
using Corno.Education.Controllers;
using Corno.Globals.Constants;
using Corno.Services.Certificates.Interfaces;
using Kendo.Mvc.Extensions;
using Kendo.Mvc.UI;

namespace Corno.Education.Areas.Certificates.Controllers;

[Authorize]
public class CertificateFeeController : CornoController
{
    private readonly ICertificateFeeService _feeService;
    private const string IndexPath = "~/Areas/Certificates/Views/CertificateFee/Index.cshtml";
    private const string CreatePath = "~/Areas/Certificates/Views/CertificateFee/Create.cshtml";
    private const string EditPath = "~/Areas/Certificates/Views/CertificateFee/Edit.cshtml";

    public CertificateFeeController(ICertificateFeeService feeService)
    {
        _feeService = feeService;
    }

    public ActionResult Index()
    {
        return View(IndexPath);
    }

    public ActionResult Fees_Read([DataSourceRequest] DataSourceRequest request)
    {
        var data = _feeService.GetQuery().OrderBy(f => f.FormType).ToList()
            .Select(f => new CertificateFeeRowDto
            {
                Id = f.Id,
                FormType = f.FormType,
                FormTypeName = CertificateTypeHelper.GetDisplayName((CertificateType)f.FormType),
                Fee = f.Fee,
                Status = f.Status
            });
        return Json(data.ToDataSourceResult(request), JsonRequestBehavior.AllowGet);
    }

    public ActionResult Create()
    {
        return View(CreatePath, new CertificateFee());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public ActionResult Create(CertificateFee model)
    {
        try
        {
            if (!ModelState.IsValid)
                return View(CreatePath, model);

            if (_feeService.GetFee(model.FormType) != null)
                throw new Exception("Fee already exists for this certificate type.");

            _feeService.AddAndSave(model);
            TempData[ModelConstants.Success] = "Certificate fee saved.";
            return RedirectToAction("Index");
        }
        catch (Exception ex)
        {
            HandleControllerException(ex);
            ModelState.AddModelError(string.Empty, ex.Message);
            return View(CreatePath, model);
        }
    }

    public ActionResult Edit(int id)
    {
        var model = _feeService.GetById(id);
        return View(EditPath, model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public ActionResult Edit(CertificateFee model)
    {
        try
        {
            var existing = _feeService.GetById(model.Id);
            if (existing == null)
                throw new Exception("Fee record not found.");

            existing.FormType = model.FormType;
            existing.Fee = model.Fee;
            existing.UpdateUserData();
            _feeService.Update(existing);
            _feeService.Save();

            TempData[ModelConstants.Success] = "Certificate fee updated.";
            return RedirectToAction("Index");
        }
        catch (Exception ex)
        {
            HandleControllerException(ex);
            ModelState.AddModelError(string.Empty, ex.Message);
            return View(EditPath, model);
        }
    }
}
