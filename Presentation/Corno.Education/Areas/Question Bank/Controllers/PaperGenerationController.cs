using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.Mvc;
using Corno.Data.Corno.Masters;
using Corno.Data.Corno.Question_Bank.Models;
using Corno.Data.Helpers;
using Corno.Data.ViewModels;
using Corno.Data.ViewModels.Appointment;
using Corno.Data.ViewModels.PaperGeneration;
using Corno.Education.Controllers;
using Corno.Globals;
using Corno.Globals.Constants;
using Corno.Logger;
using Corno.Services.Corno.Masters.Interfaces;
using Corno.Services.Corno.Question_Bank.Interfaces;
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
            IStaffService staffService, IPaperPreviewService paperPreviewService)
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
            _paperPreviewService = paperPreviewService;

            var viewPath = "~/Areas/Question Bank/Views/PaperGeneration";
            _indexPath = $"{viewPath}/Index.cshtml";
            _editPath = $"{viewPath}/Edit.cshtml";
            _previewPath = $"{viewPath}/View.cshtml";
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
        private readonly IPaperPreviewService _paperPreviewService;

        private readonly string _indexPath;
        private readonly string _editPath;
        private readonly string _previewPath;
        #endregion

        #region -- Private Helper Methods --

        private Staff GetStaff()
        {
            var mobile = User.Identity.Name;
            var staff = _staffService.FirstOrDefault(p => p.Mobile == mobile, p => p);
            if (staff == null)
                throw new Exception($"No staff found for mobile: {mobile}");
            
            Session[ModelConstants.Staff] = staff;
            Session[ModelConstants.StaffId] = staff.Id;
            return staff;
        }

        private int GetStaffId()
        {
            // Check if staff id is already in session
            if (Session[ModelConstants.StaffId] is int staffId && staffId > 0)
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
            var viewModel = new PaperGenerationIndexViewModel();
            
            try
            {
                var sessionData = Session[User.Identity.Name] as SessionData;
                if (sessionData == null)
                    return View(_indexPath, viewModel);

                // Get appointments for current user (moderator)
                var appointments = _appointmentService.Get(p => 
                    p.InstanceId == sessionData.InstanceId &&
                    p.QuestionAppointmentDetails.Any(d => d.IsModerator == true),
                    p => p).ToList();

                var errorMessages = new List<string>();

                // Ensure papers are created for each appointment
                foreach (var appointment in appointments)
                {
                    try
                    {
                        EnsurePapersCreated(appointment);
                    }
                    catch (Exception ex)
                    {
                        LogHandler.LogError(ex);
                        var subject = appointment.SubjectId.HasValue ? _subjectService.GetById(appointment.SubjectId.Value) : null;
                        var subjectName = subject != null ? $"({subject.Code}) {subject.Name}" : "Unknown Subject";
                        errorMessages.Add($"Error creating papers for {subjectName}: {ex.Message}");
                    }
                }

                if (errorMessages.Any())
                {
                    TempData["Error"] = string.Join("<br/>", errorMessages);
                }
            }
            catch (Exception ex)
            {
                LogHandler.LogError(ex);
                TempData["Error"] = $"An error occurred while loading the page: {ex.Message}";
            }

            return View(_indexPath, viewModel);
        }

        [HttpPost]
        [Authorize]
        public ActionResult ReadPapers([DataSourceRequest] DataSourceRequest request, int? instanceId, int? subjectId)
        {
            try
            {
                var sessionData = Session[User.Identity.Name] as SessionData;
                var currentInstanceId = instanceId ?? sessionData?.InstanceId ?? 0;

                var query = _paperService.GetQuery()
                    .Where(p => p.InstanceId == currentInstanceId);

                if (subjectId is > 0)
                    query = query.Where(p => p.SubjectId == subjectId);

                var papers = query.OrderByDescending(p => p.CreatedDate).ToList();

                var result = papers.Select(p =>
                {
                    var subject = p.SubjectId.HasValue ? _subjectService.GetById(p.SubjectId.Value) : null;
                    var faculty = p.FacultyId.HasValue ? _facultyService.GetById(p.FacultyId.Value) : null;
                    var course = p.CourseId.HasValue ? _courseService.GetById(p.CourseId.Value) : null;
                    var coursePart = p.CoursePartId.HasValue ? _coursePartService.GetById(p.CoursePartId.Value) : null;
                    var branch = p.BranchId.HasValue ? _branchService.GetById(p.BranchId.Value) : null;
                    var paperCategory = p.PaperCategoryId.HasValue ? _miscMasterService.GetById(p.PaperCategoryId.Value) : null;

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

            return View(_editPath, paper);
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public ActionResult Generate(int id, string paperType)
        {
            try
            {
                // Get existing paper
                var existingPaper = _paperService.GetById(id);
                if (existingPaper == null)
                {
                    TempData["Error"] = "Paper not found.";
                    return RedirectToAction("Edit", new { id = id });
                }

                if (paperType == "Automatic")
                {
                    // Auto-select best questions for each paper detail
                    foreach (var detail in existingPaper.PaperDetails)
                    {
                        var bestQuestion = _questionService.Get(p =>
                            p.SubjectId == existingPaper.SubjectId &&
                            p.PaperCategoryId == existingPaper.PaperCategoryId &&
                            p.QuestionTypeId == detail.QuestionTypeId &&
                            p.ChapterId == detail.ChapterId &&
                            p.DifficultyLevel == detail.DifficultyLevel &&
                            p.Status == StatusConstants.Active, p => p,
                            p => p.OrderByDescending(q => q.CreatedDate))
                            .FirstOrDefault();

                        if (bestQuestion == null) continue;

                        detail.Description = bestQuestion.Description;
                        detail.ModelAnswer = bestQuestion.ModelAnswer;
                        detail.CoNo = bestQuestion.CoNo ?? 0;
                        detail.Taxonomy = bestQuestion.TaxonomySerialNo ?? 0;
                    }

                    _paperService.UpdateAndSave(existingPaper);
                    TempData["Success"] = "Paper generated successfully.";
                }
                else
                {
                    TempData["Error"] = "Generate is only available in Automatic mode.";
                }

                return RedirectToAction("Edit", new { id = id });
            }
            catch (Exception exception)
            {
                HandleControllerException(exception);
                TempData["Error"] = exception.Message;
                return RedirectToAction("Edit", new { id = id });
            }
        }

        [HttpPost]
        [Authorize]
        public ActionResult Preview(int id, string paperType)
        {
            try
            {
                // Get existing paper
                var existingPaper = _paperService.GetById(id);
                if (existingPaper == null)
                {
                    return Json(new { success = false, message = "Paper not found." }, JsonRequestBehavior.AllowGet);
                }

                // Generate PDF document using PaperPreviewService (Telerik Documents)
                var document = _paperPreviewService.CreateWordFile(existingPaper);
                var pdfBytes = _paperPreviewService.ExportToPdf(document);

                // Return View with PDF bytes (similar to ManualPaperController)
                ViewBag.PdfBytes = pdfBytes;
                return View(_previewPath);
            }
            catch (Exception exception)
            {
                HandleControllerException(exception);
                return Json(new { success = false, message = exception.Message }, JsonRequestBehavior.AllowGet);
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
                
                var result = details.Select((d, _) => new
                {
                    d.Id,
                    d.QuestionNo,
                    d.SectionNo,
                    ChapterUnitNo = d.ChapterId ?? 0,
                    d.DifficultyLevel,
                    CoNo = d.CoNo ?? 0,
                    BloomTaxonomy = d.Taxonomy ?? 0,
                    QuestionText = d.Description ?? "",
                    ModelAnswer = d.ModelAnswer ?? "",
                    LastUsed = d.ModifiedDate?.ToString("dd/MM/yyyy") ?? "",
                    NoOfAttempts = 0, // This would need to be tracked separately
                    d.QuestionTypeId,
                    QuestionTypeName = _paperService.GetQuestionTypeName(d.QuestionTypeId)
                }).ToList();

                return Json(result.ToDataSourceResult(request), JsonRequestBehavior.AllowGet);
            }
            catch (Exception exception)
            {
                HandleControllerException(exception);
                return Json(ModelState.ToDataSourceResult(), JsonRequestBehavior.AllowGet);
            }
        }

        [HttpGet]
        [Authorize]
        public ActionResult GetAvailableQuestions(int questionNo, int questionTypeId, int difficultyLevel, int subjectId, int paperCategoryId)
        {
            try
            {
                // Build the filter condition
                var questions = _questionService.Get(p =>
                    p.SubjectId == subjectId &&
                    p.PaperCategoryId == paperCategoryId &&
                    (questionTypeId <= 0 || p.QuestionTypeId == questionTypeId) &&
                    (difficultyLevel <= 0 || p.DifficultyLevel == difficultyLevel), p => p,
                    p => p.OrderByDescending(q => q.CreatedDate))
                    .Take(100)
                    .ToList();

                var result = questions.Select(q => new
                {
                    q.Id,
                    QuestionText = q.Description ?? "",
                    ModelAnswer = q.ModelAnswer ?? "",
                    ChapterId = q.ChapterId ?? 0,
                    CoNo = q.CoNo ?? 0,
                    TaxonomySerialNo = q.TaxonomySerialNo ?? 0
                }).ToList();

                return Json(result, JsonRequestBehavior.AllowGet);
            }
            catch (Exception exception)
            {
                HandleControllerException(exception);
                return Json(new List<object>(), JsonRequestBehavior.AllowGet);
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

                detail.Description = question.Description;
                detail.ModelAnswer = question.ModelAnswer;
                detail.CoNo = question.CoNo ?? 0;
                detail.Taxonomy = question.TaxonomySerialNo ?? 0;
                detail.ChapterId = question.ChapterId;

                _paperService.UpdateAndSave(paper);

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

                return Json(new 
                { 
                    success = true,
                    difficultyLevel = detail.DifficultyLevel ?? 0,
                    learningPriorityId = detail.LearningPriorityId,
                    coNo = detail.CoNo ?? 0,
                    marks = detail.Marks ?? 0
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
        [ValidateAntiForgeryToken]
        public ActionResult CreateQuestion(int paperDetailId, string questionText, string modelAnswer, 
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

                // Get staff ID from session
                var staffId = GetStaffId();
                if (staffId <= 0)
                    return Json(new { success = false, message = "Staff ID not found in session." }, JsonRequestBehavior.AllowGet);

                // Use values from parameters or fallback to detail values
                var finalDifficultyLevel = difficultyLevel ?? detail.DifficultyLevel ?? 0;
                var finalLearningPriorityId = learningPriorityId ?? detail.LearningPriorityId;
                var finalCoNo = coNo ?? detail.CoNo ?? 0;
                var finalMarks = detail.Marks ?? 0;

                // Calculate TaxonomySerialNo from question text
                var plainText = System.Text.RegularExpressions.Regex.Replace(questionText, "<.*?>", string.Empty);
                var taxonomySerialNo = _paperService.GetTaxonomy(plainText);

                // Create new question
                var newQuestion = new Question
                {
                    StaffId = staffId,
                    FacultyId = paper.FacultyId,
                    CourseId = paper.CourseId,
                    CoursePartId = paper.CoursePartId,
                    BranchId = paper.BranchId,
                    SubjectId = paper.SubjectId,
                    PaperCategoryId = paper.PaperCategoryId,
                    QuestionTypeId = detail.QuestionTypeId,
                    ChapterId = detail.ChapterId,
                    DifficultyLevel = finalDifficultyLevel,
                    LearningPriorityId = finalLearningPriorityId,
                    CoNo = finalCoNo,
                    Marks = finalMarks,
                    TaxonomySerialNo = taxonomySerialNo,
                    Description = questionText,
                    ModelAnswer = modelAnswer,
                    Status = StatusConstants.Active,
                    CreatedBy = User.Identity.Name,
                    CreatedDate = DateTime.Now
                };

                _questionService.AddAndSave(newQuestion);

                // Update paper detail with new question
                detail.Description = questionText;
                detail.ModelAnswer = modelAnswer;
                detail.DifficultyLevel = finalDifficultyLevel;
                detail.LearningPriorityId = finalLearningPriorityId;
                detail.CoNo = finalCoNo;

                _paperService.UpdateAndSave(paper);

                return Json(new { success = true, message = "Question created and updated successfully.", questionId = newQuestion.Id }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception exception)
            {
                HandleControllerException(exception);
                return Json(new { success = false, message = exception.Message }, JsonRequestBehavior.AllowGet);
            }
        }

        #endregion
    }
}
