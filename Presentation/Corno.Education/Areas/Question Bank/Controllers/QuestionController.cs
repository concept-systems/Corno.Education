using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web;
using System.Web.Mvc;
using Corno.Data.Corno;
using Corno.Data.Corno.Masters;
using Corno.Data.Corno.Question_Bank.Dtos;
using Corno.Data.Corno.Question_Bank.Models;
using Corno.Data.ViewModels;
using Corno.Education.Attributes;
using Corno.Education.Controllers;
using Corno.Globals;
using Corno.Globals.Constants;
using Corno.Globals.Enums;
using Corno.Logger;
using Corno.Services.Bootstrapper;
using Corno.Services.Corno.Masters.Interfaces;
using Corno.Services.Corno.Question_Bank.Interfaces;
using DevExpress.XtraPrinting;
using Kendo.Mvc.Extensions;
using Kendo.Mvc.UI;
using Mapster;

namespace Corno.Education.Areas.Question_Bank.Controllers;

[Authorize]
public class QuestionController : CornoController
{
    #region -- Constructors --
    public QuestionController(IQuestionService questionService, IQuestionAppointmentService questionAppointmentService,
        IFacultyService facultyService, ICourseService courseService,
        IMiscMasterService miscMasterService, IPaperService paperService,
        ISubjectService subjectService, IStaffService staffService)
    {
        _miscMasterService = miscMasterService;
        _paperService = paperService;
        _subjectService = subjectService;
        _staffService = staffService;
        _questionService = questionService;
        _questionAppointmentService = questionAppointmentService;
        _facultyService = facultyService;
        _courseService = courseService;

        var viewPath = "~/Areas/question bank/views/Question";
        _createPath = $"{viewPath}/Create.cshtml";
        _editPath = $"{viewPath}/Edit.cshtml";
        _templatePath = $"{viewPath}/View.cshtml";
    }
    #endregion

    #region -- Data Members --

    private readonly IQuestionService _questionService;
    private readonly IQuestionAppointmentService _questionAppointmentService;
    private readonly IFacultyService _facultyService;
    private readonly ICourseService _courseService;
    private readonly IMiscMasterService _miscMasterService;
    private readonly IPaperService _paperService;
    private readonly ISubjectService _subjectService;
    private readonly IStaffService _staffService;

    private readonly string _createPath;
    private readonly string _editPath;
    private readonly string _templatePath;
    #endregion

    #region -- Private Methods --
    private Staff GetStaff()
    {
        var mobile = User.Identity.Name;
        var staff = _staffService.FirstOrDefault(p => p.Mobile == mobile && p.Status == StatusConstants.Active, p => p);
        Session[ModelConstants.Staff] = staff ?? throw new Exception($"No staff found for mobile : {mobile}");
        Session[ModelConstants.StaffId] = staff.Id;
        return staff;
    }

    private static readonly IReadOnlyDictionary<int, string> SubUnitLookup = new Dictionary<int, string>
    {
        { 1, "SubUnit 1" },
        { 2, "SubUnit 2" },
        { 3, "SubUnit 3" },
        { 4, "SubUnit 4" },
        { 5, "SubUnit 5" },
        { 6, "SubUnit 6" },
        { 7, "SubUnit 7" },
        { 8, "SubUnit 8" },
        { 9, "SubUnit 9" },
        { 10, "SubUnit 10" }
    };

    private static string GetSubUnitName(int? subUnitId)
    {
        if (!subUnitId.HasValue)
            return string.Empty;

        return SubUnitLookup.TryGetValue(subUnitId.Value, out var name) ? name : string.Empty;
    }

    private int GetStaffId()
    {
        // Update staff id in session.
        if (Session[ModelConstants.StaffId] is int staffId && (int?)staffId > 0)
            return staffId;

        var staff = GetStaff();
        return staff.Id ?? 0;
    }

    private int? GetLoginAppointmentCategoryId()
    {
        var role = Session[ModelConstants.UserRole] as string;
        if (string.Equals(role, RoleConstants.QuestionSetter, StringComparison.OrdinalIgnoreCase))
            return RoleConstants.QuestionSetterCategoryId;
        if (string.Equals(role, RoleConstants.QuestionModerator, StringComparison.OrdinalIgnoreCase))
            return RoleConstants.QuestionModeratorCategoryId;
        return null;
    }

    private static bool MatchesStaffAppointmentDetail(QuestionAppointmentDetail detail, int staffId, int? categoryId)
    {
        if (detail == null || detail.StaffId != staffId)
            return false;
        if (!categoryId.HasValue)
            return true;
        if (categoryId == RoleConstants.QuestionSetterCategoryId)
            return detail.IsSetter;
        if (categoryId == RoleConstants.QuestionModeratorCategoryId)
            return detail.IsModerator;
        return true;
    }

    private static string ToGridPreview(string html, int maxLength = 250)
    {
        if (string.IsNullOrWhiteSpace(html))
            return string.Empty;

        var plain = Regex.Replace(html, "<.*?>", " ");
        plain = HttpUtility.HtmlDecode(plain) ?? string.Empty;
        plain = Regex.Replace(plain, @"\s+", " ").Trim();
        if (plain.Length <= maxLength)
            return plain;
        return plain.Substring(0, maxLength) + "...";
    }

    private Subject GetSubject(int subjectId)
    {
        // Update staff id in session.
        if (Session[ModelConstants.Subject] is Subject subject && subject.Id == subjectId)
            return subject;
        subject = _subjectService.GetById(subjectId);
        Session[ModelConstants.Subject] = subject ?? throw new Exception($"No subject found for mobile : {subjectId}");
        Session[ModelConstants.SubjectId] = subject.Id;
        return subject;
    }
    #endregion

    #region -- Actions --
    [Authorize]
    public ActionResult Index()
    {
        return View(new Question());
    }

    [Authorize]
    public ActionResult Create(int? facultyId, int? courseId, int? coursePartId, int? subjectId,
        int? paperCategoryId)
    {
        try
        {
            var staff = GetStaff();
            var staffDetail = staff?.StaffSubjectDetails.FirstOrDefault(d => d.SubjectId == subjectId);
            var question = null == staffDetail ? new Question() : staffDetail.Adapt<Question>();
            question.FacultyId = facultyId;
            question.CourseId = courseId;
            question.CoursePartId = coursePartId;
            question.SubjectId = subjectId;
            question.PaperCategoryId = paperCategoryId;
            var subject = GetSubject(question.SubjectId ?? 0);
            question.SubjectName = $"({subject?.Code}) {subject?.Name}";

            /*var structureService = Bootstrapper.Get<IStructureService>();
            var structure = structureService.FirstOrDefault(p => p.SubjectId == subjectId && p.PaperCategoryId == paperCategoryId,
                p => p);
            question.Marks = structure.MaxMarks;*/

            return View(_createPath, question);
        }
        catch (Exception exception)
        {
            HandleControllerException(exception);
        }
        return View(_createPath, new Question());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize]
    [ValidateInput(false)]
    [MultipleButton(Name = "action", Argument = "Create")]
    public ActionResult Create(Question question)
    {
        if (!ModelState.IsValid)
            return View(_createPath, question);

        try
        {
            var staffId = GetStaffId();
            if (HttpContext.Session[User.Identity.Name] is not SessionData sessionData)
                throw new Exception("Invalid session data");

            question.InstanceId = sessionData.InstanceId;
            _questionService.SaveQuestion(question, staffId, sessionData.InstanceId, isEdit: false);

            TempData["Success"] = "Saved successfully.";

            ModelState.Clear();

            var newQuestion = new Question
            {
                FacultyId = question.FacultyId,
                CourseId = question.CourseId,
                CoursePartId = question.CoursePartId,
                SubjectId = question.SubjectId,
                PaperCategoryId = question.PaperCategoryId,
                ChapterId = question.ChapterId,
                QuestionTypeId = question.QuestionTypeId,
            };
            return View(_createPath, newQuestion);
        }
        catch (Exception exception)
        {
            TempData["Error"] = exception.Message;
            HandleControllerException(exception);
        }
        return View(_createPath, question);
    }

    [Authorize]
    public ActionResult Edit(int id)
    {
        var question = _questionService.GetById(id);
        var subject = GetSubject(question.SubjectId ?? 0);
        question.SubjectName = $"({subject?.Code}) {subject?.Name}";

        return View(_editPath, question);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize]
    [ValidateInput(false)]
    [MultipleButton(Name = "action", Argument = "Edit")]
    public ActionResult Edit(Question question)
    {
        if (!ModelState.IsValid)
            return View(_editPath, question);

        try
        {
            var staffId = GetStaffId();
            if (HttpContext.Session[User.Identity.Name] is not SessionData sessionData)
                throw new Exception("Invalid session data");

            question.InstanceId = sessionData.InstanceId;
            _questionService.SaveQuestion(question, staffId, sessionData.InstanceId, isEdit: true);

            TempData["Success"] = "Saved successfully.";

            ModelState.Clear();
            return RedirectToAction("Create", "Question", new
            {
                area = "Question Bank",
                facultyId = question.FacultyId,
                courseId = question.CourseId,
                coursePartId = question.CoursePartId,
                subjectId = question.SubjectId,
                paperCategoryId = question.PaperCategoryId
            });
        }
        catch (Exception exception)
        {
            TempData["Error"] = exception.Message;
            HandleControllerException(exception);
        }
        return View(_editPath, question);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize]
    [ValidateInput(false)]
    [MultipleButton(Name = "action", Argument = "Accept")]
    public ActionResult Accept(Question question)
    {
        if (!ModelState.IsValid)
            return View(_editPath, question);

        try
        {
            // Add or update Structure
            _questionService.Accept(question);

            TempData["Success"] = "Accepted successfully.";

            ModelState.Clear();
            return RedirectToAction("Index", "Question", new { area = "Question Bank" });
        }
        catch (Exception exception)
        {
            HandleControllerException(exception);
        }
        return View(_editPath, question);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize]
    [ValidateInput(false)]
    [MultipleButton(Name = "action", Argument = "Reject")]
    public ActionResult Reject(Question question)
    {
        if (!ModelState.IsValid)
            return View(_editPath, question);

        try
        {
            // Add or update Structure
            _questionService.Reject(question);

            TempData["Success"] = "Rejected successfully.";

            ModelState.Clear();
            return RedirectToAction("Index", "Question", new { area = "Question Bank" });
        }
        catch (Exception exception)
        {
            HandleControllerException(exception);
        }
        return View(_editPath, question);
    }

    public ActionResult GetQuestionTypeDtos([DataSourceRequest] DataSourceRequest request,
        int? subjectId, int paperCategoryId)
    {
        try
        {
            var staffId = GetStaffId();
            if (HttpContext.Session[User.Identity.Name] is not SessionData sessionData)
                throw new Exception("Invalid session data");

            var categoryId = GetLoginAppointmentCategoryId();
            var appointment = _questionAppointmentService.FirstOrDefault(
                p => p.InstanceId == sessionData.InstanceId && p.SubjectId == subjectId &&
                     (!categoryId.HasValue || p.CategoryId == categoryId) &&
                     p.QuestionAppointmentDetails.Any(d =>
                         d.StaffId == staffId &&
                         (!categoryId.HasValue ||
                          (categoryId == RoleConstants.QuestionSetterCategoryId && d.IsSetter) ||
                          (categoryId == RoleConstants.QuestionModeratorCategoryId && d.IsModerator))),
                p => p);
            if (appointment == null)
                throw new Exception($"No appointment found for subjectId: {subjectId} and staffId: {staffId}");

            // Get structure for per-chapter breakdown
            var structureService = Bootstrapper.Get<IStructureService>();
            var structure = structureService.FirstOrDefault(
                p => p.SubjectId == subjectId && p.PaperCategoryId == paperCategoryId, p => p);

            // Get subject with chapter details
            var subject = GetSubject(subjectId ?? 0);
            var chapters = subject?.SubjectChapterDetails ?? [];

            var completedCounts = _questionService.Get(
                    q => q.InstanceId == sessionData.InstanceId &&
                         q.StaffId == staffId &&
                         q.SubjectId == subjectId &&
                         q.PaperCategoryId == paperCategoryId,
                    q => new { q.QuestionTypeId, q.ChapterId })
                .GroupBy(q => new { q.QuestionTypeId, q.ChapterId })
                .Select(g => new { g.Key.QuestionTypeId, g.Key.ChapterId, Count = g.Count() })
                .ToList()
                .ToDictionary(x => (x.QuestionTypeId, x.ChapterId), x => x.Count);

            // Get paper category name
            var paperCategory = _miscMasterService.GetQuery().FirstOrDefault(p => p.Id == paperCategoryId);

            var setsToBeDrawn = appointment?.SetsToBeDrawn ?? 1;
            var allowedQuestionTypeIds = appointment.QuestionAppointmentTypeDetails
                .Where(d => d.StaffId == staffId && d.PaperCategoryId == paperCategoryId)
                .Select(d => d.QuestionTypeId)
                .Where(id => id.HasValue)
                .Select(id => id.Value)
                .Distinct()
                .ToHashSet();

            // Build result by expanding each StructureDetail into per-chapter rows
            var query = (structure?.StructureDetails ?? new List<StructureDetail>())
                .Where(d => d.QuestionTypeId.HasValue && allowedQuestionTypeIds.Contains(d.QuestionTypeId.Value))
                .SelectMany(d =>
                {
                    var chapterSerialNos = (d.ChapterNos ?? string.Empty)
                        .Split(',')
                        .Select(s => s.Trim())
                        .Where(s => int.TryParse(s, out _))
                        .Select(int.Parse)
                        .ToList();

                    var chapterGroups = chapterSerialNos
                        .GroupBy(serialNo => serialNo)
                        .Select(group => new { SerialNo = group.Key, Count = group.Count() })
                        .ToList();

                    return chapterGroups.Select(chapterGroup =>
                    {
                        var chapter = chapters.FirstOrDefault(c => c.SerialNo == chapterGroup.SerialNo);
                        var chapterId = chapter?.Id;
                        var completedCount = completedCounts.TryGetValue((d.QuestionTypeId, chapterId), out var count)
                            ? count
                            : 0;

                        return new QuestionAppointmentTypeDetailDto
                        {
                            Id = d.Id ?? 0,
                            PaperCategoryId = paperCategoryId,
                            PaperCategoryName = paperCategory?.Name,
                            QuestionTypeId = d.QuestionTypeId,
                            QuestionTypeName = ((QuestionType)(d.QuestionTypeId ?? 0)).ToString(),
                            ChapterId = chapterId,
                            ChapterName = chapter?.Name ?? $"Unit-{chapterGroup.SerialNo}",
                            QuestionCount = /*(d.NofOptions ?? 0) * */setsToBeDrawn * chapterGroup.Count,
                            CompletedCount = completedCount
                        };
                    });
                })
                .GroupBy(x => new { x.QuestionTypeId, x.ChapterId })
                .Select(g => new QuestionAppointmentTypeDetailDto
                {
                    Id = g.First().Id,
                    PaperCategoryId = g.First().PaperCategoryId,
                    PaperCategoryName = g.First().PaperCategoryName,
                    QuestionTypeId = g.Key.QuestionTypeId,
                    QuestionTypeName = g.First().QuestionTypeName,
                    ChapterId = g.Key.ChapterId,
                    ChapterName = g.First().ChapterName,
                    QuestionCount = g.Sum(x => x.QuestionCount ?? 0),
                    CompletedCount = g.Max(x => x.CompletedCount ?? 0)
                });

            var dataSource = query.ToDataSourceResult(request);

            // Convert to DataSourceResult and return as JSON
            return Json(dataSource, JsonRequestBehavior.AllowGet);
        }
        catch (Exception exception)
        {
            HandleControllerException(exception);
            return Json(ModelState.ToDataSourceResult(), JsonRequestBehavior.AllowGet);
        }
    }

    public ActionResult GetQuestionDtos([DataSourceRequest] DataSourceRequest request, int? subjectId, int? chapterId = null, int? subUnitId = null)
    {
        try
        {
            var staffId = GetStaffId();
            if (HttpContext.Session[User.Identity.Name] is not SessionData sessionData)
                throw new Exception("Invalid session data");

            LogHandler.LogInfo(
                $"[GetQuestionDtos] Started. User='{User.Identity.Name}', StaffId={staffId}, SubjectId={subjectId}, InstanceId={sessionData.InstanceId}");

            var categoryId = GetLoginAppointmentCategoryId();
            var appointment = _questionAppointmentService.FirstOrDefault(
                p => p.InstanceId == sessionData.InstanceId &&
                     p.SubjectId == subjectId &&
                     (!categoryId.HasValue || p.CategoryId == categoryId) &&
                     p.QuestionAppointmentDetails.Any(d =>
                         d.StaffId == staffId &&
                         (!categoryId.HasValue ||
                          (categoryId == RoleConstants.QuestionSetterCategoryId && d.IsSetter) ||
                          (categoryId == RoleConstants.QuestionModeratorCategoryId && d.IsModerator))),
                p => p);

            if (appointment == null)
            {
                LogHandler.LogInfo(
                    $"[GetQuestionDtos] No QuestionAppointment found for StaffId={staffId}, SubjectId={subjectId}, InstanceId={sessionData.InstanceId}");
                throw new Exception($"No appointment found for subjectId: {subjectId} and staffId: {staffId}");
            }

            var appointmentDetail = appointment.QuestionAppointmentDetails
                .FirstOrDefault(d => MatchesStaffAppointmentDetail(d, staffId, categoryId));
            if (appointmentDetail == null)
            {
                LogHandler.LogInfo(
                    $"[GetQuestionDtos] Appointment found (Id={appointment.Id}) but no matching QuestionAppointmentDetail for StaffId={staffId}");
                throw new Exception($"No appointment found for subjectId: {subjectId} and staffId: {staffId}");
            }

            LogHandler.LogInfo(
                $"[GetQuestionDtos] AppointmentId={appointment.Id}, IsSetter={appointmentDetail.IsSetter}, IsChecker={appointmentDetail.IsChecker}, IsModerator={appointmentDetail.IsModerator}");

            var statusList = new List<string>
            {
                StatusConstants.Active,
                StatusConstants.Created,
                StatusConstants.Modified,
                StatusConstants.Used
            };

            if (appointmentDetail.IsSetter)
            {
                statusList =
                [
                    StatusConstants.Active,
                    StatusConstants.Created,
                    StatusConstants.Modified,
                    StatusConstants.Used,
                    StatusConstants.Approved,
                    StatusConstants.Rejected
                ];
            }

            LogHandler.LogInfo(
                $"[GetQuestionDtos] Allowed Statuses: {string.Join(",", statusList)}");

            var query = _questionService.Get(
                q => q.InstanceId == sessionData.InstanceId &&
                     q.StaffId == staffId &&
                     q.SubjectId == subjectId &&
                     statusList.Contains(q.Status) &&
                     (!chapterId.HasValue || q.ChapterId == chapterId) &&
                     (!subUnitId.HasValue || q.SubUnitId == subUnitId),
                q => new QuestionListDto
                {
                    Id = q.Id,
                    Description = q.Description,
                    ModelAnswer = q.ModelAnswer,
                    Date = q.Date,
                    Marks = q.Marks,
                    CoNo = q.CoNo,
                    TaxonomySerialNo = q.TaxonomySerialNo,
                    Status = q.Status,
                    SubUnitId = q.SubUnitId,
                    SubjectId = q.SubjectId,
                    QuestionTypeId = q.QuestionTypeId,
                    ChapterId = q.ChapterId,
                    PaperCategoryId = q.PaperCategoryId,
                    DifficultyLevel = q.DifficultyLevel
                });

            var result = query.ToDataSourceResult(request);
            var pageItems = ((IEnumerable<QuestionListDto>)result.Data).ToList();

            var chapterIds = pageItems.Select(q => q.ChapterId ?? 0).Where(id => id > 0).Distinct().ToList();
            var chapterNames = chapterIds.Count == 0
                ? new Dictionary<int, string>()
                : _subjectService.GetQuery()
                    .Where(s => s.Id == subjectId)
                    .SelectMany(s => s.SubjectChapterDetails)
                    .Where(c => chapterIds.Contains(c.Id ?? 0))
                    .Select(c => new { c.Id, c.Name })
                    .ToList()
                    .ToDictionary(c => c.Id ?? 0, c => c.Name);

            var paperCategoryIds = pageItems.Select(q => q.PaperCategoryId ?? 0).Where(id => id > 0).Distinct().ToList();
            var paperCategoryNames = paperCategoryIds.Count == 0
                ? new Dictionary<int, string>()
                : _miscMasterService.GetQuery()
                    .Where(m => paperCategoryIds.Contains(m.Id ?? 0))
                    .Select(m => new { m.Id, m.Name })
                    .ToList()
                    .ToDictionary(m => m.Id ?? 0, m => m.Name);

            var subjectName = _subjectService.GetQuery()
                .Where(s => s.Id == subjectId)
                .Select(s => s.Name)
                .FirstOrDefault();

            var serialNo = (request.Page - 1) * request.PageSize + 1;
            foreach (var item in pageItems)
            {
                item.SerialNo = serialNo++;
                item.Description = ToGridPreview(item.Description);
                item.ModelAnswer = ToGridPreview(item.ModelAnswer);
                item.QuestionTypeName = ((QuestionType)(item.QuestionTypeId ?? 0)).ToString();
                item.DifficultyLevelName = ((DifficultyLevel)(item.DifficultyLevel ?? 0)).ToString();
                item.SubjectName = subjectName;
                item.SubUnitName = GetSubUnitName(item.SubUnitId);
                item.ChapterName = item.ChapterId.HasValue && chapterNames.TryGetValue(item.ChapterId.Value, out var name)
                    ? name
                    : null;
                item.PaperCategoryName = item.PaperCategoryId.HasValue &&
                                         paperCategoryNames.TryGetValue(item.PaperCategoryId.Value, out var paperCategoryName)
                    ? paperCategoryName
                    : null;
            }

            result.Data = pageItems;

            LogHandler.LogInfo($"[GetQuestionDtos] Final question DTO count returned to grid: {pageItems.Count}");

            return Json(result, JsonRequestBehavior.AllowGet);
        }
        catch (Exception exception)
        {
            LogHandler.LogError(exception);
            HandleControllerException(exception);
            return Json(ModelState.ToDataSourceResult(), JsonRequestBehavior.AllowGet);
        }
    }

    [HttpPost]
    public ActionResult UploadImage()
    {
        var file = Request.Files["upload"];
        if (file is not { ContentLength: > 0 })
            return Json(new { error = new { message = "No file uploaded." } });
        var fileName = Path.GetFileName(file.FileName);
        var uploadPath = Server.MapPath("~/App_Data/Question Images/");
        if (!Directory.Exists(uploadPath))
        {
            Directory.CreateDirectory(uploadPath);
        }

        var filePath = Path.Combine(uploadPath, fileName);
        file.SaveAs(filePath);

        var imageUrl = Url.Content("~/App_Data/Question Images/" + fileName);
        return Json(new { url = imageUrl });
    }

    public ActionResult GetIndexDtos([DataSourceRequest] DataSourceRequest request)
    {
        try
        {
            if (HttpContext.Session[User.Identity.Name] is not SessionData sessionData)
                throw new Exception("Invalid session data");
            var staffId = GetStaffId();
            var categoryId = GetLoginAppointmentCategoryId();
            var appointments = _questionAppointmentService.Get(p =>
                    p.InstanceId == sessionData.InstanceId &&
                    (!categoryId.HasValue || p.CategoryId == categoryId) &&
                    p.QuestionAppointmentDetails.Any(d =>
                        d.StaffId == staffId &&
                        (!categoryId.HasValue ||
                         (categoryId == RoleConstants.QuestionSetterCategoryId && d.IsSetter)/* ||
                         (categoryId == RoleConstants.QuestionModeratorCategoryId && d.IsModerator)*/)),
                p => p).ToList();
            var structures = Bootstrapper.Get<IStructureService>();

            var query = from appointment in appointments
                        join structure in structures.GetQuery().AsEnumerable() on
                            new { appointment.SubjectId } equals new { structure.SubjectId }
                        join faculty in _facultyService.GetQuery().AsEnumerable() on appointment.FacultyId equals faculty.Id into defaultFaculty
                        from faculty in defaultFaculty.DefaultIfEmpty()
                        join course in _courseService.GetQuery().AsEnumerable() on appointment.CourseId equals course.Id into defaultCourse
                        from course in defaultCourse.DefaultIfEmpty()
                        join subject in _subjectService.GetQuery().AsEnumerable() on appointment.SubjectId equals subject.Id into defaultSubject
                        from subject in defaultSubject.DefaultIfEmpty()
                        join paperCategory in _miscMasterService.GetQuery().AsEnumerable() on structure.PaperCategoryId equals paperCategory.Id into defaultPaperCategory
                        from paperCategory in defaultPaperCategory.DefaultIfEmpty()
                        where subject != null
                        select new
                        {
                            subject.Id,
                            FacultyId = faculty.Id,
                            FacultyName = faculty.Name,
                            CourseId = course.Id,
                            CourseName = course.Name,
                            appointment.CoursePartId,
                            appointment.BranchId,
                            SubjectId = subject.Id,
                            SubjectCode = subject.Code,
                            SubjectName = subject.Name,
                            structure.PaperCategoryId,
                            PaperCategoryName = paperCategory.Name,
                        };

            // One row per subject + paper category (structure). Deduplicate only if the same
            // appointment/structure pair appears more than once.
            query = query
                .GroupBy(item => new
                {
                    item.SubjectId,
                    item.FacultyId,
                    item.CourseId,
                    item.CoursePartId,
                    item.BranchId,
                    item.PaperCategoryId
                })
                .Select(g => g.First());

            var rawResult = query.ToDataSourceResult(request);

            // Now format strings and assign serial numbers
            var serialNo = (request.Page - 1) * request.PageSize + 1;
            var formattedData = ((IEnumerable<dynamic>)rawResult.Data).Select(item => new QuestionIndexDto
            {
                SerialNo = serialNo++,
                Id = item.Id,
                FacultyId = item.FacultyId,
                CourseId = item.CourseId,
                CoursePartId = item.CoursePartId,
                BranchId = item.BranchId,
                SubjectId = item.SubjectId,
                FacultyName = $"({item.FacultyId}) {item.FacultyName}",
                CourseName = $"({item.CourseId}) {item.CourseName}",
                SubjectName = $"({item.SubjectCode}) {item.SubjectName}",
                PaperCategoryId = item.PaperCategoryId,
                PaperCategoryName = $"({item.PaperCategoryId}) {item.PaperCategoryName}",
            }).ToList();

            rawResult.Data = formattedData;

            return Json(rawResult, JsonRequestBehavior.AllowGet);
        }
        catch (Exception exception)
        {
            HandleControllerException(exception);
            return Json(ModelState.ToDataSourceResult(), JsonRequestBehavior.AllowGet);
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [ValidateInput(false)]
    [MultipleButton(Name = "action", Argument = "ViewTemplate")]
    public ActionResult ViewTemplate(Question question)
    {
        if (!ModelState.IsValid)
            return View(_editPath, question);

        try
        {
            var paper = question.Adapt<Paper>();
            paper = _paperService.GetQuestions(paper);

            var reichEditServer = Bootstrapper.Get<IRichEditDocumentService>();
            var documentServer = reichEditServer.CreateWordFile(paper);

            // Export to PDF in memory
            using var pdfStream = new MemoryStream();
            var options = new PdfExportOptions();
            documentServer.ExportToPdf(pdfStream, options);
            pdfStream.Seek(0, SeekOrigin.Begin);

            ViewBag.PdfBytes = pdfStream.ToArray();
            ViewBag.PdfBase64 = Convert.ToBase64String(pdfStream.ToArray());
            TempData["Success"] = null;
            return View(_templatePath);
        }
        catch (Exception exception)
        {
            HandleControllerException(exception);
        }

        return View(_editPath, question);
    }

    public JsonResult GetChapters(int? subjectId, int paperCategoryId)
    {
        if (null == subjectId)
            return Json(null, JsonRequestBehavior.AllowGet);

        try
        {
            var structureService = Bootstrapper.Get<IStructureService>();
            var structure = structureService.FirstOrDefault(p => p.SubjectId == subjectId && p.PaperCategoryId == paperCategoryId,
            p => p);
            if (null == structure)
                throw new Exception($"No structure found for subjectId: {subjectId} and paperCategoryId: {paperCategoryId}");
            var chapterNos = structure.StructureDetails.Select(d => d.ChapterNos).ToList();
            var chapterSerialNos = chapterNos
                .SelectMany(s => s.Split(','))
                .Select(s => int.Parse(s.Trim()))
                .Distinct()
                .ToList();

            // Get chapters for the subject
            var subject = _subjectService.FirstOrDefault(p => p.Id == subjectId, p => p);
            var chapters = subject?.SubjectChapterDetails
                .Where(c => chapterSerialNos.Contains(c.SerialNo ?? 0))
                .Select(b => new MasterViewModel
                {
                    SerialNo = b.SerialNo,
                    Id = b.Id ?? 0,
                    Name = b.Name,
                    NameWithCode = $"({b.Code}) {b.Name}",
                    NameWithId = $"({b.Id}) {b.Name}"
                })
                .OrderBy(b => b.Id).ToList();
            return Json(chapters, JsonRequestBehavior.AllowGet);
        }
        catch (Exception exception)
        {
            LogHandler.LogError(exception);
        }
        return Json(null, JsonRequestBehavior.AllowGet);
    }

    public JsonResult GetQuestionTypes(int? subjectId, int? paperCategoryId, int? chapterSerialNo)
    {
        if (null == subjectId || null == paperCategoryId || null == chapterSerialNo)
            return Json(null, JsonRequestBehavior.AllowGet);

        try
        {
            var structureService = Bootstrapper.Get<IStructureService>();
            var structure = structureService.FirstOrDefault(p => p.SubjectId == subjectId && p.PaperCategoryId == paperCategoryId,
                p => p);
            if (null == structure)
                throw new Exception($"No structure found for subjectId: {subjectId} and paperCategoryId: {paperCategoryId}");
            var questionTypeIds = structure.StructureDetails
                .Where(d => d.ChapterNos.Contains(chapterSerialNo.ToString()))
                .Select(d => d.QuestionTypeId)
                .Distinct().ToList();

            var questionTypes = GetQuestionTypeModels()
                .Where(p => questionTypeIds.Contains(p.Id));
            return Json(questionTypes, JsonRequestBehavior.AllowGet);
        }
        catch (Exception exception)
        {
            LogHandler.LogError(exception);
        }
        return Json(null, JsonRequestBehavior.AllowGet);
    }

    public JsonResult GetQuestionTypeIds(int? subjectId, int paperCategoryId, int chapterSerialNo)
    {
        if (null == subjectId)
            return Json(null, JsonRequestBehavior.AllowGet);

        try
        {
            var structureService = Bootstrapper.Get<IStructureService>();
            var structure = structureService.FirstOrDefault(p => p.SubjectId == subjectId &&
                                                                 p.PaperCategoryId == paperCategoryId,
                p => p);
            if (null == structure)
                throw new Exception($"No structure found for subjectId: {subjectId} and paperCategoryId: {paperCategoryId}");
            var questionTypeIds = structure.StructureDetails
                .Where(d => d.ChapterNos.Contains(chapterSerialNo.ToString()))
                .Select(d => d.QuestionTypeId).ToList();

            var questionTypes = GetQuestionTypeModels()
                .Where(p => questionTypeIds.Contains(p.Id));

            return Json(questionTypes, JsonRequestBehavior.AllowGet);
        }
        catch (Exception exception)
        {
            LogHandler.LogError(exception);
        }
        return Json(null, JsonRequestBehavior.AllowGet);
    }

    public JsonResult GetMarksFromStructure(int? subjectId, int? chapterId, int? questionTypeId, int? paperCategoryId)
    {
        if (null == subjectId || null == chapterId || null == questionTypeId || null == paperCategoryId)
            return Json(Enumerable.Empty<object>(), JsonRequestBehavior.AllowGet);

        try
        {
            // Get the chapter SerialNo from ChapterId
            var subject = _subjectService.FirstOrDefault(p => p.Id == subjectId, p => p);
            var chapter = subject?.SubjectChapterDetails.FirstOrDefault(c => c.Id == chapterId);
            if (chapter == null || !chapter.SerialNo.HasValue)
                return Json(Enumerable.Empty<object>(), JsonRequestBehavior.AllowGet);

            var chapterSerialNo = chapter.SerialNo.Value;

            // Get Structure
            var structureService = Bootstrapper.Get<IStructureService>();
            var structure = structureService.FirstOrDefault(p => p.SubjectId == subjectId && p.PaperCategoryId == paperCategoryId,
                p => p);
            if (null == structure)
                return Json(Enumerable.Empty<object>(), JsonRequestBehavior.AllowGet);

            // Find StructureDetail entries that match ChapterSerialNo and QuestionTypeId
            var marks = structure.StructureDetails
                .Where(d => d.QuestionTypeId == questionTypeId &&
                            !string.IsNullOrEmpty(d.ChapterNos) &&
                            d.ChapterNos.Split(',').Any(c => c.Trim() == chapterSerialNo.ToString()) &&
                            d.Marks.HasValue)
                .Select(d => d.Marks.Value)
                .Distinct()
                .OrderBy(m => m)
                .Select(m => new { Value = m, Text = m.ToString("0.##") })
                .ToList();

            return Json(marks, JsonRequestBehavior.AllowGet);
        }
        catch (Exception exception)
        {
            LogHandler.LogError(exception);
        }
        return Json(Enumerable.Empty<object>(), JsonRequestBehavior.AllowGet);
    }

    [AcceptVerbs(HttpVerbs.Post)]
    public ActionResult Inline_Create_Update_Destroy([DataSourceRequest] DataSourceRequest request, LinkDetail model)
    {
        return Json(new[] { model }.ToDataSourceResult(request, ModelState));
    }

    #endregion
}