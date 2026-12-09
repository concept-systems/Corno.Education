using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using Corno.Data.Corno.Paper_Setting.Dtos;
using Corno.Data.Corno.Paper_Setting.Models;
using Corno.Data.Helpers;
using Corno.Logger;
using Corno.Services.Corno.Masters.Interfaces;
using Corno.Services.Corno.Paper_Setting.Interfaces;

namespace Corno.Services.Corno.Paper_Setting;

public class RemunerationService : MainService<Remuneration>, IRemunerationService
{
    #region -- Constructors --
    public RemunerationService(ICoursePartService coursePartService)
    {
        _coursePartService = coursePartService;

        SetIncludes(nameof(Remuneration.RemunerationDetails));
    }
    #endregion

    #region -- Data Members --

    private readonly ICoursePartService _coursePartService;

    #endregion

    #region -- Private Methods --

    private Remuneration GetExisting(Remuneration remuneration)
    {
        var existing = FirstOrDefault(p =>
                (p.InstanceId ?? 0) == (remuneration.InstanceId ?? 0) &&
                (p.FacultyId ?? 0) == (remuneration.FacultyId ?? 0) && (p.CollegeId ?? 0) == (remuneration.CollegeId ?? 0) &&
                (p.CourseId ?? 0) == (remuneration.CourseId ?? 0), p => p);
        return existing;
    }

    private void ValidateHeader(Remuneration remuneration)
    {
        if (remuneration.InstanceId.ToInt() <= 0)
            throw new Exception("Invalid instance / session.");
        if (remuneration.CollegeId.ToInt() <= 0)
            throw new Exception("Invalid College.");
        if (remuneration.CourseId.ToInt() <= 0)
            throw new Exception("Invalid Course.");
    }

    private static void ValidateQbFee(double? value, string fieldName)
    {
        if (value.HasValue && value < 0)
            throw new Exception($"{fieldName} cannot be negative.");
    }

    private static bool IsRemunerationDetailBlank(RemunerationDetail detail)
    {
        if (null == detail.CoursePartId)
            return true;

        return !HasFeeValue(detail.Fee)
               && !HasFeeValue(detail.Others)
               && !HasFeeValue(detail.ModelAnswers)
               && !HasFeeValue(detail.QB_QuestionFee)
               && !HasFeeValue(detail.QB_QuestionModelAnswerFee)
               && !HasFeeValue(detail.QB_ModeratorFee);
    }

    private static bool HasFeeValue(double? value)
    {
        return value.HasValue && value.Value != 0;
    }

    private static void ValidateDetailFees(RemunerationDetail detail)
    {
        ValidateQbFee(detail.ModelAnswers, "Model Answer");
        ValidateQbFee(detail.QB_QuestionFee, "QB Question Fee");
        ValidateQbFee(detail.QB_QuestionModelAnswerFee, "QB Question Model Answer Fee");
        ValidateQbFee(detail.QB_ModeratorFee, "QB Moderator Fee");
    }
    #endregion

    #region -- Public Methods --

    public Remuneration GetExisting(Appointment appointment)
    {
        var existing = FirstOrDefault(p =>
            (p.InstanceId ?? 0) == (appointment.InstanceId ?? 0) &&
            (p.FacultyId ?? 0) == (appointment.FacultyId ?? 0) && (p.CollegeId ?? 0) == (appointment.CollegeId ?? 0) &&
            (p.CourseId ?? 0) == (appointment.CourseId ?? 0), p => p);
        return existing;
    }

    public void ValidateFields(Remuneration remuneration)
    {
        // Validate header
        ValidateHeader(remuneration);

        if (remuneration.RemunerationDetails.Count <= 0)
            throw new Exception("No rows in Remuneration.");
        if (remuneration.RemunerationDetails.All(IsRemunerationDetailBlank))
            throw new Exception("All rows are blank.");

        foreach (var detail in remuneration.RemunerationDetails)
            ValidateDetailFees(detail);
    }

    public Remuneration GetCourseParts(Remuneration remuneration)
    {
        // Validate header
        ValidateHeader(remuneration);

        remuneration = GetExisting(remuneration) ?? remuneration;
        //var coursePartIds = remuneration.RemunerationDetails.Select(d => d.CoursePartId).ToList();
        //var courseParts = _coursePartService.GetViewModelList(p =>
        //    coursePartIds.Contains(p.Id)).ToList();
        var courseParts = _coursePartService.GetViewModelList(p =>
            p.CourseId == (remuneration.CourseId ?? 0)).ToList();
        foreach (var coursePart in courseParts)
        {
            var remunerationDetail = remuneration.RemunerationDetails.FirstOrDefault(a =>
                a.CoursePartId == coursePart.Id);
            if (null != remunerationDetail)
            {
                remunerationDetail.CoursePartName = coursePart.Name;
                continue;
            }

            remuneration.RemunerationDetails.Add(new RemunerationDetail
            {
                CoursePartId = coursePart.Id,
                CoursePartName = coursePart.Name,
                Fee = 0,
                Others = 0,
                SchemeOfMarking = 0,
                ModelAnswers = 0,
                QB_QuestionFee = 0,
                QB_QuestionModelAnswerFee = 0,
                QB_ModeratorFee = 0
            });
        }

        return remuneration;
    }

    public void Save(Remuneration remuneration)
    {
        var existing = GetExisting(remuneration);
        if (null == existing)
        {
            AddAndSave(remuneration);
            return;
        }

        // Update existing
        existing.RemunerationDetails.ForEach(d =>
        {
            var newDetail = remuneration.RemunerationDetails.FirstOrDefault(x => x.CoursePartId == d.CoursePartId);
            d.Fee = newDetail?.Fee;
            d.Others = newDetail?.Others;
            d.SchemeOfMarking = newDetail?.SchemeOfMarking;
            d.ModelAnswers = newDetail?.ModelAnswers;
            d.QB_QuestionFee = newDetail?.QB_QuestionFee;
            d.QB_QuestionModelAnswerFee = newDetail?.QB_QuestionModelAnswerFee;
            d.QB_ModeratorFee = newDetail?.QB_ModeratorFee;
        });

        UpdateAndSave(existing);
    }

    public void TransferFromInstance(int sourceInstanceId, int targetInstanceId, string userId, InstanceTransferProgress progress)
    {
        const int pageSize = 200;
        const int saveBatchSize = 50;
        const int commandTimeoutSeconds = 300;

        try
        {
            SetCommandTimeout(commandTimeoutSeconds);

            progress.Total = GetQuery().Count(r => r.InstanceId == sourceInstanceId);
            if (progress.Total == 0)
            {
                progress.IsCompleted = true;
                return;
            }

            var existingKeys = new HashSet<string>(
                GetQuery()
                    .Where(r => r.InstanceId == targetInstanceId)
                    .Select(r => new { r.CollegeId, r.CourseId })
                    .ToList()
                    .Select(k => BuildRemunerationDedupKey(k.CollegeId, k.CourseId)));

            var pendingBatch = new List<Remuneration>();
            var now = DateTime.Now;

            for (var skip = 0; ; skip += pageSize)
            {
                if (progress.IsCancelled)
                {
                    FlushRemunerationBatch(pendingBatch);
                    progress.IsCompleted = true;
                    progress.ErrorMessage = "Transfer was cancelled by user.";
                    return;
                }

                var batch = GetQuery()
                    .Where(r => r.InstanceId == sourceInstanceId)
                    .Include(nameof(Remuneration.RemunerationDetails))
                    .OrderBy(r => r.Id)
                    .Skip(skip)
                    .Take(pageSize)
                    .ToList();

                if (batch.Count == 0)
                    break;

                foreach (var sourceRemuneration in batch)
                {
                    if (progress.IsCancelled)
                    {
                        FlushRemunerationBatch(pendingBatch);
                        progress.IsCompleted = true;
                        progress.ErrorMessage = "Transfer was cancelled by user.";
                        return;
                    }

                    progress.Processed++;
                    progress.CurrentItem = $"Remuneration {sourceRemuneration.Code ?? ""}";

                    var dedupKey = BuildRemunerationDedupKey(sourceRemuneration.CollegeId, sourceRemuneration.CourseId);
                    if (existingKeys.Contains(dedupKey))
                    {
                        progress.Skipped++;
                        continue;
                    }

                    pendingBatch.Add(MapTransferredRemuneration(sourceRemuneration, targetInstanceId, userId, now));
                    existingKeys.Add(dedupKey);
                    progress.Transferred++;

                    if (pendingBatch.Count >= saveBatchSize)
                        FlushRemunerationBatch(pendingBatch);
                }
            }

            FlushRemunerationBatch(pendingBatch);
            progress.IsCompleted = true;
        }
        catch (Exception ex)
        {
            LogHandler.LogError(ex);
            progress.HasError = true;
            progress.ErrorMessage = ex.Message;
            progress.IsCompleted = true;
            throw;
        }
    }

    private void FlushRemunerationBatch(List<Remuneration> pendingBatch)
    {
        if (pendingBatch.Count == 0)
            return;

        AddRange(pendingBatch);
        PersistChanges();
        pendingBatch.Clear();
    }

    private static string BuildRemunerationDedupKey(int? collegeId, int? courseId)
    {
        return $"{collegeId ?? 0}|{courseId ?? 0}";
    }

    private static Remuneration MapTransferredRemuneration(Remuneration source, int targetInstanceId, string userId, DateTime now)
    {
        var newRemuneration = new Remuneration
        {
            InstanceId = targetInstanceId,
            FacultyId = source.FacultyId,
            CollegeId = source.CollegeId,
            CourseId = source.CourseId,
            Status = source.Status,
            Code = source.Code,
            SerialNo = source.SerialNo,
            CreatedBy = userId,
            CreatedDate = now,
            ModifiedBy = userId,
            ModifiedDate = now,
            RemunerationDetails = new List<RemunerationDetail>()
        };

        if (source.RemunerationDetails == null || !source.RemunerationDetails.Any())
            return newRemuneration;

        foreach (var sourceDetail in source.RemunerationDetails)
        {
            newRemuneration.RemunerationDetails.Add(new RemunerationDetail
            {
                CoursePartId = sourceDetail.CoursePartId,
                Fee = sourceDetail.Fee,
                Others = sourceDetail.Others,
                SchemeOfMarking = sourceDetail.SchemeOfMarking,
                ModelAnswers = sourceDetail.ModelAnswers,
                Status = sourceDetail.Status,
                Code = sourceDetail.Code,
                SerialNo = sourceDetail.SerialNo,
                CreatedBy = userId,
                CreatedDate = now,
                ModifiedBy = userId,
                ModifiedDate = now
            });
        }

        return newRemuneration;
    }
    #endregion
}