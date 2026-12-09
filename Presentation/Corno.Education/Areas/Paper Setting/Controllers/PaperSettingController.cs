using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Web.Mvc;
using Corno.Data.Corno.Paper_Setting.Dtos;
using Corno.Data.ViewModels;
using Corno.Education.Controllers;
using Corno.Globals;
using Corno.Globals.Constants;
using Corno.Logger;
using Corno.Services.Bootstrapper;
using Corno.Services.Corno.Masters.Interfaces;
using Corno.Services.Corno.Paper_Setting.Interfaces;

namespace Corno.Education.Areas.Paper_Setting.Controllers;

[Authorize]
public class PaperSettingController : CornoController
{
    #region -- Static Progress Tracking --
    private static readonly ConcurrentDictionary<string, InstanceTransferProgress> TransferProgressDict = new ConcurrentDictionary<string, InstanceTransferProgress>();
    #endregion

    #region -- Public Methods --

    [Authorize]
    public JsonResult GetTransferInstances()
    {
        try
        {
            if (Session[User.Identity.Name] is not SessionData sessionData)
                return Json(new List<MasterViewModel>(), JsonRequestBehavior.AllowGet);

            var currentInstanceId = sessionData.InstanceId;
            var instanceService = Bootstrapper.Get<IInstanceService>();
            var instances = instanceService.GetViewModelList(i =>
                    i.Status == StatusConstants.Active && i.Id < currentInstanceId)
                .OrderByDescending(i => i.Id)
                .ToList();

            return Json(instances, JsonRequestBehavior.AllowGet);
        }
        catch (Exception exception)
        {
            LogHandler.LogError(exception);
            return Json(new List<MasterViewModel>(), JsonRequestBehavior.AllowGet);
        }
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public JsonResult TransferData(string transferType, int sourceInstanceId)
    {
        try
        {
            var sessionData = Session[User.Identity.Name] as SessionData;
            if (sessionData == null)
                return Json(new { success = false, message = "Session data not found." }, JsonRequestBehavior.AllowGet);

            var targetInstanceId = sessionData.InstanceId;

            if (sourceInstanceId >= targetInstanceId)
                return Json(new { success = false, message = "Source instance ID must be lower than current instance ID." }, JsonRequestBehavior.AllowGet);

            if (string.IsNullOrEmpty(transferType))
                return Json(new { success = false, message = "Transfer type not specified." }, JsonRequestBehavior.AllowGet);

            // Initialize progress tracking
            var progressKey = $"TransferProgress_{User.Identity.Name}_{DateTime.Now.Ticks}";
            var progress = new InstanceTransferProgress();
            TransferProgressDict.TryAdd(progressKey, progress);

            var userId = sessionData.UserId;

            // Start async transfer
            Task.Run(() =>
            {
                try
                {
                    switch (transferType.ToLower())
                    {
                        case "appointment":
                            RunAppointmentTransfer(sourceInstanceId, targetInstanceId, userId, progressKey);
                            break;
                        case "schedule":
                            RunScheduleTransfer(sourceInstanceId, targetInstanceId, userId, progressKey);
                            break;
                        case "remuneration":
                            RunRemunerationTransfer(sourceInstanceId, targetInstanceId, userId, progressKey);
                            break;
                        default:
                            LogHandler.LogError(new Exception($"Unknown transfer type: {transferType}"));
                            progress.HasError = true;
                            progress.ErrorMessage = "Unknown transfer type.";
                            progress.IsCompleted = true;
                            break;
                    }
                }
                catch (Exception ex)
                {
                    LogHandler.LogError(ex);
                    progress.HasError = true;
                    progress.ErrorMessage = ex.Message;
                    progress.IsCompleted = true;
                }
            });

            Session[$"TransferProgressKey_{User.Identity.Name}"] = progressKey;

            return Json(new { success = true, message = "Transfer started.", progressKey = progressKey }, JsonRequestBehavior.AllowGet);
        }
        catch (Exception exception)
        {
            LogHandler.LogError(exception);
            return Json(new { success = false, message = exception.Message }, JsonRequestBehavior.AllowGet);
        }
    }

    [Authorize]
    public JsonResult GetTransferProgress()
    {
        try
        {
            var progressKey = Session[$"TransferProgressKey_{User.Identity.Name}"] as string;
            if (string.IsNullOrEmpty(progressKey))
                return Json(new { success = false, message = "Progress key not found." }, JsonRequestBehavior.AllowGet);

            if (!TransferProgressDict.TryGetValue(progressKey, out var progress))
                return Json(new { success = false, message = "Progress data not found." }, JsonRequestBehavior.AllowGet);

            var percent = progress.Total > 0 ? (progress.Processed * 100) / progress.Total : 0;

            return Json(new
            {
                success = true,
                total = progress.Total,
                processed = progress.Processed,
                transferred = progress.Transferred,
                skipped = progress.Skipped,
                currentItem = progress.CurrentItem,
                percent = percent,
                isCompleted = progress.IsCompleted,
                hasError = progress.HasError,
                errorMessage = progress.ErrorMessage
            }, JsonRequestBehavior.AllowGet);
        }
        catch (Exception exception)
        {
            LogHandler.LogError(exception);
            return Json(new { success = false, message = exception.Message }, JsonRequestBehavior.AllowGet);
        }
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public JsonResult CancelTransfer()
    {
        try
        {
            var progressKey = Session[$"TransferProgressKey_{User.Identity.Name}"] as string;
            if (!string.IsNullOrEmpty(progressKey) && TransferProgressDict.TryGetValue(progressKey, out var progress))
            {
                progress.IsCancelled = true;
            }

            return Json(new { success = true, message = "Transfer cancellation initiated." }, JsonRequestBehavior.AllowGet);
        }
        catch (Exception exception)
        {
            LogHandler.LogError(exception);
            return Json(new { success = false, message = exception.Message }, JsonRequestBehavior.AllowGet);
        }
    }

    #endregion

    #region -- Async Transfer Methods --

    private static void RunAppointmentTransfer(int sourceInstanceId, int targetInstanceId, string userId, string progressKey)
    {
        if (!TransferProgressDict.TryGetValue(progressKey, out var progress))
            return;

        try
        {
            var appointmentService = Bootstrapper.Get<IAppointmentService>();
            appointmentService.TransferFromInstance(sourceInstanceId, targetInstanceId, userId, progress);
        }
        catch (Exception ex)
        {
            LogHandler.LogError(ex);
            progress.HasError = true;
            progress.ErrorMessage = ex.Message;
            progress.IsCompleted = true;
        }
    }

    private static void RunScheduleTransfer(int sourceInstanceId, int targetInstanceId, string userId, string progressKey)
    {
        if (!TransferProgressDict.TryGetValue(progressKey, out var progress))
            return;

        try
        {
            var scheduleService = Bootstrapper.Get<IScheduleService>();
            scheduleService.TransferFromInstance(sourceInstanceId, targetInstanceId, userId, progress);
        }
        catch (Exception ex)
        {
            LogHandler.LogError(ex);
            progress.HasError = true;
            progress.ErrorMessage = ex.Message;
            progress.IsCompleted = true;
        }
    }

    private static void RunRemunerationTransfer(int sourceInstanceId, int targetInstanceId, string userId, string progressKey)
    {
        if (!TransferProgressDict.TryGetValue(progressKey, out var progress))
            return;

        try
        {
            var remunerationService = Bootstrapper.Get<IRemunerationService>();
            remunerationService.TransferFromInstance(sourceInstanceId, targetInstanceId, userId, progress);
        }
        catch (Exception ex)
        {
            LogHandler.LogError(ex);
            progress.HasError = true;
            progress.ErrorMessage = ex.Message;
            progress.IsCompleted = true;
        }
    }

    #endregion
}
