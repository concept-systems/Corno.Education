using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using System.Linq.Expressions;
using System.Web;
using Corno.Data.Common;
using Corno.Data.Corno.Masters;
using Corno.Data.Corno.Paper_Setting.Dtos;
using Corno.Data.Corno.Paper_Setting.Models;
using Corno.Data.Helpers;
using Corno.Data.ViewModels;
using Corno.Data.ViewModels.Appointment;
using Corno.Globals.Constants;
using Corno.Logger;
using Corno.Services.Corno.Masters.Interfaces;
using Corno.Services.Corno.Paper_Setting.Interfaces;
using Corno.Services.Corno.Question_Bank.Interfaces;
using LinqKit;
using Mapster;
using MoreLinq;

namespace Corno.Services.Corno.Paper_Setting;

public class AppointmentService : MainService<Appointment>, IAppointmentService
{
    #region -- Constructors --
    public AppointmentService(IInstanceService instanceService, IFacultyService facultyService,
        ICollegeService collegeService, ICourseService courseService,
        ICoursePartService coursePartService, IBranchService branchService,
        ICategoryService categoryService, ISubjectService subjectService,
        IMiscMasterService miscMasterService, IRemunerationService remunerationService,
        IStaffService staffService, IQuestionAppointmentService questionAppointmentService)
    {
        _instanceService = instanceService;
        _facultyService = facultyService;
        _collegeService = collegeService;
        _courseService = courseService;
        _coursePartService = coursePartService;
        _branchService = branchService;
        _categoryService = categoryService;
        _subjectService = subjectService;
        _miscMasterService = miscMasterService;
        _remunerationService = remunerationService;
        _staffService = staffService;
        _questionAppointmentService = questionAppointmentService;

        SetIncludes($"{nameof(Appointment.AppointmentDetails)},{nameof(Appointment.AppointmentBillDetails)}");
    }
    #endregion

    #region -- Data Members --

    private readonly IInstanceService _instanceService;
    private readonly IFacultyService _facultyService;
    private readonly ICollegeService _collegeService;
    private readonly ICourseService _courseService;
    private readonly ICoursePartService _coursePartService;
    private readonly IBranchService _branchService;
    private readonly ICategoryService _categoryService;
    private readonly ISubjectService _subjectService;
    private readonly IMiscMasterService _miscMasterService;
    private readonly IRemunerationService _remunerationService;
    private readonly IStaffService _staffService;
    private readonly IQuestionAppointmentService _questionAppointmentService;

    private string _smsUrl;

    private static void FillReportHeader(ReportModel reportModel, Appointment appointment, MasterModel instance,
        MasterModel faculty, College college, Course course, MasterViewModel coursePart,
        MasterViewModel branch, Subject subject, MasterModel category)
    {
        instance.Adapt(reportModel.Instance);
        faculty.Adapt(reportModel.Faculty);
        college.Adapt(reportModel.College);
        course.Adapt(reportModel.Course);
        coursePart.Adapt(reportModel.CoursePart);
        branch.Adapt(reportModel.Branch);
        category.Adapt(reportModel.Category);
        subject.Adapt(reportModel.Subject);
        reportModel.PaperCategoryApplicable = subject?.PaperCategoryApplicable ?? false;

        reportModel.Subject.Name =
            $"({subject?.Code}) {subject?.Name} {((appointment.BranchId ?? 0) > 0 ? branch?.Name : "")}";

        reportModel.StandardSets = subject?.StandardSets;
        reportModel.SubjectType = subject?.SubjectType ?? string.Empty;
        reportModel.LetterAddress = course?.LetterAddress ?? string.Empty;
        reportModel.PrintSequenceNo = course?.PrintSequenceNo;
    }

    private void FillScheduleInfo(ReportModel reportModel, ScheduleDetail scheduleDetail, Instance instance)
    {
        reportModel.MeetingDate = scheduleDetail?.FromDate;
        if (null != reportModel.MeetingDate)
            reportModel.MeetingDate = reportModel.MeetingDate.Value.AddHours(scheduleDetail?.Time?.Hours ?? 0)
                .AddMinutes(scheduleDetail?.Time?.Minutes ?? 0);

        reportModel.ToDate = scheduleDetail?.ToDate;
        reportModel.Time = scheduleDetail?.Time ?? new TimeSpan(0, 0, 0);
        reportModel.SetsToBeDrawn = scheduleDetail?.SetsToBeDrawn;
        reportModel.OutWardNo =
            $"Ref No. : BVDU/Exam/{instance?.StartDate?.Year} - {instance?.EndDate?.Year}/{scheduleDetail?.OutwardNo}";
        reportModel.OutWardNoInt = scheduleDetail?.OutwardNo ?? 0;
    }

    private void FillStaffInfo(ReportModel reportModel, AppointmentDetail detail, College college, Staff staff,
        string designationName, string departmentName)
    {
        reportModel.StaffId = detail.StaffId;
        reportModel.StaffName = $"{staff?.Salutation} {staff?.Name} {(detail.IsChairman ? " (Chairman)" : "")}";
        reportModel.StaffAddress =
            $"{designationName}, " +
            $"{departmentName}, \n" +
            $"{(string.IsNullOrEmpty(staff?.Address1) && staff?.UseCollegeAddress.ToBoolean() == true ? college?.Address1 : staff?.Address1 ?? string.Empty)}, \n" +
            $"Mob. : {staff?.Mobile} ";
        //reportModel.StaffAddress = $"{staff?.Address1}";
        reportModel.DesignationName = designationName ?? string.Empty;
        reportModel.Phone = staff?.Phone ?? string.Empty;
        reportModel.MobileNo = staff?.Mobile ?? string.Empty;
        reportModel.EmailId = staff?.Email ?? string.Empty;
        reportModel.Address2 = staff?.Address2 ?? string.Empty;
        reportModel.IsChairman = detail.IsChairman;
        reportModel.IsInternal = detail.IsInternal;
        reportModel.IsModerator = detail.IsModerator;
        reportModel.IsManuscript = detail.IsManuscript;
        reportModel.NoOfAttempts = detail.NoOfAttempts;
        reportModel.OriginalId = detail.OriginalId;
        reportModel.SmsCount = detail.SmsCount.ToInt();
        reportModel.EmailCount = detail.EmailCount.ToInt();
        reportModel.EmailDate = detail.EmailDate;

        reportModel.BankModel.BankName = staff?.BankName;
        reportModel.BankModel.BankBranch = staff?.BranchName;
        reportModel.BankModel.BankAccountNo = staff?.BankAccountNo;
        reportModel.BankModel.IfscCode = staff?.IfscCode;

        reportModel.BosId = 0;                              // TODO : Fill it
        reportModel.BosName = string.Empty; // TODO : Fill it,
    }

    private void FillReportBillModel(ReportModel reportModel, AppointmentBillDetail billDetail)
    {
        if (null == billDetail)
            return;

        reportModel.BillModel.BillNo = billDetail.Id;
        reportModel.BillModel.BillDate = billDetail.BillDate;
        reportModel.BillModel.BasicPay = billDetail.BasicPay.ToDouble();
        reportModel.BillModel.Ta = billDetail.Ta.ToDouble();
        reportModel.BillModel.Da = billDetail.Da.ToDouble();
        reportModel.BillModel.Travel = billDetail.Travel.ToDouble();
        reportModel.BillModel.AllottedFee = billDetail.AllottedFee.ToDouble();
        reportModel.BillModel.CourseFee = billDetail.CourseFee.ToDouble();
        reportModel.BillModel.ChairmanAllowance = billDetail.ChairmanAllowance.ToDouble();
        reportModel.BillModel.TotalFee = billDetail.TotalFee.ToDouble();
        reportModel.BillModel.FromPlace = billDetail.FromPlace;
        reportModel.BillModel.ToPlace = billDetail.ToPlace;
        reportModel.BillModel.TotalDistance = billDetail.TotalDistance;
        reportModel.BillModel.TravelingMode = billDetail.TravelingMode;
        reportModel.BillModel.IsHindi = billDetail.IsHindi ?? false;
        reportModel.BillModel.IsMarathi = billDetail.IsMarathi ?? false;
        reportModel.BillModel.IsSanskrit = billDetail.IsSanskrit ?? false;
        reportModel.BillModel.SetsDrawn = billDetail.SetsDrawn.ToInt();
    }

    private void FillRemunerationInfo(ReportBillModel billModel, RemunerationDetail remunerationDetail,
        AppointmentBillDetail appointmentBillDetail)
    {
        if (null == billModel)
            return;

        billModel.Remuneration = remunerationDetail?.Fee.ToInt();
        billModel.RemunerationOthers = remunerationDetail?.Others.ToInt();
        if (null != appointmentBillDetail)
            billModel.ModelAnswers = appointmentBillDetail.IsModelAnswers ?? false ? remunerationDetail?.ModelAnswers.ToInt() : 0;

        var staffCount = billModel.AllottedFee.ToDouble() / billModel.CourseFee.ToDouble();
        var versionFee = billModel.RemunerationOthers.ToDouble() * billModel.SetsDrawn.ToInt() / staffCount;
        versionFee = Math.Round(versionFee, 0);
        billModel.HindiFee = billModel.IsHindi ? versionFee : 0;
        billModel.MarathiFee = billModel.IsMarathi ? versionFee : 0;
        billModel.SanskritFee = billModel.IsSanskrit ? versionFee : 0;
        if (null != appointmentBillDetail)
            billModel.ModelAnswersFee = appointmentBillDetail.IsModelAnswers ?? false ? billModel.ModelAnswers.ToDouble() * billModel.SetsDrawn.ToInt() : 0;
    }

    private IEnumerable<ReportModel> GetScheduleData(List<Schedule> schedules, List<Appointment> appointments)
    {
        var instanceId = HttpContext.Current.Session[ModelConstants.InstanceId]?.ToInt();

        var scheduleDetails = schedules.SelectMany(p => p.ScheduleDetails.Where(d =>
            null != d.FromDate), (_, d) => d).ToList();

        var facultyIds = schedules.Select(p => p.FacultyId ?? 0).Distinct().ToList();
        var collegeIds = schedules.Select(p => p.CollegeId ?? 0).Distinct().ToList();
        var courseIds = schedules.Select(p => p.CourseId ?? 0).Distinct().ToList();
        var coursePartIds = schedules.Select(p => p.CoursePartId ?? 0).Distinct().ToList();
        var branchIds = schedules.Select(p => p.BranchId ?? 0).Distinct().ToList();
        var subjectIds = schedules.SelectMany(p => p.ScheduleDetails, (_, d) => d.SubjectId ?? 0).Distinct().ToList();
        var categoryId = schedules.Select(p => p.CategoryId ?? 0).FirstOrDefault();

        var instance = _instanceService.GetById(instanceId);
        var faculties = _facultyService.Get(p => facultyIds.Contains(p.Id ?? 0), p => p).ToList();
        var colleges = _collegeService.Get(p => collegeIds.Contains(p.Id ?? 0), p => p).ToList();
        var courses = _courseService.Get(p => courseIds.Contains(p.Id ?? 0), p => p).ToList();
        var courseParts = _coursePartService.GetViewModelList(p => coursePartIds.Contains(p.Id ?? 0)).ToList();
        var branches = _branchService.GetViewModelList(p => branchIds.Contains(p.Id ?? 0)).ToList();
        var categoryIds = schedules.Select(d => d.CategoryId).Distinct().ToList();
        var categories = _categoryService.Get(p => categoryIds.Contains(p.Id), p => p).ToList();

        var subjects = _subjectService.Get(p => subjectIds.Contains(p.Id ?? 0), p => p).ToList();

        var dataSource = scheduleDetails.Select(d =>
        {
            var schedule = schedules.FirstOrDefault(x => x.Id == d.ScheduleId);
            if (null == schedule) return null;

            var faculty = faculties.FirstOrDefault(x => x.Id == schedule.FacultyId);
            var college = colleges.FirstOrDefault(x => x.Id == schedule.CollegeId);
            var course = courses.FirstOrDefault(x => x.Id == schedule.CourseId);
            var coursePart = courseParts.FirstOrDefault(x => x.Id == schedule.CoursePartId);
            var branch = branches.FirstOrDefault(x => x.Id == schedule.BranchId);
            var subject = subjects.FirstOrDefault(x => x.Id == d.SubjectId);
            var category = categories.FirstOrDefault(p => p.Id == schedule.CategoryId);

            var appointment = appointments.FirstOrDefault(x => x.InstanceId == schedule.InstanceId && x.FacultyId == schedule.FacultyId && x.CollegeId == schedule.CollegeId &&
                                                               x.CourseId == schedule.CourseId && x.CoursePartId == schedule.CoursePartId &&
                                                               x.CategoryId == categoryId &&
                                                               x.SubjectId == d.SubjectId) ?? new Appointment();

            var reportModel = new ReportModel();
            // Fill Header
            FillReportHeader(reportModel, appointment, instance, faculty, college, course,
                coursePart, branch, subject, category);
            // Fill Schedule details
            FillScheduleInfo(reportModel, d, instance);

            // Fill Details
            FillReportBillModel(reportModel, appointment.AppointmentBillDetails.FirstOrDefault());

            reportModel.SmsCount = appointment.AppointmentDetails.Max(x => x.SmsCount);
            reportModel.EmailCount = appointment.AppointmentDetails.Max(x => x.EmailCount);
            reportModel.EmailDate = appointment.AppointmentDetails.Max(x => x.EmailDate);

            reportModel.CollegeEmailId = college?.Email ?? string.Empty;

            return reportModel;
        }).ToList();

        return dataSource.Where(p => null != p);
    }

    private Expression<Func<Appointment, bool>> GetAppointmentPredicate(Appointment appointment, List<int> subjectIds = default)
    {
        Expression<Func<Appointment, bool>> predicate = p =>
            p.InstanceId == appointment.InstanceId;// && p.AppointmentDetails.Any(d => d.IsPaperSetter);
        if ((appointment.FacultyId ?? 0) > 0)
            predicate = predicate.And(s => s.FacultyId == appointment.FacultyId);
        if ((appointment.CollegeId ?? 0) > 0)
            predicate = predicate.And(s => s.CollegeId == appointment.CollegeId);
        if ((appointment.CourseId ?? 0) > 0)
            predicate = predicate.And(s => s.CourseId == appointment.CourseId);
        if ((appointment.CoursePartId ?? 0) > 0)
            predicate = predicate.And(s => s.CoursePartId == appointment.CoursePartId);
        if ((appointment.BranchId ?? 0) > 0)
            predicate = predicate.And(s => s.BranchId == appointment.BranchId);

        if (subjectIds is { Count: > 0 })
            predicate = predicate.And(s => subjectIds.Contains(s.SubjectId ?? 0));
        else if ((appointment.SubjectId ?? 0) > 0)
            predicate = predicate.And(s => s.SubjectId == appointment.SubjectId);

        if ((appointment.CategoryId ?? 0) > 0)
            predicate = predicate.And(s => s.CategoryId == appointment.CategoryId);

        return predicate;
    }

    private List<Appointment> GetAppointments(Appointment appointment, List<int> subjectIds = default)
    {
        var predicate = GetAppointmentPredicate(appointment, subjectIds);
        var appointments = Get(predicate, p => p).ToList();

        /*if (appointments.Count <= 0)
            throw new Exception("No appointments to send mail");*/

        return appointments;
    }

    public List<Schedule> GetSchedules(Appointment appointment)
    {
        var scheduleService = Bootstrapper.Bootstrapper.Get<IScheduleService>();
        Expression<Func<Schedule, bool>> schedulePredicate = p => p.InstanceId == appointment.InstanceId;
        if ((appointment.FacultyId ?? 0) > 0)
            schedulePredicate = schedulePredicate.And(s => s.FacultyId == appointment.FacultyId);
        if ((appointment.CollegeId ?? 0) > 0)
            schedulePredicate = schedulePredicate.And(s => s.CollegeId == appointment.CollegeId);
        if ((appointment.CourseId ?? 0) > 0)
            schedulePredicate = schedulePredicate.And(s => s.CourseId == appointment.CourseId);
        if ((appointment.CoursePartId ?? 0) > 0)
            schedulePredicate = schedulePredicate.And(s => s.CoursePartId == appointment.CoursePartId);
        if ((appointment.BranchId ?? 0) > 0)
            schedulePredicate = schedulePredicate.And(s => s.BranchId == appointment.BranchId);
        if ((appointment.SubjectId ?? 0) > 0)
            schedulePredicate = schedulePredicate.And(s => s.ScheduleDetails.Any(d => d.SubjectId == appointment.SubjectId));
        if ((appointment.CategoryId ?? 0) > 0)
            schedulePredicate = schedulePredicate.And(s => s.CategoryId == appointment.CategoryId);

        var schedules = scheduleService.Get(schedulePredicate, p => p).ToList();

        return schedules;
    }

    #endregion

    #region -- Public Methods --
    public void ValidateReportHeader(Appointment appointment)
    {
        if (appointment.InstanceId.ToInt() <= 0)
            throw new Exception("Invalid instance / session.");
    }

    public void ValidateHeader(Appointment appointment)
    {
        if (appointment.InstanceId.ToInt() <= 0)
            throw new Exception("Invalid instance / session.");
        if (appointment.CollegeId.ToInt() <= 0)
            throw new Exception("Invalid College.");
        if (appointment.CourseId.ToInt() <= 0)
            throw new Exception("Invalid Course.");
        if (appointment.CoursePartId.ToInt() <= 0)
            throw new Exception("Invalid Course Part.");
        if (appointment.CategoryId.ToInt() <= 0)
            throw new Exception("Invalid Subject Category.");
        if (appointment.SubjectId.ToInt() <= 0)
            throw new Exception("Invalid Subject.");
    }

    public void ValidateEmailHeader(Appointment appointment)
    {
        if (appointment.InstanceId.ToInt() <= 0)
            throw new Exception("Invalid instance / session.");
        if (appointment.CollegeId.ToInt() <= 0)
            throw new Exception("Invalid College.");
        if (appointment.CourseId.ToInt() <= 0)
            throw new Exception("Invalid Course.");
        if (appointment.CoursePartId.ToInt() <= 0)
            throw new Exception("Invalid Course Part.");
        if (appointment.CategoryId.ToInt() <= 0)
            throw new Exception("Invalid Subject Category.");
    }

    public void ValidateFields(Appointment appointment)
    {
        // Validate Header  
        ValidateHeader(appointment);

        if (appointment.AppointmentDetails.Count <= 0)
            throw new Exception("No rows in appointment.");
        if (appointment.AppointmentDetails.All(d => null == d.StaffId))
            throw new Exception("All rows are blank.");
    }

    public Appointment GetExisting(Appointment appointment)
    {
        return FirstOrDefault(GetAppointmentPredicate(appointment), a => a);
    }

    public IEnumerable<ReportModel> GetData(Appointment appointment, bool onlyInternal)
    {
        var instanceId = appointment.InstanceId ?? 0;
        var categoryId = appointment.CategoryId ?? 0;
        var facultyIds = new List<int> { appointment.FacultyId ?? 0 };
        var collegeIds = new List<int> { appointment.CollegeId ?? 0 };
        var courseIds = new List<int> { appointment.CourseId ?? 0 };
        var coursePartIds = new List<int> { appointment.CoursePartId ?? 0 };

        var appointments = Get(p =>
            p.InstanceId == instanceId && facultyIds.Contains(p.FacultyId ?? 0) &&
            collegeIds.Contains(p.CollegeId ?? 0) && courseIds.Contains(p.CourseId ?? 0) &&
            coursePartIds.Contains(p.CoursePartId ?? 0) /*&&
            p.AppointmentDetails.Any(d => d.IsPaperSetter)*/,
                p => p).ToList();
        if ((appointment.BranchId ?? 0) > 0)
            appointments = appointments.Where(p => p.BranchId == appointment.BranchId).ToList();
        if ((appointment.CategoryId ?? 0) > 0)
            appointments = appointments.Where(p => p.CategoryId == appointment.CategoryId).ToList();

        var scheduleService = Bootstrapper.Bootstrapper.Get<IScheduleService>();
        var schedules = scheduleService.Get(p =>
                p.InstanceId == instanceId && facultyIds.Contains(p.FacultyId ?? 0) &&
                collegeIds.Contains(p.CollegeId ?? 0) && courseIds.Contains(p.CourseId ?? 0) &&
                coursePartIds.Contains(p.CoursePartId ?? 0) &&
                p.CategoryId == categoryId, p => p).ToList();
        if ((appointment.BranchId ?? 0) > 0)
            schedules = schedules.Where(p => p.BranchId == appointment.BranchId).ToList();

        return GetData(appointments, schedules, onlyInternal, appointment.BranchId);
    }

    public IEnumerable<ReportModel> GetReportDataFromAppointment(Appointment appointment, bool onlyInternal)
    {
        var appointments = GetAppointments(appointment);
        var schedules = GetSchedules(appointment);

        return GetData(appointments, schedules, onlyInternal, appointment.BranchId);
    }

    public IEnumerable<ReportModel> GetScheduledExaminersReportData(Appointment appointment)
    {
        var schedules = GetScheduledExaminerSchedules(appointment);
        var scheduledSubjectIds = schedules
            .SelectMany(s => s.ScheduleDetails ?? new List<ScheduleDetail>())
            .Where(d => d.FromDate != null && (d.SubjectId ?? 0) > 0)
            .Select(d => d.SubjectId ?? 0)
            .Distinct()
            .ToList();

        if (scheduledSubjectIds.Count == 0)
            return Enumerable.Empty<ReportModel>();

        var predicate = GetAppointmentPredicate(appointment, scheduledSubjectIds);
        var appointments = GetQuery()
            .AsExpandable()
            .AsNoTracking()
            .Include(nameof(Appointment.AppointmentDetails))
            .Where(predicate)
            .ToList();

        // GetQuery does not apply constructor Includes. Replace bill collections so
        // GetData cannot lazy-load AppointmentBillDetails for the whole instance.
        foreach (var apt in appointments)
            apt.AppointmentBillDetails = new List<AppointmentBillDetail>();

        var lastBillBySubject = GetLastBillDatesForScheduledAppointments(appointments);

        var dataSource = GetData(appointments, schedules, false, appointment.BranchId,
                fillRemunerationAndBills: false, slimMasterLookups: true)
            .Where(x => x.MeetingDate != null)
            .DistinctBy(x => new { CategoryId = x.Category.Id, SubjectId = x.Subject.Id, x.StaffId })
            .OrderBy(x => x.Subject.Id)
            .ToList();

        foreach (var group in dataSource.GroupBy(x => x.Subject?.Id))
        {
            DateTime? lastBillDate = null;
            if (group.Key.HasValue)
                lastBillBySubject.TryGetValue(group.Key.Value, out lastBillDate);
            foreach (var row in group)
            {
                row.BillModel ??= new ReportBillModel();
                row.BillModel.BillDate = lastBillDate;
            }
        }

        return dataSource;
    }

    private List<Schedule> GetScheduledExaminerSchedules(Appointment appointment)
    {
        var scheduleService = Bootstrapper.Bootstrapper.Get<IScheduleService>();
        Expression<Func<Schedule, bool>> schedulePredicate = p => p.InstanceId == appointment.InstanceId;
        if ((appointment.FacultyId ?? 0) > 0)
            schedulePredicate = schedulePredicate.And(s => s.FacultyId == appointment.FacultyId);
        if ((appointment.CollegeId ?? 0) > 0)
            schedulePredicate = schedulePredicate.And(s => s.CollegeId == appointment.CollegeId);
        if ((appointment.CourseId ?? 0) > 0)
            schedulePredicate = schedulePredicate.And(s => s.CourseId == appointment.CourseId);
        if ((appointment.CoursePartId ?? 0) > 0)
            schedulePredicate = schedulePredicate.And(s => s.CoursePartId == appointment.CoursePartId);
        if ((appointment.BranchId ?? 0) > 0)
            schedulePredicate = schedulePredicate.And(s => s.BranchId == appointment.BranchId);
        if ((appointment.SubjectId ?? 0) > 0)
            schedulePredicate = schedulePredicate.And(s => s.ScheduleDetails.Any(d => d.SubjectId == appointment.SubjectId));
        if ((appointment.CategoryId ?? 0) > 0)
            schedulePredicate = schedulePredicate.And(s => s.CategoryId == appointment.CategoryId);

        var rows = scheduleService.GetQuery()
            .AsExpandable()
            .AsNoTracking()
            .Where(schedulePredicate)
            .SelectMany(s => s.ScheduleDetails
                .Where(d => d.FromDate != null && (d.SubjectId ?? 0) > 0)
                .Select(d => new { Schedule = s, Detail = d }))
            .ToList();

        return rows
            .GroupBy(x => x.Schedule.Id)
            .Select(g =>
            {
                var schedule = g.First().Schedule;
                schedule.ScheduleDetails = g.Select(x => x.Detail).ToList();
                return schedule;
            })
            .ToList();
    }

    private Dictionary<int, DateTime?> GetLastBillDatesForScheduledAppointments(List<Appointment> appointments)
    {
        var lastBillBySubject = new Dictionary<int, DateTime?>();
        var appointmentIds = appointments
            .Select(a => a.Id ?? 0)
            .Where(id => id > 0)
            .Distinct()
            .ToList();
        if (appointmentIds.Count == 0)
            return lastBillBySubject;

        const int batchSize = 1000;
        foreach (var batch in appointmentIds.Batch(batchSize))
        {
            var ids = batch.ToList();
            var chunk = (
                    from appointment in GetQuery().AsNoTracking()
                    where ids.Contains(appointment.Id ?? 0)
                    from bill in appointment.AppointmentBillDetails
                    where bill.BillDate != null
                    from detail in appointment.AppointmentDetails
                    where detail.IsPaperSetter && detail.StaffId == bill.StaffId
                    group bill.BillDate by appointment.SubjectId
                    into g
                    select new { SubjectId = g.Key, LastBillDate = g.Max() })
                .ToList();

            foreach (var row in chunk)
            {
                if (row.LastBillDate == null || !row.SubjectId.HasValue)
                    continue;
                if (!lastBillBySubject.TryGetValue(row.SubjectId.Value, out var existing) ||
                    row.LastBillDate > existing)
                    lastBillBySubject[row.SubjectId.Value] = row.LastBillDate;
            }
        }

        return lastBillBySubject;
    }

    public IEnumerable<ReportModel> GetReportDataFromSchedule(Appointment appointment, bool onlyInternal)
    {
        var schedules = GetSchedules(appointment);

        var subjectIds = schedules.SelectMany(p => p.ScheduleDetails, (_, d) => d.SubjectId ?? 0).Distinct().ToList();
        if (subjectIds.Count <= 0)
            throw new Exception("No subjects found in schedule.");
        var categoryIds = schedules.Select(p => p.CategoryId).Distinct().ToList();
        LogHandler.LogInfo($"Schedule Count : {schedules.Count}, Subject Count : {subjectIds.Count}, " +
                           $"Categories : {string.Join(",", categoryIds)}");

        var appointments = GetAppointments(appointment, subjectIds);

        LogHandler.LogInfo($"Appointment Count : {schedules.Count}, Subject Count : {subjectIds.Count}, " +
                           $"Categories : {string.Join(",", categoryIds)}");

        return GetScheduleData(schedules, appointments);
    }

    public IEnumerable<ReportModel> GetData(List<Appointment> appointments,
        List<Schedule> schedules, bool onlyInternal, int? branchFilterId = null,
        bool fillRemunerationAndBills = true, bool slimMasterLookups = false)
    {
        if ((branchFilterId ?? 0) > 0)
        {
            appointments = appointments.Where(p => p.BranchId == branchFilterId).ToList();
            schedules = schedules.Where(p => p.BranchId == branchFilterId).ToList();
        }

        var instanceId = HttpContext.Current.Session[ModelConstants.InstanceId]?.ToInt();

        var appointmentDetails = appointments.SelectMany(p => p.AppointmentDetails.Where(d =>
            d.IsPaperSetter), (_, d) => d).ToList();
        if (onlyInternal)
            appointmentDetails = appointmentDetails.Where(d => d.IsInternal == true).ToList();

        var facultyIds = appointments.Select(p => p.FacultyId ?? 0).Distinct().ToList();
        var collegeIds = appointments.Select(p => p.CollegeId ?? 0).Distinct().ToList();
        var courseIds = appointments.Select(p => p.CourseId ?? 0).Distinct().ToList();
        var coursePartIds = appointments.Select(p => p.CoursePartId ?? 0).Distinct().ToList();
        var branchIds = appointments.Select(p => p.BranchId ?? 0).Distinct().ToList();
        var subjectIds = appointments.Select(p => p.SubjectId ?? 0).Distinct().ToList();

        var staffIds = appointmentDetails.Select(d => d.StaffId).Distinct().ToList();
        var staffs = slimMasterLookups
            ? _staffService.GetQuery().AsNoTracking()
                .Where(p => staffIds.Contains(p.Id) && p.Status != StatusConstants.Closed)
                .ToList()
            : _staffService.Get(p => staffIds.Contains(p.Id) &&
                p.Status != StatusConstants.Closed, p => p).ToList();

        var instance = _instanceService.GetById(instanceId);
        var faculties = slimMasterLookups
            ? _facultyService.GetQuery().AsNoTracking().Where(p => facultyIds.Contains(p.Id ?? 0)).ToList()
            : _facultyService.Get(p => facultyIds.Contains(p.Id ?? 0), p => p).ToList();
        var colleges = slimMasterLookups
            ? _collegeService.GetQuery().AsNoTracking().Where(p => collegeIds.Contains(p.Id ?? 0)).ToList()
            : _collegeService.Get(p => collegeIds.Contains(p.Id ?? 0), p => p).ToList();
        var courses = slimMasterLookups
            ? _courseService.GetQuery().AsNoTracking().Where(p => courseIds.Contains(p.Id ?? 0)).ToList()
            : _courseService.Get(p => courseIds.Contains(p.Id ?? 0), p => p).ToList();
        var courseParts = _coursePartService.GetViewModelList(p => coursePartIds.Contains(p.Id ?? 0)).ToList();
        var branches = _branchService.GetViewModelList(p => branchIds.Contains(p.Id ?? 0)).ToList();
        var categoryIds = appointments.Select(d => d.CategoryId).Distinct().ToList();
        var categories = slimMasterLookups
            ? _categoryService.GetQuery().AsNoTracking().Where(p => categoryIds.Contains(p.Id)).ToList()
            : _categoryService.Get(p => categoryIds.Contains(p.Id), p => p).ToList();

        var designationIds = staffs.Select(d => d.DesignationId).Distinct().ToList();
        var designations = _miscMasterService.GetViewModelList(p =>
            p.MiscType == MiscConstants.Designation && designationIds.Contains(p.Id));
        var departmentIds = staffs.Select(d => d.DepartmentId).Distinct().ToList();
        var departments = _miscMasterService.GetViewModelList(p =>
            p.MiscType == MiscConstants.Department && departmentIds.Contains(p.Id));

        var remunerations = fillRemunerationAndBills
            ? _remunerationService.Get(p =>
                    p.InstanceId == instanceId && facultyIds.Contains(p.FacultyId ?? 0) &&
                    collegeIds.Contains(p.CollegeId ?? 0) && courseIds.Contains(p.CourseId ?? 0), p => p)
                .ToList()
            : new List<Remuneration>();

        var subjects = slimMasterLookups
            ? _subjectService.GetQuery().AsNoTracking().Where(p => subjectIds.Contains(p.Id ?? 0)).ToList()
            : _subjectService.Get(p => subjectIds.Contains(p.Id ?? 0), p => p).ToList();

        var appointmentById = ToLookup(appointments, x => x.Id);
        var facultyById = ToLookup(faculties, x => x.Id);
        var collegeById = ToLookup(colleges, x => x.Id);
        var courseById = ToLookup(courses, x => x.Id);
        var coursePartById = ToLookup(courseParts, x => x.Id);
        var branchById = ToLookup(branches, x => x.Id);
        var subjectById = ToLookup(subjects, x => x.Id);
        var staffById = ToLookup(staffs, x => x.Id);
        var categoryById = ToLookup(categories, x => x.Id);
        var designationById = ToLookup(designations, x => x.Id);
        var departmentById = ToLookup(departments, x => x.Id);
        var scheduleByKey = schedules
            .GroupBy(x => (
                x.InstanceId.ToInt(),
                x.FacultyId.ToInt(),
                x.CollegeId.ToInt(),
                x.CourseId.ToInt(),
                x.CoursePartId.ToInt(),
                x.CategoryId.ToInt(),
                x.BranchId.ToInt()))
            .ToDictionary(g => g.Key, g => g.First());

        var dataSource = appointmentDetails.Select(d =>
        {
            var appointment = GetLookup(appointmentById, d.AppointmentId);
            if (appointment == null)
                return null;

            var faculty = GetLookup(facultyById, appointment.FacultyId);
            var college = GetLookup(collegeById, appointment.CollegeId);
            var course = GetLookup(courseById, appointment.CourseId);
            var coursePart = GetLookup(coursePartById, appointment.CoursePartId);
            var branch = GetLookup(branchById, appointment.BranchId);
            var subject = GetLookup(subjectById, appointment.SubjectId);
            var staff = GetLookup(staffById, d.StaffId);
            if (staff == null)
                return null;
            var category = GetLookup(categoryById, appointment.CategoryId);

            scheduleByKey.TryGetValue((
                appointment.InstanceId.ToInt(),
                appointment.FacultyId.ToInt(),
                appointment.CollegeId.ToInt(),
                appointment.CourseId.ToInt(),
                appointment.CoursePartId.ToInt(),
                appointment.CategoryId.ToInt(),
                appointment.BranchId.ToInt()), out var schedule);

            var scheduleDetail = schedule?.ScheduleDetails?.FirstOrDefault(x => x.SubjectId == appointment.SubjectId);

            var designation = GetLookup(designationById, staff.DesignationId);
            var department = GetLookup(departmentById, staff.DepartmentId);

            var reportModel = new ReportModel
            {
                Appointment = appointment,
                Schedule = schedule
            };

            FillReportHeader(reportModel, appointment, instance, faculty, college, course,
                coursePart, branch, subject, category);
            FillScheduleInfo(reportModel, scheduleDetail, instance);
            FillStaffInfo(reportModel, d, college, staff,
                designation?.Name, department?.Name);

            if (fillRemunerationAndBills)
            {
                var appointmentBillDetail = appointment.AppointmentBillDetails?.FirstOrDefault(x =>
                    x.AppointmentId == d.AppointmentId && x.StaffId == d.StaffId);
                var remuneration = remunerations.FirstOrDefault(x =>
                    x.FacultyId == appointment.FacultyId && x.CollegeId == appointment.CollegeId &&
                    x.CourseId == appointment.CourseId);
                var remunerationDetail = remuneration?.RemunerationDetails.FirstOrDefault(x =>
                    x.CoursePartId == appointment.CoursePartId);

                FillReportBillModel(reportModel, appointmentBillDetail);
                FillRemunerationInfo(reportModel.BillModel, remunerationDetail, appointmentBillDetail);
            }

            return reportModel;
        }).ToList();

        return dataSource.Where(p => null != p);
    }

    private static Dictionary<int, T> ToLookup<T>(IEnumerable<T> items, Func<T, int?> keySelector)
        where T : class
    {
        return items
            .Where(x => x != null && keySelector(x).HasValue)
            .GroupBy(x => keySelector(x).Value)
            .ToDictionary(g => g.Key, g => g.First());
    }

    private static Dictionary<int, T> ToLookup<T>(IEnumerable<T> items, Func<T, int> keySelector)
        where T : class
    {
        return ToLookup(items, x => (int?)keySelector(x));
    }

    private static T GetLookup<T>(Dictionary<int, T> lookup, int? key)
        where T : class
    {
        if (!key.HasValue)
            return null;
        return lookup.TryGetValue(key.Value, out var value) ? value : null;
    }

    public IEnumerable<EvaluationDto> GetEvaluationReport(Appointment appointment)
    {
        var predicate = GetAppointmentPredicate(appointment);
        var query = GetQuery().Include(nameof(Appointment.AppointmentDetails)).Where(predicate) as IEnumerable<Appointment>;
        var dtos = from apt in query
                   from detail in apt.AppointmentDetails
                   where detail.IsPaperSetter || detail.IsModerator || detail.IsManuscript || detail.IsChairman
                   join faculty in _facultyService.GetQuery() on apt.FacultyId equals faculty.Id into facultyGroup
                   from faculty in facultyGroup.DefaultIfEmpty()
                   join college in _collegeService.GetQuery() on apt.CollegeId equals college.Id into collegeGroup
                   from college in collegeGroup.DefaultIfEmpty()
                   join course in _courseService.GetQuery() on apt.CourseId equals course.Id into courseGroup
                   from course in courseGroup.DefaultIfEmpty()
                   join coursePart in _coursePartService.GetQuery() on apt.CoursePartId equals coursePart.Id into coursePartGroup
                   from coursePart in coursePartGroup.DefaultIfEmpty()
                   join subject in _subjectService.GetQuery() on apt.SubjectId equals subject.Id into subjectGroup
                   from subject in subjectGroup.DefaultIfEmpty()
                   join staff in _staffService.GetQuery() on detail.StaffId equals staff.Id into staffGroup
                   from staff in staffGroup.DefaultIfEmpty()
                   select new EvaluationDto
                   {
                       FacultyName = faculty != null ? faculty.Name : string.Empty,
                       StaffId = staff.Id ?? 0,
                       StaffName = staff.Name,
                       ExaminerType = detail.IsChairman ? "Chairman" : "Paper Setter",
                       MobileNo = staff.Mobile,
                       EmailId = staff.Email,
                       CollegeName = college != null ? college.Name : string.Empty,
                       CourseCode = course.Id.ToString(),
                       CourseName = course != null ? course.Name : string.Empty,
                       CoursePartName = coursePart != null ? coursePart.Name : string.Empty,
                       SubjectCode = subject.Code,
                       SubjectName = subject != null ? subject.Name : string.Empty,
                   };

        return dtos;
    }

    public Appointment GetStaffs(Appointment appointment)
    {
        // Validate Header
        ValidateHeader(appointment);
        appointment.AppointmentDetails.Clear();

        appointment = GetExisting(appointment) ?? appointment;

        // Get staffs
        var staffs = _staffService.Get(p => p.StaffSubjectDetails.Any(m =>
                m.CollegeId == appointment.CollegeId && m.SubjectId == appointment.SubjectId &&
                p.Status != StatusConstants.Closed), p => p).ToList();

        foreach (var staff in staffs)
        {
            var staffSubjectDetail = staff.StaffSubjectDetails.FirstOrDefault(d => d.CollegeId == appointment.CollegeId &&
                d.SubjectId == appointment.SubjectId);
            if (null == staffSubjectDetail)
                continue;

            var appointmentDetail = appointment.AppointmentDetails.FirstOrDefault(a => a.StaffId == staff.Id);
            if (null != appointmentDetail)
            {
                appointmentDetail.StaffName = $"{staff.Salutation} {staff.Name}";
                appointmentDetail.IsInternal = staffSubjectDetail.IsInternal;
                appointmentDetail.IsBarred = staffSubjectDetail.IsBarred;
                appointmentDetail.EmailId = staff.Email;
                appointmentDetail.MobileNo = staff.Mobile;
                appointmentDetail.MissingStaffSubject = false;

                if (null == appointmentDetail.NoOfAttempts || (appointmentDetail.NoOfAttempts <= 0 &&
                                                               (appointmentDetail.IsPaperSetter)))
                    appointmentDetail.NoOfAttempts = 1;

                continue;
            }

            appointment.AppointmentDetails.Add(new AppointmentDetail
            {
                StaffId = staff.Id,
                StaffName = $"{staff.Salutation} {staff.Name}",
                IsInternal = staffSubjectDetail.IsInternal,
                IsBarred = staffSubjectDetail.IsBarred,
                EmailId = staff.Email,
                MobileNo = staff.Mobile,
                MissingStaffSubject = false,
                NoOfAttempts = 0
            });
        }

        var staffIds = staffs.Select(p => p.Id).ToList();

        // Keep appointed staff who lack StaffSubject; flag them for confirmation
        var orphanDetails = appointment.AppointmentDetails
            .Where(d => d.StaffId.HasValue && !staffIds.Contains(d.StaffId))
            .ToList();

        if (orphanDetails.Count > 0)
        {
            var orphanStaffIds = orphanDetails.Select(d => d.StaffId).Distinct().ToList();
            var orphanStaffs = _staffService.Get(p => orphanStaffIds.Contains(p.Id) &&
                                                     p.Status != StatusConstants.Closed, p => p)
                .Where(s => s.Id.HasValue)
                .ToDictionary(s => s.Id.Value);

            foreach (var detail in orphanDetails)
            {
                if (!detail.StaffId.HasValue ||
                    !orphanStaffs.TryGetValue(detail.StaffId.Value, out var staff))
                {
                    appointment.AppointmentDetails.Remove(detail);
                    continue;
                }

                detail.StaffName = $"{staff.Salutation} {staff.Name}";
                detail.EmailId = staff.Email;
                detail.MobileNo = staff.Mobile;
                detail.MissingStaffSubject = true;
            }
        }

        return appointment;
    }

    public bool AddStaffSubject(int staffId, int facultyId, int collegeId, int courseId, int coursePartId,
        int subjectId, bool? isInternal = false)
    {
        return _staffService.AddStaffSubject(staffId, facultyId, collegeId, courseId, coursePartId, subjectId,
            isInternal);
    }

    public void Save(Appointment appointment)
    {
        // Validate user input
        ValidateFields(appointment);

        var existing = GetExisting(appointment);
        if (null == existing)
        {
            // Add new appointment
            AddAndSave(appointment);
        }
        else
        {
            // Add existing bill details.
            appointment.AppointmentBillDetails.Clear();
            appointment.AppointmentBillDetails.AddRange(existing.AppointmentBillDetails);

            UpdateAndSave(appointment);
        }

        if (appointment.CategoryId is 58 or 59)
        {
            var persistedAppointment = GetPersistedAppointment(appointment);
            if (persistedAppointment != null)
                _questionAppointmentService.SyncFromPaperAppointment(persistedAppointment);
        }
    }

    public Appointment GetPersistedAppointment(Appointment appointment)
    {
        if (appointment.Id.ToInt() > 0)
            return FirstOrDefault(p => p.Id == appointment.Id, p => p);

        return GetExisting(appointment);
    }

    public void TransferFromInstance(int sourceInstanceId, int targetInstanceId, string userId, InstanceTransferProgress progress)
    {
        const int pageSize = 200;
        const int saveBatchSize = 50;
        const int commandTimeoutSeconds = 300;

        try
        {
            SetCommandTimeout(commandTimeoutSeconds);

            progress.Total = GetQuery().Count(a => a.InstanceId == sourceInstanceId);
            if (progress.Total == 0)
            {
                progress.IsCompleted = true;
                return;
            }

            var existingKeys = new HashSet<string>(
                GetQuery()
                    .Where(a => a.InstanceId == targetInstanceId)
                    .Select(a => new { a.CollegeId, a.CourseId, a.CoursePartId, a.SubjectId, a.CategoryId })
                    .ToList()
                    .Select(k => BuildAppointmentDedupKey(k.CollegeId, k.CourseId, k.CoursePartId, k.SubjectId, k.CategoryId)));

            var pendingBatch = new List<Appointment>();
            var now = DateTime.Now;

            for (var skip = 0; ; skip += pageSize)
            {
                if (progress.IsCancelled)
                {
                    FlushAppointmentBatch(pendingBatch);
                    progress.IsCompleted = true;
                    progress.ErrorMessage = "Transfer was cancelled by user.";
                    return;
                }

                var batch = GetQuery()
                    .Where(a => a.InstanceId == sourceInstanceId)
                    .Include(nameof(Appointment.AppointmentDetails))
                    .OrderBy(a => a.Id)
                    .Skip(skip)
                    .Take(pageSize)
                    .ToList();

                if (batch.Count == 0)
                    break;

                foreach (var sourceAppointment in batch)
                {
                    if (progress.IsCancelled)
                    {
                        FlushAppointmentBatch(pendingBatch);
                        progress.IsCompleted = true;
                        progress.ErrorMessage = "Transfer was cancelled by user.";
                        return;
                    }

                    progress.Processed++;
                    progress.CurrentItem = GetSubjectDisplayName(sourceAppointment.SubjectId);

                    var dedupKey = BuildAppointmentDedupKey(
                        sourceAppointment.CollegeId,
                        sourceAppointment.CourseId,
                        sourceAppointment.CoursePartId,
                        sourceAppointment.SubjectId,
                        sourceAppointment.CategoryId);

                    if (existingKeys.Contains(dedupKey))
                    {
                        progress.Skipped++;
                        continue;
                    }

                    pendingBatch.Add(MapTransferredAppointment(sourceAppointment, targetInstanceId, userId, now));
                    existingKeys.Add(dedupKey);
                    progress.Transferred++;

                    if (pendingBatch.Count >= saveBatchSize)
                        FlushAppointmentBatch(pendingBatch);
                }
            }

            FlushAppointmentBatch(pendingBatch);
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

    private void FlushAppointmentBatch(List<Appointment> pendingBatch)
    {
        if (pendingBatch.Count == 0)
            return;

        AddRange(pendingBatch);
        PersistChanges();
        pendingBatch.Clear();
    }

    private static string BuildAppointmentDedupKey(int? collegeId, int? courseId, int? coursePartId, int? subjectId, int? categoryId)
    {
        return $"{collegeId ?? 0}|{courseId ?? 0}|{coursePartId ?? 0}|{subjectId ?? 0}|{categoryId ?? 0}";
    }

    private static Appointment MapTransferredAppointment(Appointment source, int targetInstanceId, string userId, DateTime now)
    {
        var newAppointment = new Appointment
        {
            InstanceId = targetInstanceId,
            FacultyId = source.FacultyId,
            CollegeId = source.CollegeId,
            CourseId = source.CourseId,
            CoursePartId = source.CoursePartId,
            CourseTypeId = source.CourseTypeId,
            BranchId = source.BranchId,
            CategoryId = source.CategoryId,
            SubjectId = source.SubjectId,
            Status = source.Status,
            Code = source.Code,
            SerialNo = source.SerialNo,
            CreatedBy = userId,
            CreatedDate = now,
            ModifiedBy = userId,
            ModifiedDate = now,
            AppointmentDetails = new List<AppointmentDetail>()
        };

        if (source.AppointmentDetails == null || !source.AppointmentDetails.Any())
            return newAppointment;

        foreach (var sourceDetail in source.AppointmentDetails)
        {
            newAppointment.AppointmentDetails.Add(new AppointmentDetail
            {
                StaffId = sourceDetail.StaffId,
                IsInternal = sourceDetail.IsInternal,
                IsBarred = sourceDetail.IsBarred,
                IsChairman = sourceDetail.IsChairman,
                IsPaperSetter = sourceDetail.IsPaperSetter,
                IsModerator = sourceDetail.IsModerator,
                IsManuscript = sourceDetail.IsManuscript,
                OriginalId = sourceDetail.OriginalId,
                NoOfAttempts = sourceDetail.NoOfAttempts,
                EmailCount = sourceDetail.EmailCount,
                EmailDate = sourceDetail.EmailDate,
                SmsCount = sourceDetail.SmsCount,
                Status = sourceDetail.Status,
                Code = sourceDetail.Code,
                SerialNo = sourceDetail.SerialNo,
                CreatedBy = userId,
                CreatedDate = now,
                ModifiedBy = userId,
                ModifiedDate = now
            });
        }

        return newAppointment;
    }

    private string GetSubjectDisplayName(int? subjectId)
    {
        if (!subjectId.HasValue || subjectId <= 0)
            return "";

        try
        {
            var subject = _subjectService.GetViewModel(subjectId.Value);
            return subject?.Name ?? $"Subject ID: {subjectId}";
        }
        catch (Exception ex)
        {
            LogHandler.LogError(ex);
            return $"Subject ID: {subjectId}";
        }
    }

    #endregion
}