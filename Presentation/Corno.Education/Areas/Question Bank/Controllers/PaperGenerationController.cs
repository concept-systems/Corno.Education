using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Mvc;
using Newtonsoft.Json;
using Corno.Data.Common;
using Corno.Data.Corno.Masters;
using Corno.Data.Corno.Question_Bank.Models;
using Corno.Data.Helpers;
using Corno.Data.ViewModels;
using Corno.Data.ViewModels.Appointment;
using Corno.Data.ViewModels.PaperGeneration;
using Corno.Education.Controllers;
using Corno.Globals;
using Corno.Globals.Constants;
using Corno.Globals.Enums;
using Corno.Logger;
using Corno.Services.Corno.Masters.Interfaces;
using Corno.Services.Corno.Question_Bank;
using Corno.Services.Corno.Question_Bank.Interfaces;
using Corno.Services.Corno.Question_Bank.Models;
using DevExpress.XtraPrinting;
using Kendo.Mvc.Extensions;
using Kendo.Mvc.UI;
using Exception = System.Exception;

namespace Corno.Education.Areas.Question_Bank.Controllers
{
    [Authorize]
    public class PaperGenerationController : CornoController
    {
        #region -- Constructors --
        public PaperGenerationController(IPaperService paperService, IQuestionAppointmentService appointmentService,
            IQuestionService questionService, ISubjectService subjectService, IFacultyService facultyService,
            ICourseService courseService, ICoursePartService coursePartService,
            IBranchService branchService, IMiscMasterService miscMasterService,
            IStaffService staffService, ITelerikPaperPreviewService telerikPaperPreviewService)
        {
            _paperService = paperService;
            _appointmentService = appointmentService;
            _questionService = questionService;
            _subjectService = subjectService;
            _facultyService = facultyService;
            _courseService = courseService;
            _coursePartService = coursePartService;
            _branchService = branchService;
            _miscMasterService = miscMasterService;
            _staffService = staffService;
            _telerikPaperPreviewService = telerikPaperPreviewService;

            var viewPath = "~/Areas/Question Bank/Views/PaperGeneration";
            _indexPath = $"{viewPath}/Index.cshtml";
            _editPath = $"{viewPath}/Edit.cshtml";
            _previewPath = $"{viewPath}/View.cshtml";
            _analysisPath = "~/Areas/Question Bank/Views/ManualPaper/Analysis.cshtml";
        }
        #endregion

        #region -- Data Members --

        private readonly IPaperService _paperService;
        private readonly IQuestionAppointmentService _appointmentService;
        private readonly IQuestionService _questionService;
        private readonly ISubjectService _subjectService;
        private readonly IFacultyService _facultyService;
        private readonly ICourseService _courseService;
        private readonly ICoursePartService _coursePartService;
        private readonly IBranchService _branchService;
        private readonly IMiscMasterService _miscMasterService;
        private readonly IStaffService _staffService;
        private readonly ITelerikPaperPreviewService _telerikPaperPreviewService;

        private readonly string _indexPath;
        private readonly string _editPath;
        private readonly string _previewPath;
        private readonly string _analysisPath;
        #endregion

        #region -- Private Helper Methods --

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

        private static string GetGenerationReportSessionKey(int paperId) => $"PaperGenReport_{paperId}";

        private Staff GetStaff()
        {
            var mobile = User.Identity.Name;
            var staff = _staffService.FirstOrDefault(p => p.Mobile == mobile && p.Status == StatusConstants.Active, p => p);

            Session[ModelConstants.Staff] = staff ?? throw new Exception($"No staff found for mobile: {mobile}");
            Session[ModelConstants.StaffId] = staff.Id;
            return staff;
        }

        private int GetStaffId()
        {
            // Check if staff id is already in session
            if (Session[ModelConstants.StaffId] is int staffId and > 0)
                return staffId;

            // Get staff and update session
            var staff = GetStaff();
            return staff.Id ?? 0;
        }

        private void EnsurePapersCreated(QuestionAppointment appointment)
        {
            if (appointment == null || appointment.InstanceId == null || appointment.SubjectId == null)
                return;

            // Check if papers already exist
            var existingPapers = _paperService.Get(p => 
                p.InstanceId == appointment.InstanceId &&
                p.SubjectId == appointment.SubjectId &&
                p.FacultyId == appointment.FacultyId &&
                p.CourseId == appointment.CourseId &&
                p.CoursePartId == appointment.CoursePartId &&
                p.BranchId == appointment.BranchId, 
                p => p).ToList();

            var existingSetCount = existingPapers.Count;
            var requiredSets = appointment.SetsToBeDrawn ?? 0;

            if (existingSetCount >= requiredSets)
                return; // Papers already exist

            // Create missing papers
            var setsToBeDrawn = requiredSets - existingSetCount;
            
            // Build ReportModel from appointment
            var reportModel = new ReportModel
            {
                Instance = new MasterViewModel { Id = appointment.InstanceId ?? 0},
                Faculty = new MasterViewModel { Id = appointment.FacultyId ?? 0},
                Course = new MasterViewModel { Id = appointment.CourseId ?? 0},
                CoursePart = new MasterViewModel { Id = appointment.CoursePartId ?? 0},
                Branch = new MasterViewModel { Id = appointment.BranchId ?? 0},
                Subject = new MasterViewModel { Id = appointment.SubjectId ?? 0}
            };

            _paperService.Create(reportModel, setsToBeDrawn);
        }

        #endregion

        #region -- Actions --

        [Authorize]
        public ActionResult Index()
        {
            return View(_indexPath, new PaperGenerationIndexViewModel());
        }

        [HttpPost]
        [Authorize]
        public ActionResult EnsurePapers()
        {
            try
            {
                var sessionData = Session[User.Identity.Name] as SessionData;
                if (sessionData == null)
                    return Json(new { success = false, message = "Session expired." }, JsonRequestBehavior.AllowGet);

                var staffId = GetStaffId();
                var appointments = _appointmentService.Get(p =>
                        p.InstanceId == sessionData.InstanceId &&
                        p.QuestionAppointmentDetails.Any(d => d.IsModerator && d.StaffId == staffId),
                    p => p).ToList();

                var errorMessages = new List<string>();
                foreach (var appointment in appointments)
                {
                    try
                    {
                        EnsurePapersCreated(appointment);
                    }
                    catch (Exception ex)
                    {
                        LogHandler.LogError(ex);
                        var subject = appointment.SubjectId.HasValue
                            ? _subjectService.GetById(appointment.SubjectId.Value)
                            : null;
                        var subjectName = subject != null ? $"({subject.Code}) {subject.Name}" : "Unknown Subject";
                        errorMessages.Add($"Error creating papers for {subjectName}: {ex.Message}");
                    }
                }

                return Json(new
                {
                    success = errorMessages.Count == 0,
                    message = errorMessages.Any() ? string.Join("<br/>", errorMessages) : "Papers ready."
                }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                LogHandler.LogError(ex);
                return Json(new { success = false, message = ex.Message }, JsonRequestBehavior.AllowGet);
            }
        }

        [HttpPost]
        [Authorize]
        public ActionResult ReadPapers([DataSourceRequest] DataSourceRequest request, int? instanceId, int? subjectId)
        {
            try
            {
                var sessionData = Session[User.Identity.Name] as SessionData;
                if (sessionData == null)
                    return Json(new List<GeneratedPaperViewModel>().ToDataSourceResult(request), JsonRequestBehavior.AllowGet);

                var currentInstanceId = instanceId ?? sessionData.InstanceId;
                var staffId = GetStaffId();

                // Get appointments for the logged-in staff as moderator in the current instance
                var staffAppointments = _appointmentService.GetQuery()
                    .Where(a => a.InstanceId == currentInstanceId &&
                                a.QuestionAppointmentDetails.Any(d => d.IsModerator && d.StaffId == staffId))
                    .ToList();

                // Join papers with staff appointments so we only return papers "for" this staff.
                // NOTE: Paper creation often maps missing ids to 0 (e.g. appointment.CoursePartId ?? 0),
                // while appointment side may still be null. Normalize nulls to 0 on BOTH sides.
                var query = from p in _paperService.Get(pp =>
                                pp.InstanceId == currentInstanceId &&
                                pp.Status != StatusConstants.Drawn, pp => pp).ToList()
                            join a in staffAppointments
                                on new
                                {
                                    InstanceId = p.InstanceId ?? 0,
                                    FacultyId = p.FacultyId ?? 0,
                                    CourseId = p.CourseId ?? 0,
                                    CoursePartId = p.CoursePartId ?? 0,
                                    BranchId = p.BranchId ?? 0,
                                    SubjectId = p.SubjectId ?? 0
                                }
                                equals new
                                {
                                    InstanceId = a.InstanceId ?? 0,
                                    FacultyId = a.FacultyId ?? 0,
                                    CourseId = a.CourseId ?? 0,
                                    CoursePartId = a.CoursePartId ?? 0,
                                    BranchId = a.BranchId ?? 0,
                                    SubjectId = a.SubjectId ?? 0
                                }
                            select p;

                if (subjectId is > 0)
                    query = query.Where(p => p.SubjectId == subjectId);

                var papers = query
                    .OrderBy(p => p.SerialNo ?? 0)
                    .ThenBy(p => p.PaperCategoryId ?? 0)
                    .ThenBy(p => p.Id)
                    .ToList();

                var subjectIds = papers.Select(p => p.SubjectId ?? 0).Where(id => id > 0).Distinct().ToList();
                var facultyIds = papers.Select(p => p.FacultyId ?? 0).Where(id => id > 0).Distinct().ToList();
                var courseIds = papers.Select(p => p.CourseId ?? 0).Where(id => id > 0).Distinct().ToList();
                var coursePartIds = papers.Select(p => p.CoursePartId ?? 0).Where(id => id > 0).Distinct().ToList();
                var branchIds = papers.Select(p => p.BranchId ?? 0).Where(id => id > 0).Distinct().ToList();
                var paperCategoryIds = papers.Select(p => p.PaperCategoryId ?? 0).Where(id => id > 0).Distinct().ToList();

                var subjects = subjectIds.Any()
                    ? _subjectService.Get(s => subjectIds.Contains(s.Id ?? 0), s => s).ToDictionary(s => s.Id ?? 0)
                    : new Dictionary<int, Subject>();
                var faculties = facultyIds.Any()
                    ? _facultyService.Get(f => facultyIds.Contains(f.Id ?? 0), f => f).ToDictionary(f => f.Id ?? 0)
                    : new Dictionary<int, Faculty>();
                var courses = courseIds.Any()
                    ? _courseService.Get(c => courseIds.Contains(c.Id ?? 0), c => c).ToDictionary(c => c.Id ?? 0)
                    : new Dictionary<int, Course>();
                var courseParts = coursePartIds.Any()
                    ? _coursePartService.Get(c => coursePartIds.Contains(c.Id ?? 0), c => c).ToDictionary(c => c.Id ?? 0)
                    : new Dictionary<int, CoursePart>();
                var branches = branchIds.Any()
                    ? _branchService.Get(b => branchIds.Contains(b.Id ?? 0), b => b).ToDictionary(b => b.Id ?? 0)
                    : new Dictionary<int, Branch>();
                var paperCategories = paperCategoryIds.Any()
                    ? _miscMasterService.Get(m => paperCategoryIds.Contains(m.Id ?? 0), m => m).ToDictionary(m => m.Id ?? 0)
                    : new Dictionary<int, MiscMaster>();

                var result = papers.Select(p =>
                {
                    subjects.TryGetValue(p.SubjectId ?? 0, out var subject);
                    faculties.TryGetValue(p.FacultyId ?? 0, out var faculty);
                    courses.TryGetValue(p.CourseId ?? 0, out var course);
                    courseParts.TryGetValue(p.CoursePartId ?? 0, out var coursePart);
                    branches.TryGetValue(p.BranchId ?? 0, out var branch);
                    paperCategories.TryGetValue(p.PaperCategoryId ?? 0, out var paperCategory);

                    return new GeneratedPaperViewModel
                    {
                        Id = p.Id.ToInt(),
                        InstanceId = p.InstanceId,
                        FacultyId = p.FacultyId,
                        CourseId = p.CourseId,
                        CoursePartId = p.CoursePartId,
                        BranchId = p.BranchId,
                        SubjectId = p.SubjectId,
                        PaperCategoryId = p.PaperCategoryId,
                        FacultyName = faculty != null ? $"({faculty.Id}) {faculty.Name}" : "",
                        CourseName = course != null ? $"({course.Id}) {course.Name}" : "",
                        CoursePartName = coursePart != null ? $"({coursePart.Id}) {coursePart.Name}" : "",
                        BranchName = branch != null ? $"({branch.Id}) {branch.Name}" : "",
                        SubjectName = subject != null ? $"({subject.Code}) {subject.Name}" : "",
                        PaperCategoryName = paperCategory != null ? $"({paperCategory.Id}) {paperCategory.Name}" : "",
                        SerialNo = p.SerialNo ?? 0,
                        Status = p.Status
                    };
                }).ToList();

                return Json(result.ToDataSourceResult(request), JsonRequestBehavior.AllowGet);
            }
            catch (Exception exception)
            {
                HandleControllerException(exception);
                return Json(ModelState.ToDataSourceResult(), JsonRequestBehavior.AllowGet);
            }
        }

        [HttpPost]
        [Authorize]
        public ActionResult ReadAppointedSubjects([DataSourceRequest] DataSourceRequest request)
        {
            try
            {
                var sessionData = Session[User.Identity.Name] as SessionData;
                if (sessionData == null)
                    return Json(new List<AppointedSubjectViewModel>().ToDataSourceResult(request), JsonRequestBehavior.AllowGet);

                var appointments = _appointmentService.Get(p => 
                    p.InstanceId == sessionData.InstanceId &&
                    p.QuestionAppointmentDetails.Any(d => d.IsModerator == true),
                    p => p).ToList();

                var subjects = appointments
                    .GroupBy(a => new { a.SubjectId, a.FacultyId, a.CourseId, a.CoursePartId, a.BranchId })
                    .Select(g => new
                    {
                        g.Key.SubjectId,
                        g.Key.FacultyId,
                        g.Key.CourseId,
                        g.Key.CoursePartId,
                        g.Key.BranchId,
                        SetsToBeDrawn = g.Max(a => a.SetsToBeDrawn) ?? 0
                    })
                    .ToList();

                var result = subjects.Select(s =>
                {
                    var subject = _subjectService.GetById(s.SubjectId ?? 0);
                    var faculty = _facultyService.GetById(s.FacultyId ?? 0);
                    var course = _courseService.GetById(s.CourseId ?? 0);
                    var coursePart = _coursePartService.GetById(s.CoursePartId ?? 0);
                    var branch = s.BranchId.HasValue ? _branchService.GetById(s.BranchId.Value) : null;

                    return new AppointedSubjectViewModel
                    {
                        SubjectId = s.SubjectId,
                        FacultyId = s.FacultyId,
                        CourseId = s.CourseId,
                        CoursePartId = s.CoursePartId,
                        BranchId = s.BranchId,
                        SubjectName = subject != null ? $"({subject.Code}) {subject.Name}" : "",
                        FacultyName = faculty != null ? $"({faculty.Id}) {faculty.Name}" : "",
                        CourseName = course != null ? $"({course.Id}) {course.Name}" : "",
                        CoursePartName = coursePart != null ? $"({coursePart.Id}) {coursePart.Name}" : "",
                        BranchName = branch != null ? $"({branch.Id}) {branch.Name}" : "",
                        SetsToBeDrawn = s.SetsToBeDrawn
                    };
                }).ToList();

                return Json(result.ToDataSourceResult(request), JsonRequestBehavior.AllowGet);
            }
            catch (Exception exception)
            {
                HandleControllerException(exception);
                return Json(ModelState.ToDataSourceResult(), JsonRequestBehavior.AllowGet);
            }
        }

        [Authorize]
        public ActionResult Edit(int? id)
        {
            if (!id.HasValue || id <= 0)
            {
                TempData["Error"] = "Invalid paper ID.";
                return RedirectToAction("Index");
            }

            var paper = _paperService.GetById(id.Value);
            if (paper == null)
            {
                TempData["Error"] = "Paper not found.";
                return RedirectToAction("Index");
            }

            // Load related data
            if (paper.FacultyId.HasValue)
                paper.FacultyName = _facultyService.GetById(paper.FacultyId.Value)?.Name ?? "";
            if (paper.CourseId.HasValue)
                paper.CourseName = _courseService.GetById(paper.CourseId.Value)?.Name ?? "";
            if (paper.CoursePartId.HasValue)
                paper.CoursePartName = _coursePartService.GetById(paper.CoursePartId.Value)?.Name ?? "";
            if (paper.BranchId.HasValue)
                paper.BranchName = _branchService.GetById(paper.BranchId.Value)?.Name ?? "";
            if (paper.SubjectId.HasValue)
                paper.SubjectName = _subjectService.GetById(paper.SubjectId.Value)?.Name ?? "";
            if (paper.PaperCategoryId.HasValue)
                paper.PaperCategoryName = _miscMasterService.GetById(paper.PaperCategoryId.Value)?.Name ?? "";

            var generationReport = Session[GetGenerationReportSessionKey(id.Value)] as PaperGenerationResultDto;
            ViewBag.GenerationReportJson = generationReport != null
                ? JsonConvert.SerializeObject(BuildClientReport(generationReport))
                : null;

            return View(_editPath, paper);
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public JsonResult GenerateAjax(int id, string paperType)
        {
            try
            {
                var existingPaper = _paperService.GetById(id);
                if (existingPaper == null)
                    return Json(new { success = false, message = "Paper not found." }, JsonRequestBehavior.AllowGet);

                if (paperType != "Automatic")
                    return Json(new { success = false, message = "Generate is only available in Automatic mode." }, JsonRequestBehavior.AllowGet);

                var report = RunAutomaticGeneration(existingPaper);
                Session[GetGenerationReportSessionKey(id)] = report;

                var clientReport = BuildClientReport(report);
                var message = report.IsComplete
                    ? string.Format("Paper generated successfully. {0}/{1} questions selected.", report.SelectedCount, report.TotalRows)
                    : string.Format("Paper generation incomplete. {0}/{1} questions selected. See incomplete report below.", report.SelectedCount, report.TotalRows);

                return Json(new
                {
                    success = true,
                    isComplete = report.IsComplete,
                    message,
                    report = clientReport
                }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception exception)
            {
                HandleControllerException(exception);
                return Json(new { success = false, message = exception.Message }, JsonRequestBehavior.AllowGet);
            }
        }

        [HttpPost]
        //[Authorize(Roles = RoleConstants.Admin)]
        [ValidateAntiForgeryToken]
        public JsonResult ReleasePaperAjax(int id)
        {
            try
            {
                var paper = _paperService.GetById(id);
                if (paper == null)
                    return Json(new { success = false, message = "Paper not found." }, JsonRequestBehavior.AllowGet);

                var questionIds = paper.PaperDetails
                    .Where(d => (d.QuestionId ?? 0) > 0)
                    .Select(d => d.QuestionId ?? 0)
                    .Distinct()
                    .ToList();

                _paperService.ReleasePaperQuestions(id, User.Identity.Name);

                _questionService.ReleaseQuestionsFromPaper(
                    id,
                    paper.InstanceId ?? 0,
                    questionIds,
                    User.Identity.Name);

                // Clear generation report for this paper so UI doesn't show stale results.
                Session[GetGenerationReportSessionKey(id)] = null;

                return Json(new { success = true, message = "Paper cleared successfully. Questions released." },
                    JsonRequestBehavior.AllowGet);
            }
            catch (Exception exception)
            {
                HandleControllerException(exception);
                return Json(new { success = false, message = exception.Message }, JsonRequestBehavior.AllowGet);
            }
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public ActionResult Generate(int id, string paperType)
        {
            try
            {
                var existingPaper = _paperService.GetById(id);
                if (existingPaper == null)
                {
                    TempData["Error"] = "Paper not found.";
                    return RedirectToAction("Edit", new { id });
                }

                if (paperType != "Automatic")
                {
                    TempData["Error"] = "Generate is only available in Automatic mode.";
                    return RedirectToAction("Edit", new { id });
                }

                var report = RunAutomaticGeneration(existingPaper);
                Session[GetGenerationReportSessionKey(id)] = report;

                if (report.IsComplete)
                {
                    TempData["Success"] =
                        $"Paper generated successfully. {report.SelectedCount}/{report.TotalRows} questions selected.";
                }
                else
                {
                    TempData["Warning"] =
                        $"Paper generation incomplete. {report.SelectedCount}/{report.TotalRows} questions selected. See incomplete report below.";
                }

                return RedirectToAction("Edit", new { id });
            }
            catch (Exception exception)
            {
                HandleControllerException(exception);
                TempData["Error"] = exception.Message;
                return RedirectToAction("Edit", new { id });
            }
        }

        private static PaperGenerationClientReportDto BuildClientReport(PaperGenerationResultDto report)
        {
            if (report == null)
                return null;

            return new PaperGenerationClientReportDto
            {
                SelectedCount = report.SelectedCount,
                TotalRows = report.TotalRows,
                PendingCount = report.PendingCount,
                IsComplete = report.IsComplete,
                SubjectCode = report.SubjectCode,
                SetNo = report.SetNo,
                IncompleteRows = report.IncompleteRows
                    .OrderBy(r => r.SectionNo)
                    .ThenBy(r => r.QuestionNo)
                    .ToList()
            };
        }

        [HttpGet]
        [Authorize]
        public ActionResult DownloadIncompleteReport(int id)
        {
            var report = Session[GetGenerationReportSessionKey(id)] as PaperGenerationResultDto;
            var incompleteRows = report?.IncompleteRows?.ToList();
            if (incompleteRows == null || !incompleteRows.Any())
                return RedirectToAction("Edit", new { id });

            var csv = new StringBuilder();
            csv.AppendLine("Q.No,Section,Question Type,Unit,Unit Name,Difficulty,Marks,Reason");

            foreach (var row in incompleteRows.OrderBy(r => r.SectionNo).ThenBy(r => r.QuestionNo))
            {
                csv.AppendLine(string.Join(",",
                    row.QuestionNo,
                    row.SectionNo,
                    EscapeCsv(row.QuestionTypeName),
                    row.ChapterId,
                    EscapeCsv(row.ChapterName),
                    EscapeCsv(row.DifficultyLevelName),
                    row.Marks ?? 0,
                    EscapeCsv(row.Reason)));
            }

            var subjectCode = !string.IsNullOrWhiteSpace(report.SubjectCode) ? report.SubjectCode : "Paper";
            var fileName = $"{subjectCode}_Set{report.SetNo}_IncompleteReport.csv";
            return File(Encoding.UTF8.GetBytes(csv.ToString()), "text/csv", fileName);
        }

        [HttpPost]
        [Authorize]
        public ActionResult ReadIncompleteReport([DataSourceRequest] DataSourceRequest request, int paperId)
        {
            try
            {
                var report = Session[GetGenerationReportSessionKey(paperId)] as PaperGenerationResultDto;
                var rows = report?.IncompleteRows?
                    .OrderBy(r => r.SectionNo)
                    .ThenBy(r => r.QuestionNo)
                    .ToList() ?? new List<PaperGenerationRowResultDto>();

                return Json(rows.ToDataSourceResult(request), JsonRequestBehavior.AllowGet);
            }
            catch (Exception exception)
            {
                HandleControllerException(exception);
                return Json(new List<PaperGenerationRowResultDto>().ToDataSourceResult(request), JsonRequestBehavior.AllowGet);
            }
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public ActionResult Preview(int id, string paperType)
        {
            try
            {
                ViewBag.PdfBytes = _paperService.ExportPaperPdf(id, compactSpacing: true);
                ViewBag.DownloadFileName = _paperService.GetPaperExportFileName(id);
                return View(_previewPath, new Paper { Id = id });
            }
            catch (Exception exception)
            {
                HandleControllerException(exception);
                return Json(new { success = false, message = exception.Message }, JsonRequestBehavior.AllowGet);
            }
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public ActionResult PreviewModelAnswer(int id)
        {
            try
            {
                ViewBag.PdfBytes = _paperService.ExportPaperPdf(id, includeModelAnswers: true, compactSpacing: true);
                ViewBag.DownloadFileName = _paperService.GetPaperExportFileName(id, includeModelAnswers: true);
                return View(_previewPath, new Paper { Id = id });
            }
            catch (Exception exception)
            {
                HandleControllerException(exception);
                return Json(new { success = false, message = exception.Message }, JsonRequestBehavior.AllowGet);
            }
        }

        /// <summary>
        /// Experimental Telerik WordsProcessing preview (same Description/ModelAnswer data as DevExpress path).
        /// </summary>
        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public ActionResult PreviewNew(int id, string paperType)
        {
            try
            {
                var paper = _paperService.GetById(id);
                if (paper == null)
                    throw new Exception("No paper found");

                ViewBag.PdfBytes = _telerikPaperPreviewService.ExportPaperPdf(paper);
                ViewBag.DownloadFileName = _paperService.GetPaperExportFileName(id) + "_Telerik";
                return View(_previewPath, new Paper { Id = id });
            }
            catch (Exception exception)
            {
                HandleControllerException(exception);
                return Json(new { success = false, message = exception.Message }, JsonRequestBehavior.AllowGet);
            }
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public ActionResult PreviewModelAnswerNew(int id)
        {
            try
            {
                var paper = _paperService.GetById(id);
                if (paper == null)
                    throw new Exception("No paper found");

                ViewBag.PdfBytes = _telerikPaperPreviewService.ExportPaperPdf(paper, includeModelAnswers: true);
                ViewBag.DownloadFileName = _paperService.GetPaperExportFileName(id, includeModelAnswers: true) + "_Telerik";
                return View(_previewPath, new Paper { Id = id });
            }
            catch (Exception exception)
            {
                HandleControllerException(exception);
                return Json(new { success = false, message = exception.Message }, JsonRequestBehavior.AllowGet);
            }
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public ActionResult Analysis(int id)
        {
            try
            {
                var analysisDto = _paperService.BuildAnalysis(id);
                return View(_analysisPath, analysisDto);
            }
            catch (Exception exception)
            {
                HandleControllerException(exception);
                TempData["Error"] = exception.Message;
                return RedirectToAction("Edit", new { id });
            }
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public ActionResult Draw(int id)
        {
            try
            {
                _paperService.DrawPaper(id, requireDocumentContent: false);
                TempData["Success"] = "Paper drawn successfully.";
                return RedirectToAction("Index");
            }
            catch (Exception exception)
            {
                HandleControllerException(exception);
                TempData["Error"] = exception.Message;
                return RedirectToAction("Edit", new { id });
            }
        }

        [HttpPost]
        [Authorize]
        public ActionResult ReadPaperDetails([DataSourceRequest] DataSourceRequest request, int paperId)
        {
            try
            {
                var paper = _paperService.GetById(paperId);
                if (paper == null)
                    return Json(new List<object>().ToDataSourceResult(request), JsonRequestBehavior.AllowGet);

                var details = paper.PaperDetails.OrderBy(d => d.SectionNo).ThenBy(d => d.QuestionNo).ToList();
                
                var result = details.Select((d, _) =>
                {
                    var linkedQuestion = (d.QuestionId ?? 0) > 0
                        ? _questionService.GetById(d.QuestionId.Value)
                        : null;

                    return new
                    {
                        d.Id,
                        QuestionId = d.QuestionId ?? 0,
                        d.QuestionNo,
                        d.SectionNo,
                        ChapterUnitNo = d.ChapterId ?? 0,
                        d.DifficultyLevel,
                        d.LearningPriorityId,
                        CoNo = d.CoNo ?? 0,
                        Marks = d.Marks ?? 0,
                        SubUnitId = linkedQuestion?.SubUnitId,
                        BloomTaxonomy = d.Taxonomy ?? 0,
                        QuestionText = d.Description ?? "",
                        ModelAnswer = d.ModelAnswer ?? "",
                        LastUsed = d.ModifiedDate?.ToString("dd/MM/yyyy") ?? "",
                        NoOfAttempts = 0,
                        d.QuestionTypeId,
                        QuestionTypeName = _paperService.GetQuestionTypeName(d.QuestionTypeId)
                    };
                }).ToList();

                return Json(result.ToDataSourceResult(request), JsonRequestBehavior.AllowGet);
            }
            catch (Exception exception)
            {
                HandleControllerException(exception);
                return Json(ModelState.ToDataSourceResult(), JsonRequestBehavior.AllowGet);
            }
        }

        public ActionResult GetAvailableQuestions(int questionNo, int questionTypeId, int difficultyLevel, int subjectId, int paperCategoryId, int chapterId = 0)
        {
            try
            {
                if (Session[User.Identity.Name] is not SessionData sessionData)
                    return Json(new { Data = new List<object>(), Total = 0 }, JsonRequestBehavior.AllowGet);

                LogHandler.LogInfo(
                    $"[PaperGenerationController.GetAvailableQuestions] Started. User='{User.Identity.Name}', InstanceId={sessionData.InstanceId}, SubjectId={subjectId}, PaperCategoryId={paperCategoryId}, QuestionTypeId={questionTypeId}, ChapterId={chapterId}, DifficultyLevel={difficultyLevel}, QuestionNo={questionNo}");

                // Use eligibility service to get questions with reuse rules applied
                var questions = _questionService.GetEligibleQuestionsForManualSelection(
                    sessionData.InstanceId,
                    subjectId,
                    paperCategoryId,
                    questionTypeId,
                    chapterId)
                    .Take(100)
                    .ToList();

                var sampleQuestionIds = questions.Take(10).Select(q => q.Id ?? 0).ToList();
                LogHandler.LogInfo(
                    $"[PaperGenerationController.GetAvailableQuestions] EligibleQuestionsCount={questions.Count}, SampleQuestionIds=[{string.Join(",", sampleQuestionIds)}]");

                if (!questions.Any())
                {
                    LogHandler.LogInfo(
                        $"[PaperGenerationController.GetAvailableQuestions] No eligible questions found. InstanceId={sessionData.InstanceId}, SubjectId={subjectId}, PaperCategoryId={paperCategoryId}, QuestionTypeId={questionTypeId}, ChapterId={chapterId}, DifficultyLevel={difficultyLevel}, QuestionNo={questionNo}");
                }

                var result = questions.Select(q => new
                {
                    q.Id,
                    QuestionText = q.Description ?? "",
                    ModelAnswer = q.ModelAnswer ?? "",
                    ChapterId = q.ChapterId ?? 0,
                    SubUnitId = q.SubUnitId ?? 0,
                    SubUnitName = GetSubUnitName(q.SubUnitId),
                    CoNo = q.CoNo ?? 0,
                    TaxonomySerialNo = q.TaxonomySerialNo ?? 0,
                    QuestionTypeName = _paperService.GetQuestionTypeName(q.QuestionTypeId),
                    DifficultyLevelName = q.DifficultyLevel.HasValue
                        ? ((DifficultyLevel)q.DifficultyLevel.Value).ToString()
                        : string.Empty,
                    LastUsed = (q.ModifiedDate ?? q.CreatedDate)?.ToString("dd/MM/yyyy") ?? string.Empty,
                    NoOfAttempts = 0
                }).ToList();

                // Kendo Grid expects { Data, Total } for Ajax DataSource
                return Json(new { Data = result, Total = result.Count }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception exception)
            {
                LogHandler.LogInfo(
                    $"[PaperGenerationController.GetAvailableQuestions] Failed. SubjectId={subjectId}, PaperCategoryId={paperCategoryId}, QuestionTypeId={questionTypeId}, ChapterId={chapterId}, DifficultyLevel={difficultyLevel}, QuestionNo={questionNo}. Error={exception.Message}");
                LogHandler.LogError(exception);
                HandleControllerException(exception);
                return Json(new { Data = new List<object>(), Total = 0 }, JsonRequestBehavior.AllowGet);
            }
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public ActionResult UpdatePaperDetail(int paperDetailId, int questionId)
        {
            try
            {
                var paper = _paperService.FirstOrDefault(p => p.PaperDetails.Any(d => d.Id == paperDetailId), p => p);

                if (paper == null)
                    return Json(new { success = false, message = "Paper not found." }, JsonRequestBehavior.AllowGet);

                var detail = paper.PaperDetails.FirstOrDefault(d => d.Id == paperDetailId);
                if (detail == null)
                    return Json(new { success = false, message = "Paper detail not found." }, JsonRequestBehavior.AllowGet);

                var question = _questionService.GetById(questionId);
                if (question == null)
                    return Json(new { success = false, message = "Question not found." }, JsonRequestBehavior.AllowGet);

                var isDuplicateQuestionInPaper = paper.PaperDetails.Any(d =>
                    d.Id != paperDetailId &&
                    (d.QuestionId ?? 0) == questionId);
                if (isDuplicateQuestionInPaper)
                    return Json(new { success = false, message = "Same question cannot be selected twice in this paper." }, JsonRequestBehavior.AllowGet);

                detail.Description = question.Description;
                detail.ModelAnswer = question.ModelAnswer;
                detail.CoNo = question.CoNo ?? 0;
                detail.Taxonomy = question.TaxonomySerialNo ?? 0;
                detail.ChapterId = question.ChapterId;
                detail.QuestionId = question.Id;

                _paperService.UpdateAndSave(paper);

                // Mark question as used
                if (Session[User.Identity.Name] is SessionData sessionData && question.Id.HasValue)
                {
                    _questionService.MarkQuestionsUsed(
                        new[] { question.Id.Value },
                        sessionData.InstanceId,
                        paper.Id,
                        User.Identity.Name,
                        $"Question manually selected for paper. PaperId: {paper.Id}, PaperDetailId: {paperDetailId}");
                }

                return Json(new { success = true, message = "Question updated successfully." }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception exception)
            {
                HandleControllerException(exception);
                return Json(new { success = false, message = exception.Message }, JsonRequestBehavior.AllowGet);
            }
        }

        [HttpGet]
        [Authorize]
        public ActionResult GetPaperDetail(int paperDetailId)
        {
            try
            {
                var paper = _paperService.FirstOrDefault(p => p.PaperDetails.Any(d => d.Id == paperDetailId), p => p);

                if (paper == null)
                    return Json(new { success = false, message = "Paper not found." }, JsonRequestBehavior.AllowGet);

                var detail = paper.PaperDetails.FirstOrDefault(d => d.Id == paperDetailId);
                if (detail == null)
                    return Json(new { success = false, message = "Paper detail not found." }, JsonRequestBehavior.AllowGet);

                var question = (detail.QuestionId ?? 0) > 0
                    ? _questionService.GetById(detail.QuestionId.Value)
                    : null;

                var questionText = !string.IsNullOrWhiteSpace(question?.Description)
                    ? question.Description
                    : detail.Description ?? "";
                var modelAnswer = !string.IsNullOrWhiteSpace(question?.ModelAnswer)
                    ? question.ModelAnswer
                    : detail.ModelAnswer ?? "";

                return Json(new
                {
                    success = true,
                    questionId = detail.QuestionId ?? 0,
                    questionText,
                    modelAnswer,
                    difficultyLevel = question?.DifficultyLevel ?? detail.DifficultyLevel ?? 0,
                    learningPriorityId = question?.LearningPriorityId ?? detail.LearningPriorityId,
                    coNo = question?.CoNo ?? detail.CoNo ?? 0,
                    marks = detail.Marks ?? question?.Marks ?? 0,
                    questionTypeId = detail.QuestionTypeId,
                    questionTypeName = _paperService.GetQuestionTypeName(detail.QuestionTypeId),
                    chapterId = detail.ChapterId ?? question?.ChapterId ?? 0,
                    subUnitId = question?.SubUnitId
                }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception exception)
            {
                HandleControllerException(exception);
                return Json(new { success = false, message = exception.Message }, JsonRequestBehavior.AllowGet);
            }
        }

        [HttpPost]
        [Authorize]
        [ValidateInput(false)]
        [ValidateAntiForgeryToken]
        public ActionResult UpdatePaperDetailFields(int paperDetailId, string questionText, string modelAnswer,
            int? difficultyLevel = null, int? learningPriorityId = null, int? coNo = null)
        {
            try
            {
                var paper = _paperService.FirstOrDefault(p => p.PaperDetails.Any(d => d.Id == paperDetailId), p => p);
                if (paper == null)
                    return Json(new { success = false, message = "Paper not found." }, JsonRequestBehavior.AllowGet);

                var detail = paper.PaperDetails.FirstOrDefault(d => d.Id == paperDetailId);
                if (detail == null)
                    return Json(new { success = false, message = "Paper detail not found." }, JsonRequestBehavior.AllowGet);

                detail.Description = questionText;
                detail.ModelAnswer = modelAnswer;
                if (difficultyLevel.HasValue)
                    detail.DifficultyLevel = difficultyLevel;
                if (learningPriorityId.HasValue)
                    detail.LearningPriorityId = learningPriorityId;
                if (coNo.HasValue)
                    detail.CoNo = coNo;

                var plainText = System.Text.RegularExpressions.Regex.Replace(questionText ?? "", "<.*?>", string.Empty);
                detail.Taxonomy = _paperService.GetTaxonomy(plainText);

                _paperService.UpdateAndSave(paper);
                return Json(new { success = true, message = "Question updated successfully." }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception exception)
            {
                HandleControllerException(exception);
                return Json(new { success = false, message = exception.Message }, JsonRequestBehavior.AllowGet);
            }
        }

        [HttpPost]
        [Authorize]
        [ValidateInput(false)]
        [ValidateAntiForgeryToken]
        public ActionResult CreateQuestion(int paperDetailId, string questionText, string modelAnswer, 
            int? difficultyLevel = null, int? learningPriorityId = null, int? coNo = null, int? subUnitId = null)
        {
            try
            {
                var paper = _paperService.FirstOrDefault(p => p.PaperDetails.Any(d => d.Id == paperDetailId), p => p);

                if (paper == null)
                    return Json(new { success = false, message = "Paper not found." }, JsonRequestBehavior.AllowGet);

                var detail = paper.PaperDetails.FirstOrDefault(d => d.Id == paperDetailId);
                if (detail == null)
                    return Json(new { success = false, message = "Paper detail not found." }, JsonRequestBehavior.AllowGet);

                var staffId = GetStaffId();
                if (staffId <= 0)
                    return Json(new { success = false, message = "Staff ID not found in session." }, JsonRequestBehavior.AllowGet);

                if (Session[User.Identity.Name] is not SessionData sessionData)
                    return Json(new { success = false, message = "Session expired." }, JsonRequestBehavior.AllowGet);

                var otherDescriptions = paper.PaperDetails
                    .Where(d => d.Id != paperDetailId && !string.IsNullOrWhiteSpace(d.Description))
                    .Select(d => d.Description);
                _questionService.EnsureNotDuplicateInPaper(questionText, otherDescriptions);

                var newQuestion = new Question
                {
                    FacultyId = paper.FacultyId,
                    CourseId = paper.CourseId,
                    CoursePartId = paper.CoursePartId,
                    BranchId = paper.BranchId,
                    SubjectId = paper.SubjectId,
                    PaperCategoryId = paper.PaperCategoryId,
                    QuestionTypeId = detail.QuestionTypeId,
                    ChapterId = detail.ChapterId,
                    SubUnitId = subUnitId,
                    DifficultyLevel = difficultyLevel,
                    LearningPriorityId = learningPriorityId,
                    CoNo = coNo,
                    Marks = detail.Marks,
                    Description = questionText,
                    ModelAnswer = modelAnswer,
                    InstanceId = sessionData.InstanceId
                };

                PersistQuestionForPaperGeneration(newQuestion, staffId, sessionData.InstanceId, isEdit: false);

                SyncPaperDetailFromQuestion(detail, newQuestion, questionText, modelAnswer);
                _paperService.UpdateAndSave(paper);

                if (newQuestion.Id.HasValue)
                {
                    _questionService.MarkQuestionsUsed(
                        new[] { newQuestion.Id.Value },
                        sessionData.InstanceId,
                        paper.Id,
                        User.Identity.Name,
                        $"Question created for paper generation. PaperId: {paper.Id}, PaperDetailId: {paperDetailId}");
                }

                return Json(new { success = true, message = "Question created and assigned successfully.", questionId = newQuestion.Id }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception exception)
            {
                HandleControllerException(exception);
                return Json(new { success = false, message = exception.Message }, JsonRequestBehavior.AllowGet);
            }
        }

        [HttpGet]
        [Authorize]
        public ActionResult GetQuestion(int id)
        {
            try
            {
                var question = _questionService.GetById(id);
                if (question == null)
                    return Json(new { success = false, message = "Question not found." }, JsonRequestBehavior.AllowGet);

                return Json(new
                {
                    success = true,
                    id = question.Id,
                    questionText = question.Description ?? "",
                    modelAnswer = question.ModelAnswer ?? "",
                    difficultyLevel = question.DifficultyLevel ?? 0,
                    learningPriorityId = question.LearningPriorityId,
                    coNo = question.CoNo ?? 0,
                    marks = question.Marks ?? 0,
                    subUnitId = question.SubUnitId,
                    questionTypeId = question.QuestionTypeId,
                    questionTypeName = _paperService.GetQuestionTypeName(question.QuestionTypeId),
                    chapterId = question.ChapterId ?? 0
                }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception exception)
            {
                HandleControllerException(exception);
                return Json(new { success = false, message = exception.Message }, JsonRequestBehavior.AllowGet);
            }
        }

        [HttpPost]
        [Authorize]
        [ValidateInput(false)]
        [ValidateAntiForgeryToken]
        public ActionResult UpdateQuestion(int questionId, int paperDetailId, string questionText, string modelAnswer,
            int? difficultyLevel = null, int? learningPriorityId = null, int? coNo = null, int? subUnitId = null)
        {
            try
            {
                var question = _questionService.GetById(questionId);
                if (question == null)
                    return Json(new { success = false, message = "Question not found." }, JsonRequestBehavior.AllowGet);

                var staffId = GetStaffId();
                if (staffId <= 0)
                    return Json(new { success = false, message = "Staff ID not found in session." }, JsonRequestBehavior.AllowGet);

                if (Session[User.Identity.Name] is not SessionData sessionData)
                    return Json(new { success = false, message = "Session expired." }, JsonRequestBehavior.AllowGet);

                var paper = _paperService.FirstOrDefault(p => p.PaperDetails.Any(d => d.Id == paperDetailId), p => p);
                if (paper == null)
                    return Json(new { success = false, message = "Paper not found." }, JsonRequestBehavior.AllowGet);

                var detail = paper.PaperDetails.FirstOrDefault(d => d.Id == paperDetailId);
                if (detail == null)
                    return Json(new { success = false, message = "Paper detail not found." }, JsonRequestBehavior.AllowGet);

                if ((detail.QuestionId ?? 0) > 0 && detail.QuestionId != questionId)
                    return Json(new { success = false, message = "Question mismatch for this paper row." }, JsonRequestBehavior.AllowGet);

                var otherDescriptions = paper.PaperDetails
                    .Where(d => d.Id != paperDetailId && !string.IsNullOrWhiteSpace(d.Description))
                    .Select(d => d.Description);
                _questionService.EnsureNotDuplicateInPaper(questionText, otherDescriptions);

                question.Description = questionText;
                question.ModelAnswer = modelAnswer;
                if (difficultyLevel.HasValue)
                    question.DifficultyLevel = difficultyLevel;
                if (learningPriorityId.HasValue)
                    question.LearningPriorityId = learningPriorityId;
                if (coNo.HasValue)
                    question.CoNo = coNo;
                if (subUnitId.HasValue)
                    question.SubUnitId = subUnitId;

                PersistQuestionForPaperGeneration(question, staffId, sessionData.InstanceId, isEdit: true);

                SyncPaperDetailFromQuestion(detail, question, questionText, modelAnswer);
                _paperService.UpdateAndSave(paper);

                return Json(new { success = true, message = "Question updated successfully.", questionId = question.Id }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception exception)
            {
                HandleControllerException(exception);
                return Json(new { success = false, message = exception.Message }, JsonRequestBehavior.AllowGet);
            }
        }

        private PaperGenerationResultDto RunAutomaticGeneration(Paper existingPaper)
        {
            var usedQuestionIds = new List<int>();
            var assignments = new List<(int PaperDetailId, Question Question)>();
            var sessionData = Session[User.Identity.Name] as SessionData;
            var instanceId = sessionData?.InstanceId ?? 0;

            var subject = existingPaper.SubjectId.HasValue
                ? _subjectService.GetById(existingPaper.SubjectId.Value)
                : null;
            var paperCategoryName = existingPaper.PaperCategoryId.HasValue
                ? _miscMasterService.GetById(existingPaper.PaperCategoryId.Value)?.Name ?? string.Empty
                : string.Empty;
            var subjectLabel = subject != null
                ? $"({subject.Id}) {subject.Name}"
                : existingPaper.SubjectId?.ToString() ?? string.Empty;
            var subjectCode = !string.IsNullOrWhiteSpace(subject?.Code)
                ? subject.Code
                : subject?.ShortName ?? subject?.Name ?? "Paper";

            var report = new PaperGenerationResultDto
            {
                PaperId = existingPaper.Id ?? 0,
                SubjectCode = subjectCode,
                SetNo = existingPaper.SerialNo ?? 0,
                GeneratedDate = DateTime.Now
            };

            var questionIdsInPaper = existingPaper.PaperDetails
                .Where(d => (d.QuestionId ?? 0) > 0)
                .Select(d => d.QuestionId ?? 0)
                .Distinct()
                .ToHashSet();

            var chapterIds = existingPaper.PaperDetails
                .Where(d => (d.ChapterId ?? 0) > 0)
                .Select(d => d.ChapterId ?? 0)
                .Distinct()
                .ToList();

            var generationContext = _questionService.BuildGenerationContext(
                existingPaper.SubjectId,
                existingPaper.PaperCategoryId,
                instanceId,
                chapterIds);

            var questionById = generationContext.SubjectQuestions
                .Where(q => (q.Id ?? 0) > 0)
                .GroupBy(q => q.Id ?? 0)
                .ToDictionary(g => g.Key, g => g.First());

            var groupSubUnitTracker = new Dictionary<string, HashSet<int>>();
            foreach (var detail in existingPaper.PaperDetails.Where(d => (d.QuestionId ?? 0) > 0))
            {
                Question question;
                if (!questionById.TryGetValue(detail.QuestionId ?? 0, out question))
                    question = _questionService.GetById(detail.QuestionId ?? 0);

                if (question != null && question.SubUnitId.HasValue && question.SubUnitId.Value > 0)
                {
                    var groupKey = string.Format("{0}_{1}", detail.QuestionTypeId, detail.ChapterId);
                    if (!groupSubUnitTracker.ContainsKey(groupKey))
                        groupSubUnitTracker[groupKey] = new HashSet<int>();
                    groupSubUnitTracker[groupKey].Add(question.SubUnitId.Value);
                }
            }

            var orderedDetails = existingPaper.PaperDetails
                .OrderBy(d => d.SectionNo)
                .ThenBy(d => d.QuestionNo)
                .ToList();

            report.TotalRows = orderedDetails.Count;

            foreach (var detail in orderedDetails)
            {
                var rowResult = BuildRowResult(detail, subject, paperCategoryName, subjectLabel);

                if ((detail.Id ?? 0) <= 0)
                {
                    rowResult.Status = PaperGenerationRowStatus.Pending;
                    rowResult.ReasonCode = QuestionEligibilityReasonCodes.InvalidRow;
                    rowResult.Reason = QuestionEligibilityMessageBuilder.BuildFailureMessage(
                        QuestionEligibilityReasonCodes.InvalidRow,
                        BuildEligibilityCriteria(detail, subject, paperCategoryName, subjectLabel, rowResult.QuestionTypeName),
                        0, 0, 0, new List<int>());
                    report.Rows.Add(rowResult);
                    continue;
                }

                if ((detail.QuestionId ?? 0) > 0)
                {
                    rowResult.Status = PaperGenerationRowStatus.AlreadySelected;
                    rowResult.SelectedQuestionId = detail.QuestionId;
                    report.Rows.Add(rowResult);
                    continue;
                }

                Question selectedQuestion = null;
                var hadDescriptionMismatch = false;

                if (!string.IsNullOrWhiteSpace(detail.Description))
                {
                    selectedQuestion = TryMatchQuestionForPaperDetail(
                        detail, existingPaper, questionIdsInPaper, generationContext);
                    if (selectedQuestion == null)
                        hadDescriptionMismatch = true;
                }

                if (selectedQuestion == null)
                {
                    var groupKey = string.Format("{0}_{1}", detail.QuestionTypeId, detail.ChapterId);
                    var usedSubUnitsForGroup = groupSubUnitTracker.ContainsKey(groupKey)
                        ? groupSubUnitTracker[groupKey].ToList()
                        : new List<int>();

                    var criteria = BuildEligibilityCriteria(detail, subject, paperCategoryName, subjectLabel, rowResult.QuestionTypeName);
                    var eligibility = _questionService.ExplainEligibilityForGeneration(
                        existingPaper.SubjectId,
                        existingPaper.PaperCategoryId,
                        detail.QuestionTypeId,
                        detail.ChapterId,
                        detail.DifficultyLevel,
                        instanceId,
                        criteria,
                        questionIdsInPaper,
                        usedSubUnitsForGroup,
                        hadDescriptionMismatch,
                        generationContext);

                    if (!eligibility.IsEligible)
                    {
                        rowResult.Status = PaperGenerationRowStatus.Pending;
                        rowResult.ReasonCode = eligibility.ReasonCode;
                        rowResult.Reason = eligibility.FailureReason;
                        report.Rows.Add(rowResult);
                        continue;
                    }

                    selectedQuestion = eligibility.SelectedQuestion;
                }

                assignments.Add((detail.Id.Value, selectedQuestion));
                TrackGeneratedQuestionUsage(
                    selectedQuestion,
                    detail,
                    questionIdsInPaper,
                    usedQuestionIds,
                    groupSubUnitTracker);

                rowResult.Status = PaperGenerationRowStatus.Selected;
                rowResult.SelectedQuestionId = selectedQuestion.Id;
                report.Rows.Add(rowResult);
            }

            _paperService.ApplyGeneratedQuestions(assignments);

            if (sessionData != null && usedQuestionIds.Any())
            {
                _questionService.MarkQuestionsUsed(
                    usedQuestionIds,
                    sessionData.InstanceId,
                    existingPaper.Id,
                    User.Identity.Name,
                    $"Question used in paper generation. PaperId: {existingPaper.Id}");
            }

            var refreshedPaper = _paperService.GetById(existingPaper.Id ?? 0);
            if (refreshedPaper != null)
            {
                foreach (var row in report.Rows)
                {
                    var savedDetail = refreshedPaper.PaperDetails.FirstOrDefault(d => d.Id == row.PaperDetailId);
                    if (savedDetail != null && (savedDetail.QuestionId ?? 0) > 0)
                    {
                        row.Status = PaperGenerationRowStatus.AlreadySelected;
                        row.SelectedQuestionId = savedDetail.QuestionId;
                        row.Reason = string.Empty;
                        row.ReasonCode = string.Empty;
                    }
                    else if (row.Status == PaperGenerationRowStatus.Selected)
                    {
                        row.Status = PaperGenerationRowStatus.Pending;
                        row.ReasonCode = QuestionEligibilityReasonCodes.InvalidRow;
                        row.Reason = "Question assignment could not be saved to the database.";
                    }
                }
            }

            var selectedCount = refreshedPaper?.PaperDetails.Count(d => (d.QuestionId ?? 0) > 0) ?? 0;
            var pendingRows = report.Rows.Where(r => r.Status == PaperGenerationRowStatus.Pending).ToList();

            foreach (var pendingRow in pendingRows)
            {
                if (string.IsNullOrWhiteSpace(pendingRow.Reason))
                    throw new Exception(string.Format("Generation report is missing a reason for Q.No {0}.", pendingRow.QuestionNo));
            }

            report.NewlyAssignedCount = assignments.Count;
            report.SelectedCount = selectedCount;
            report.PendingCount = report.TotalRows - selectedCount;
            report.IsComplete = report.TotalRows > 0 && report.PendingCount == 0;

            return report;
        }

        private PaperGenerationRowResultDto BuildRowResult(
            PaperDetail detail,
            Subject subject,
            string paperCategoryName,
            string subjectLabel)
        {
            var chapterId = detail.ChapterId ?? 0;
            return new PaperGenerationRowResultDto
            {
                PaperDetailId = detail.Id ?? 0,
                QuestionNo = detail.QuestionNo ?? 0,
                SectionNo = detail.SectionNo ?? 0,
                QuestionTypeName = _paperService.GetQuestionTypeName(detail.QuestionTypeId),
                ChapterId = chapterId,
                ChapterName = GetChapterName(subject, chapterId),
                DifficultyLevel = detail.DifficultyLevel,
                DifficultyLevelName = QuestionEligibilityMessageBuilder.GetDifficultyName(detail.DifficultyLevel),
                Marks = detail.Marks
            };
        }

        private static QuestionEligibilityCriteria BuildEligibilityCriteria(
            PaperDetail detail,
            Subject subject,
            string paperCategoryName,
            string subjectLabel,
            string questionTypeName)
        {
            var chapterId = detail.ChapterId ?? 0;
            return new QuestionEligibilityCriteria
            {
                SubjectLabel = subjectLabel,
                PaperCategoryName = paperCategoryName,
                QuestionTypeName = questionTypeName,
                ChapterId = chapterId,
                ChapterName = GetChapterName(subject, chapterId),
                DifficultyLevel = detail.DifficultyLevel
            };
        }

        private static string GetChapterName(Subject subject, int chapterId)
        {
            if (subject?.SubjectChapterDetails == null || chapterId <= 0)
                return string.Empty;

            var chapter = subject.SubjectChapterDetails
                .FirstOrDefault(c => c.Id == chapterId || c.SerialNo == chapterId);

            return chapter?.Name ?? string.Empty;
        }

        private static string EscapeCsv(string value)
        {
            if (string.IsNullOrEmpty(value))
                return "\"\"";

            return $"\"{value.Replace("\"", "\"\"")}\"";
        }

        private static void SyncPaperDetailFromQuestion(PaperDetail detail, Question question, string questionText, string modelAnswer)
        {
            PaperService.AssignQuestionToDetail(detail, question);
            detail.Description = questionText;
            detail.ModelAnswer = modelAnswer;
        }

        private Question TryMatchQuestionForPaperDetail(
            PaperDetail detail,
            Paper paper,
            HashSet<int> questionIdsInPaper,
            QuestionGenerationContext generationContext)
        {
            if (detail == null || string.IsNullOrWhiteSpace(detail.Description))
                return null;

            var normalizedDetailText = NormalizeQuestionHtml(detail.Description);
            var candidates = generationContext != null
                ? generationContext.SubjectQuestions.Where(q =>
                    q.QuestionTypeId == detail.QuestionTypeId &&
                    q.ChapterId == detail.ChapterId)
                : _questionService.Get(q =>
                    q.SubjectId == paper.SubjectId &&
                    q.PaperCategoryId == paper.PaperCategoryId &&
                    q.QuestionTypeId == detail.QuestionTypeId &&
                    q.ChapterId == detail.ChapterId &&
                    q.Status != StatusConstants.Deleted &&
                    q.Status != StatusConstants.Rejected,
                q => q);

            var matched = candidates.FirstOrDefault(q =>
                string.Equals(NormalizeQuestionHtml(q.Description), normalizedDetailText, StringComparison.OrdinalIgnoreCase));
            if (matched == null || (matched.Id ?? 0) <= 0 || questionIdsInPaper.Contains(matched.Id.Value))
                return null;

            return matched;
        }

        private static void TrackGeneratedQuestionUsage(
            Question question,
            PaperDetail detail,
            HashSet<int> questionIdsInPaper,
            List<int> usedQuestionIds,
            Dictionary<string, HashSet<int>> groupSubUnitTracker)
        {
            if ((question.Id ?? 0) <= 0)
                return;

            questionIdsInPaper.Add(question.Id ?? 0);
            usedQuestionIds.Add(question.Id ?? 0);

            if (question.SubUnitId is not > 0)
                return;

            var groupKey = string.Format("{0}_{1}", detail.QuestionTypeId, detail.ChapterId);
            if (!groupSubUnitTracker.ContainsKey(groupKey))
                groupSubUnitTracker[groupKey] = new HashSet<int>();
            groupSubUnitTracker[groupKey].Add(question.SubUnitId.Value);
        }

        private static string NormalizeQuestionHtml(string html)
        {
            return System.Text.RegularExpressions.Regex.Replace(html ?? "", "<.*?>", string.Empty).Trim();
        }

        private static void ValidatePaperGenerationQuestionFields(Question question)
        {
            if (string.IsNullOrWhiteSpace(question.Description))
                throw new Exception("Question cannot be empty.");
            if (string.IsNullOrWhiteSpace(question.ModelAnswer))
                throw new Exception("Model Answer cannot be empty.");
            if ((question.DifficultyLevel ?? 0) <= 0)
                throw new Exception("Invalid Difficulty level.");
            if ((question.LearningPriorityId ?? 0) <= 0)
                throw new Exception("Invalid Learning Priority.");
            if ((question.SubUnitId ?? 0) <= 0)
                throw new Exception("Invalid SubUnit.");
        }

        private void PersistQuestionForPaperGeneration(Question question, int staffId, int instanceId, bool isEdit)
        {
            ValidatePaperGenerationQuestionFields(question);

            question.StaffId = staffId;
            question.InstanceId ??= instanceId;

            var plainText = System.Text.RegularExpressions.Regex.Replace(question.Description ?? "", "<.*?>", string.Empty);
            question.TaxonomySerialNo = _paperService.GetTaxonomy(plainText);

            _questionService.EnsureQuestionIsNotDuplicate(question, isEdit);

            var userName = User.Identity.Name;
            var now = DateTime.Now;

            if (isEdit)
            {
                question.ModifiedBy = userName;
                question.ModifiedDate = now;
                _questionService.UpdateAndSave(question);
                return;
            }

            question.Status = StatusConstants.Active;
            question.CreatedBy = userName;
            question.CreatedDate = now;
            question.ModifiedBy = userName;
            question.ModifiedDate = now;
            _questionService.AddAndSave(question);
        }

        [HttpGet]
        [Authorize]
        public ActionResult GetSubUnits()
        {
            try
            {
                var data = SubUnitLookup
                    .Select(kvp => new
                    {
                        Id = kvp.Key,
                        Name = kvp.Value
                    })
                    .OrderBy(x => x.Id)
                    .ToList();

                return Json(data, JsonRequestBehavior.AllowGet);
            }
            catch (Exception exception)
            {
                HandleControllerException(exception);
                return Json(new List<object>(), JsonRequestBehavior.AllowGet);
            }
        }

        #endregion
    }
}
