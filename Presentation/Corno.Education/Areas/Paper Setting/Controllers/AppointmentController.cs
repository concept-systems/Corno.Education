using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Configuration;
using System.Data.Entity;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Mail;
using System.Threading.Tasks;
using System.Web.Mvc;
using Corno.Data.Corno;
using Corno.Data.Corno.Question_Bank.Dtos;
using Corno.Data.Corno.Question_Bank.Models;
using Corno.Data.Corno.Paper_Setting.Dtos;
using Corno.Data.Corno.Paper_Setting.Models;
using Corno.Data.Helpers;
using Corno.Data.ViewModels;
using Corno.Data.ViewModels.Appointment;
using Corno.Education.Areas.Paper_Setting.Reports.Appointment;
using Corno.Education.Attributes;
using Corno.Education.Controllers;
using Corno.Globals;
using Corno.Globals.Constants;
using Corno.Logger;
using Corno.Reports.Base;
using Corno.Reports.Enrollment;
using Corno.Services.Bootstrapper;
using Corno.Services.Corno.Admin.Interfaces;
using Corno.Services.Corno.Masters.Interfaces;
using Corno.Services.Corno.Paper_Setting.Interfaces;
using Kendo.Mvc.Extensions;
using Kendo.Mvc.UI;
using Corno.Services.Corno.Question_Bank.Interfaces;
using Corno.Services.Email.Interfaces;
using Corno.Services.File.Interfaces;
using Corno.Services.SMS.Interfaces;
using Kendo.Mvc.Extensions;
using Kendo.Mvc.UI;
using Telerik.Reporting.Processing;
using Exception = System.Exception;

namespace Corno.Education.Areas.Paper_Setting.Controllers;

[Authorize]
public class AppointmentController : CornoController
{
    #region -- Static Progress Tracking --
    private static readonly ConcurrentDictionary<string, InstanceTransferProgress> TransferProgressDict = new ConcurrentDictionary<string, InstanceTransferProgress>();
    #endregion

    #region -- Constructors --
    public AppointmentController(IAppointmentService appointmentService,
        IEmailService emailService, ISmsService smsService,
        IUserService userService, IPaperService paperService,
        IQuestionAppointmentService questionAppointmentService)
    {
        _appointmentService = appointmentService;
        _emailService = emailService;
        _smsService = smsService;
        _userService = userService;
        _paperService = paperService;
        _questionAppointmentService = questionAppointmentService;

        var path = "~/Areas/paper setting/views/Appointment/";
        _indexPath = $"{path}Index.cshtml";
        _createPath = $"{path}Create.cshtml";
        _editPath = $"{path}Edit.cshtml";
        //_billPath = $"{path}Bill.cshtml";
    }
    #endregion

    #region -- Data Members --

    private readonly IAppointmentService _appointmentService;
    private readonly IEmailService _emailService;
    private readonly ISmsService _smsService;
    private readonly IUserService _userService;
    private readonly IPaperService _paperService;
    private readonly IQuestionAppointmentService _questionAppointmentService;

    private readonly string _indexPath;
    private readonly string _createPath;
    private readonly string _editPath;
    //private readonly string _billPath;
    #endregion

    #region -- Private Methods --

    private EmailSetting GetEmailSettings()
    {
        return new EmailSetting
        {
            From = ConfigurationManager.AppSettings[SettingConstants.From],
            Password = ConfigurationManager.AppSettings[SettingConstants.EmailPassword],
            SmtpServer = ConfigurationManager.AppSettings[SettingConstants.SmtpServer],
            SmtpPort = ConfigurationManager.AppSettings[SettingConstants.SmtpPort].ToInt(),
            EnableSsl = ConfigurationManager.AppSettings[SettingConstants.EnableSsl].ToBoolean(),
            Cc = ConfigurationManager.AppSettings[SettingConstants.Cc],
            Bcc = ConfigurationManager.AppSettings[SettingConstants.Bcc],
            /*Subject = ConfigurationManager.AppSettings[SettingConstants.ExamLinkEmailSubject],
            Body = ConfigurationManager.AppSettings[SettingConstants.EmailBody],*/
        };
    }

    private static QuestionAppointmentDto ToQuestionAppointmentDto(QuestionAppointment appointment)
    {
        return new QuestionAppointmentDto
        {
            Id = appointment.Id ?? 0,
            InstanceId = appointment.InstanceId,
            FacultyId = appointment.FacultyId,
            CollegeId = appointment.CollegeId,
            CourseId = appointment.CourseId,
            CoursePartId = appointment.CoursePartId,
            BranchId = appointment.BranchId,
            CategoryId = appointment.CategoryId,
            SubjectId = appointment.SubjectId,
            SetsToBeDrawn = appointment.SetsToBeDrawn ?? 0,
            QuestionAppointmentDetailDtos = appointment.QuestionAppointmentDetails.Select(d =>
                new QuestionAppointmentDetailDto
                {
                    Id = d.Id ?? 0,
                    QuestionAppointmentId = d.QuestionAppointmentId,
                    StaffId = d.StaffId,
                    IsSetter = d.IsSetter,
                    IsChecker = d.IsChecker,
                    IsModerator = d.IsModerator,
                    EmailCount = d.EmailCount,
                    SmsCount = d.SmsCount
                }).ToList()
        };
    }

    private void UpdatePaperSettingEmailCounts(Appointment model)
    {
        var existing = _appointmentService.GetExisting(model);
        if (existing == null)
            return;

        var categoryId = model.CategoryId ?? 0;
        foreach (var detail in model.AppointmentDetails)
        {
            var isEligible = categoryId == 58
                ? detail.IsPaperSetter && detail.IsChairman
                : categoryId == 59 && detail.IsPaperSetter && detail.IsChairman && detail.IsModerator;
            if (!isEligible)
                continue;

            var paperDetail = existing.AppointmentDetails.FirstOrDefault(d => d.StaffId == detail.StaffId);
            if (paperDetail == null)
                continue;

            paperDetail.EmailCount = (paperDetail.EmailCount ?? 0) + 1;
            paperDetail.EmailDate = DateTime.Now;
        }

        _appointmentService.UpdateAndSave(existing);
    }

    private string AddUserDetail(ReportModel reportModel, string body)
    {
        if (false == reportModel.IsInternal)
        {
            body = body.Replace("@loginDetails", Environment.NewLine);
            return body;
        }

        var user = _userService.CreateUser(reportModel.MobileNo, new List<string> { RoleConstants.PaperSetter });

        var loginBody = "\n\n";
        loginBody += "Your login credentials are as follows:\n";
        loginBody += $"User Name: {user.UserName}\n";
        loginBody += $"Password: {user.Password}\n\n\n";

        body = body.Replace("@loginDetails", loginBody);

        return body;
    }
        
    private void SendEmail(Appointment appointment)
    {
        var data = _appointmentService.GetData(appointment, false)
            .ToList();

        if ((appointment.BranchId ?? 0) > 0)
            data = data.Where(d => d.Branch.Id == appointment.BranchId).ToList();

        if ((appointment.SubjectId ?? 0) > 0)
            data = data.Where(d => d.Subject.Id == appointment.SubjectId).ToList();

        if (data.Count <= 0)
            throw new Exception("No appointments to send mail");

        var appointments = new List<Appointment>();
        foreach (var record in data.Where(record => null != record))
        {
            if (null == record.MeetingDate)
            {
                LogHandler.LogInfo($"No meeting date for Subject : {record.Subject.Code} and Staff : {record.StaffId}");
                continue;
                //throw new Exception($"Meeting date is not assigned for subject {record.SubjectId} - {record.SubjectName} ");
            }

            var reportData = data.Where(d => d.Subject.Id == record.Subject.Id).ToList();
            var bCreateUser = false;
            try
            {
                // Create papers 
                var setsToBeDrawn = reportData.FirstOrDefault()?.SetsToBeDrawn ?? 0;
                if (setsToBeDrawn <= 0)
                    throw new Exception($"Invalid sets to be drawn : {setsToBeDrawn}");
                _paperService.Create(reportData.FirstOrDefault(), setsToBeDrawn);
                bCreateUser = true;
            }
            catch (Exception exception)
            {
                LogHandler.LogError(exception);
            }

            BaseReport report;
            string subject;
            string body;
            switch (appointment.CategoryId)
            {
                case 2:
                    if (record.IsModerator ?? false)
                        report = new ModeratorLetterRpt(reportData);
                    else
                        report = new TheoryLetterRpt(reportData);
                    /*if (!appointment.IsModerator)
                    {
                        report.ReportParameters[FieldConstants.Medical].Value = false;
                        report.ReportParameters[FieldConstants.OnlyInternal].Value = true;
                    }*/

                    subject = ConfigurationManager.AppSettings["TheoryEmailSubject"];
                    body = ConfigurationManager.AppSettings["TheoryEmailBody"];
                    break;
                case 8:
                    report = new PracticalLetterRpt(reportData);
                    /*report.ReportParameters[FieldConstants.Medical].Value = false;
                    report.ReportParameters[FieldConstants.OnlyInternal].Value = true;*/

                    subject = ConfigurationManager.AppSettings["PracticalEmailSubject"];
                    body = ConfigurationManager.AppSettings["PracticalEmailBody"];
                    break;
                case 54:
                    report = new ModeratorLetterRpt(reportData);
                    /*report.ReportParameters[FieldConstants.Medical].Value = false;*/

                    subject = ConfigurationManager.AppSettings["ModeratorEmailSubject"];
                    body = ConfigurationManager.AppSettings["ModeratorEmailBody"];
                    break;
                default:
                    continue;
            }

            /*// For cancel appointments
            if (chkCancelAppointment.IsChecked)
            {
                emailSubject = ConfigurationManager.AppSettings["CancelEmailSubject"];
                emailBody = ConfigurationManager.AppSettings["CancelEmailBody"];
            }*/

            body = body.Replace("\\n", "<br>");
            body = body.Replace("@courseName", record.Course.Name);
            body = body.Replace("@coursePartName", record.CoursePart.Name);
            body = body.Replace("@subjectName", record.Subject.Name);
            body = body.Replace("@meetingDate", record.MeetingDate?.ToString("dd/MM/yyyy"));
            body = body.Replace("@setsToBeDrawn", record.SetsToBeDrawn.ToString());
            body = body.Replace("@date", record.MeetingDate?.ToString("dd/MM/yyyy"));
            body = body.Replace("@time", record.MeetingDate?.ToString("hh:mm"));

            if (bCreateUser)
            {
                // Add User details
                body = AddUserDetail(record, body);
            }

            body = body.Replace("\n", "<br>");

            // Attachment
            var reportProcessor = new ReportProcessor();
            var result = reportProcessor.RenderReport("PDF", report, null);
            using var pdfStream = new MemoryStream(result.DocumentBytes);
            pdfStream.Seek(0, SeekOrigin.Begin); // Reset stream position to beginning
            var attachment = new Attachment(pdfStream, "Report.pdf", "application/pdf");

            var emailSettings = GetEmailSettings();
            emailSettings.StreamAttachments ??= new List<Attachment>();
            emailSettings.StreamAttachments.Add(attachment);

            //emailSettings.To = "umesh.kale@concsystems.in";
            //emailSettings.To = string.Join(";", group.Select(g => g.EmailId)); //record.EmailId;
            if (string.IsNullOrEmpty(record.EmailId))
                throw new Exception($"Email id is not assigned for staff : ({record.StaffId}) {record.StaffName}, Subject : {record.Subject.Id}" +
                                    $"");
            emailSettings.To = record.EmailId;
            emailSettings.Subject = subject;
            emailSettings.Body = body;
            emailSettings.EnableSsl = true;

            _emailService.SendEmail(emailSettings);

            var appointmentDetail = record.Appointment?.AppointmentDetails.FirstOrDefault(d => d.StaffId == record.StaffId);
            if (null == appointmentDetail) continue;
            appointmentDetail.EmailCount ??= 0;
            appointmentDetail.EmailCount += 1;
            appointmentDetail.EmailDate = DateTime.Now;

            if (!appointments.Contains(record.Appointment))
            {
                // Send mail to college 
                emailSettings.To = record.College.Email;
                _emailService.SendEmail(emailSettings);

                appointments.Add(record.Appointment);
            }
        }

        // Save appointment
        _appointmentService.UpdateRangeAndSave(appointments);
    }

    private void SendSms(Appointment appointment)
    {
        var data = _appointmentService.GetData(appointment, false).ToList();

        if ((appointment.BranchId ?? 0) > 0)
            data = data.Where(d => d.Branch.Id == appointment.BranchId).ToList();
        if ((appointment.SubjectId ?? 0) > 0)
            data = data.Where(d => d.Subject.Id == appointment.SubjectId).ToList();

        if (data.Count <= 0)
            throw new Exception("No appointments to send sms");

        //// For testing purpose
        //data.ForEach(p => 
        //{
        //    p.MeetingDate = DateTime.Now;
        //    p.MobileNo = "9373333210";
        //});

        var appointments = new List<Appointment>();
        foreach (var record in data)
        {
            if (null == record.MeetingDate)
                continue;
            //throw new Exception($"Meeting date is not assigned for subject {record.SubjectId} - {record.SubjectName} ");

            var smsUrl = ConfigurationManager.AppSettings[SettingConstants.SmsUrl];
            string message;
            switch (appointment.CategoryId)
            {
                case 2:
                    message = ConfigurationManager.AppSettings["TheorySmsMessage"];
                    break;
                case 8:
                    message = ConfigurationManager.AppSettings["PracticalSmsMessage"];
                    break;
                case 54:
                    message = ConfigurationManager.AppSettings["ModeratorSmsMessage"];
                    break;
                default:
                    continue;
            }

            /*// For cancel appointments
            if (chkCancelAppointment.IsChecked)
            {
                emailSubject = ConfigurationManager.AppSettings["CancelEmailSubject"];
                emailBody = ConfigurationManager.AppSettings["CancelEmailBody"];
            }*/

            var smsMessage = message.Replace("{#var#}", record.MeetingDate?.ToString("dd/MM/yyyy"));

            smsMessage = smsMessage.Replace("&", "and");

            if (string.IsNullOrEmpty(record.MobileNo)) continue;
            smsUrl = smsUrl.Replace("@mobileNo", record.MobileNo);
            smsUrl = smsUrl.Replace("@message", smsMessage);
            _smsService.SendSms(smsUrl);

            var appointmentDetail = record.Appointment?.AppointmentDetails.FirstOrDefault(d => d.StaffId == record.StaffId);
            if (null == appointmentDetail) continue;
            appointmentDetail.SmsCount ??= 0;
            appointmentDetail.SmsCount += 1;

            if (!appointments.Contains(record.Appointment))
                appointments.Add(record.Appointment);
        }

        // Save appointment
        _appointmentService.UpdateRangeAndSave(appointments);
    }
    #endregion

    #region -- Actions --
    [Authorize]
    public ActionResult Index()
    {
        return View(_indexPath);
    }

    [Authorize]
    public ActionResult Create()
    {
        var sessionData = Session[User.Identity.Name] as SessionData;
        var appointment = new Appointment
        {
            InstanceId = sessionData?.InstanceId ?? 0,
            CollegeId = sessionData?.CollegeId,
        };

        return View(_createPath, appointment);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize]
    [MultipleButton(Name = "action", Argument = "Save")]
    public ActionResult Create(Appointment appointment)
    {
        if (!ModelState.IsValid)
            return View(_createPath, appointment);

        try
        {
            // Validate fields
            _appointmentService.ValidateFields(appointment);

            // Add or update Appointment
            _appointmentService.Save(appointment);

            TempData["Success"] = "Saved successfully.";
            appointment.AppointmentDetails.Clear();

            /*ModelState.Clear();
            return RedirectToAction("Create", new {  });*/
        }
        catch (Exception exception)
        {
            HandleControllerException(exception);
        }
        return View(_createPath, appointment);
    }

    public ActionResult Edit(int? id)
    {
        if (null == id)
            return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
        var appointment = _appointmentService.FirstOrDefault(p => p.Id == id, p => p);
        // Get all Appointment subjects
        appointment = _appointmentService.GetStaffs(appointment);
        return View(_editPath, appointment);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [ValidateInput(false)]
    [MultipleButton(Name = "action", Argument = "Edit")]
    public ActionResult Edit(Appointment model)
    {
        try
        {
            if (!ModelState.IsValid)
                return View(_editPath, model);

            _appointmentService.ValidateFields(model);
            _appointmentService.Save(model);

            return RedirectToAction("Index");
        }
        catch (Exception exception)
        {
            HandleControllerException(exception);
        }
        return View(_editPath, model);
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    [MultipleButton(Name = "action", Argument = "GetStaffs")]
    public ActionResult GetStaffs(Appointment appointment)
    {
        if (!ModelState.IsValid || null == appointment)
            return View(_createPath, appointment);

        try
        {
            // Get all Appointment subjects
            appointment = _appointmentService.GetStaffs(appointment);

            ModelState.Remove(ModelConstants.Id);

            /*ModelState.Clear();
            return View(_createPath, appointment);*/
        }
        catch (Exception exception)
        {
            HandleControllerException(exception);
        }

        //appointment.EnableHeader = true;
        return View(_createPath, appointment);
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public JsonResult AddStaffSubject(int staffId, int facultyId, int collegeId, int courseId, int coursePartId,
        int subjectId, bool? isInternal = false)
    {
        try
        {
            if (staffId <= 0 || facultyId <= 0 || collegeId <= 0 || courseId <= 0 || coursePartId <= 0 ||
                subjectId <= 0)
            {
                return Json(new { success = false, message = "Invalid staff or subject selection." });
            }

            var added = _appointmentService.AddStaffSubject(staffId, facultyId, collegeId, courseId, coursePartId,
                subjectId, isInternal);

            if (!added)
                return Json(new { success = false, message = "Staff not found." });

            return Json(new { success = true, message = "Subject added to staff master." });
        }
        catch (Exception exception)
        {
            LogHandler.LogError(exception);
            return Json(new { success = false, message = exception.Message });
        }
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    [MultipleButton(Name = "action", Argument = "ShowReport")]
    public ActionResult ShowReport(Appointment model, string type)
    {
        if (!ModelState.IsValid)
            return View(_createPath, model);

        try
        {
            // Validate header
            _appointmentService.ValidateReportHeader(model);

            switch (type)
            {
                case ReportName.TheoryLetter:
                    model.CategoryId = 2;
                    Session[ModelConstants.Report] = new TheoryLetterRpt(model);
                    break;
                case ReportName.PracticalLetter:
                    model.CategoryId = 8;
                    Session[ModelConstants.Report] = new PracticalLetterRpt(model);
                    break;
                case ReportName.ManuscriptLetter:
                    model.CategoryId = 53;
                    Session[ModelConstants.Report] = new ManuscriptLetterRpt(model);
                    break;
                case ReportName.ModeratorLetter:
                    model.CategoryId = 54;
                    Session[ModelConstants.Report] = new ModeratorLetterRpt(model);
                    break;
                case ReportName.AlternativeLetter:
                    Session[ModelConstants.Report] = new AlternateExaminerLetterRpt(model);
                    break;

                case ReportName.AppointedExaminers:
                    Session[ModelConstants.Report] = new AppointedExaminersRpt(model);
                    break;
                case ReportName.ManuscriptExaminers:
                    Session[ModelConstants.Report] = new ManuscriptExaminersRpt(model);
                    break;

                // Summary
                case ReportName.AppointmentEvaluation:
                    {
                        var excelFileService = Bootstrapper.Get<IExcelFileService<EvaluationDto>>();
                        var evaluationDtos = _appointmentService.GetEvaluationReport(model)
                            .ToList();
                        var stream = excelFileService.GetMemoryStream(evaluationDtos);
                        return File(stream.ToArray(),
                            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                            "Evaluation.xlsx");
                    }
            }

            return RedirectToAction("Details", "Report", new { area = "Reports", reportName = nameof(EnrollmentRpt), description = string.Empty, useQbLayout = true });
        }
        catch (Exception exception)
        {
            HandleControllerException(exception);
        }

        return View(_createPath, model);
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    [MultipleButton(Name = "action", Argument = "Send")]
    public ActionResult Send(Appointment model, string type)
    {
        if (!ModelState.IsValid)
            return View(_editPath, model);
        model.InstanceId = (Session[User.Identity.Name] as SessionData)?.InstanceId;
        try
        {
            // Validate header
            _appointmentService.ValidateEmailHeader(model);

            if (model.CategoryId is 58 or 59)
            {
                _appointmentService.Save(model);

                var persistedAppointment = _appointmentService.GetPersistedAppointment(model);
                var syncedAppointment = _questionAppointmentService.SyncFromPaperAppointment(
                    persistedAppointment ?? model);
                var dto = ToQuestionAppointmentDto(syncedAppointment);
                _questionAppointmentService.SendEmailSms(dto, type);

                if (type == "Email")
                    UpdatePaperSettingEmailCounts(model);
            }
            else
            {
                switch (type)
                {
                    case "Email":
                        SendEmail(model);
                        break;
                    case "SMS":
                        SendSms(model);
                        break;
                }
            }

            TempData["Success"] = "Sent successfully.";
        }
        catch (Exception exception)
        {
            HandleControllerException(exception);
        }

        return View(_createPath, model);
    }

    public ActionResult GetIndexViewModels([DataSourceRequest] DataSourceRequest request)
    {
        try
        {
            var collegeService = Bootstrapper.Get<ICollegeService>();
            var courseService = Bootstrapper.Get<ICourseService>();
            var coursePartService = Bootstrapper.Get<ICoursePartService>();
            var subjectService = Bootstrapper.Get<ISubjectService>();

            var colleges = collegeService.GetQuery();
            var courses = courseService.GetQuery();
            var courseParts = coursePartService.GetQuery();
            var subjects = subjectService.GetQuery();

            var sessionData = Session[User.Identity.Name] as SessionData;
            /*var query = _appointmentService.GetQuery()
                .Where(p => p.InstanceId == sessionData?.InstanceId)
                .Select(p => new AppointmentIndexViewModel
                {
                    Id = p.Id,
                    InstanceId = p.InstanceId,
                    CollegeId = p.CollegeId,
                    CourseId = p.CourseId,
                    CoursePartId = p.CoursePartId,
                    SubjectId = p.SubjectId,

                    CollegeName = $"({p.CollegeId}) {collegeService.GetViewModel(p.CollegeId)?.Name}",
                    CourseName = $"({p.CourseId}) {courseService.GetViewModel(p.CourseId)?.Name}",
                    CoursePartName = $"({p.CourseId}) {coursePartService.GetViewModel(p.CoursePartId)?.Name}",
                    SubjectName = $"({p.SubjectId}) {subjectService.GetViewModel(p.SubjectId)?.Name}"
                }).ToList();*/

            // Perform an inner join so that the supplier name is retrieved via the query.
            var query = from appointment in _appointmentService.GetQuery().Where(p => p.InstanceId == sessionData.InstanceId)
                        join college in colleges on appointment.CollegeId equals college.Id
                        join course in courses on appointment.CourseId equals course.Id
                        join coursePart in courseParts on appointment.CoursePartId equals coursePart.Id
                        join subject in subjects on appointment.SubjectId equals subject.Id
                        select new AppointmentIndexViewModel
                        {
                            Id = appointment.Id,
                            InstanceId = appointment.InstanceId,
                            CollegeId = appointment.CollegeId,
                            CourseId = appointment.CourseId,
                            CoursePartId = appointment.CoursePartId,
                            SubjectId = appointment.SubjectId,

                            CollegeName = college.Name,
                            CourseName = course.Name,
                            CoursePartName = coursePart.Name,
                            SubjectName = subject.Name
                        };

            var result = query.ToDataSourceResult(request);

            return Json(result, JsonRequestBehavior.AllowGet);
        }
        catch (Exception exception)
        {
            LogHandler.LogError(exception);
        }

        return Json(null, JsonRequestBehavior.AllowGet);
    }

    /*public ActionResult GetIndexViewModels([DataSourceRequest] DataSourceRequest request)
    {
        try
        {
            var collegeService = Bootstrapper.Get<ICollegeService>();
            var courseService = Bootstrapper.Get<ICourseService>();
            var coursePartService = Bootstrapper.Get<ICoursePartService>();
            var subjectService = Bootstrapper.Get<ISubjectService>();

            var sessionData = Session[User.Identity.Name] as SessionData;
            var query = _appointmentService.GetQuery()
                .Where(p => p.InstanceId == sessionData?.InstanceId)
                //.Skip(request.Page * request.PageSize).Take(request.PageSize)
                .Select(p => new AppointmentIndexViewModel
                {
                    Id = p.Id,
                    InstanceId = p.InstanceId,
                    CollegeId = p.CollegeId,
                    CourseId = p.CourseId,
                    CoursePartId = p.CoursePartId,
                    SubjectId = p.SubjectId,

                    CollegeName = $"({p.CollegeId}) {collegeService.GetViewModel(p.CollegeId)?.Name}",
                    CourseName = $"({p.CourseId}) {courseService.GetViewModel(p.CourseId)?.Name}",
                    CoursePartName = $"({p.CourseId}) {coursePartService.GetViewModel(p.CoursePartId)?.Name}",
                    SubjectName = $"({p.SubjectId}) {subjectService.GetViewModel(p.SubjectId)?.Name}"
                }).ToList();
            var result = query.ToDataSourceResult(request);

            /*var collegeService = Bootstrapper.Get<ICollegeService>();
            var courseService = Bootstrapper.Get<ICourseService>();
            var coursePartService = Bootstrapper.Get<ICoursePartService>();
            var subjectService = Bootstrapper.Get<ISubjectService>();

            var resultData = result.Data as IEnumerable<AppointmentIndexViewModel>;
            resultData?.ForEach(p =>
            {
                p.CollegeName = $"({p.CollegeId}) {collegeService.GetViewModel(p.CollegeId)?.Name}";
                p.CourseName = $"({p.CourseId}) {courseService.GetViewModel(p.CourseId)?.Name}";
                p.CoursePartName = $"({p.CourseId}) {coursePartService.GetViewModel(p.CoursePartId)?.Name}";
                p.SubjectName = $"({p.SubjectId}) {subjectService.GetViewModel(p.SubjectId)?.Name}";
            });#1#

            return Json(result, JsonRequestBehavior.AllowGet);
        }
        catch (Exception exception)
        {
            LogHandler.LogError(exception);
        }

        return Json(null, JsonRequestBehavior.AllowGet);
    }*/

    [AcceptVerbs(HttpVerbs.Post)]
    public ActionResult Inline_Create_Update_Destroy([DataSourceRequest] DataSourceRequest request, LinkDetail model)
    {
        return Json(new[] { model }.ToDataSourceResult(request, ModelState));
    }

    /*[HttpPost]*/
    public ActionResult Excel_Export_Save(string contentType, string base64, string fileName)
    {
        var fileContents = Convert.FromBase64String(base64);

        return File(fileContents, contentType, fileName);
    }

    [Authorize]
    public JsonResult GetTransferInstances()
    {
        try
        {
            var sessionData = Session[User.Identity.Name] as SessionData;
            if (sessionData == null)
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
    public JsonResult TransferAppointments(int sourceInstanceId)
    {
        try
        {
            var sessionData = Session[User.Identity.Name] as SessionData;
            if (sessionData == null)
                return Json(new { success = false, message = "Session data not found." }, JsonRequestBehavior.AllowGet);

            var targetInstanceId = sessionData.InstanceId;

            if (sourceInstanceId >= targetInstanceId)
                return Json(new { success = false, message = "Source instance ID must be lower than current instance ID." }, JsonRequestBehavior.AllowGet);

            // Initialize progress tracking
            var progressKey = $"TransferProgress_{User.Identity.Name}_{DateTime.Now.Ticks}";
            var progress = new InstanceTransferProgress();
            TransferProgressDict.TryAdd(progressKey, progress);

            var userId = sessionData.UserId;
            var capturedProgressKey = progressKey;

            // Start async transfer (fire and forget)
            Task.Run(() =>
            {
                try
                {
                    TransferAppointmentsAsync(sourceInstanceId, targetInstanceId, userId, capturedProgressKey);
                }
                catch (Exception ex)
                {
                    LogHandler.LogError(ex);
                    progress.HasError = true;
                    progress.ErrorMessage = ex.Message;
                    progress.IsCompleted = true;
                }
            });

            // Store progress key in session for polling
            Session[$"TransferProgressKey_{User.Identity.Name}"] = progressKey;

            return Json(new { success = true, message = "Transfer started.", progressKey = progressKey }, JsonRequestBehavior.AllowGet);
        }
        catch (Exception exception)
        {
            LogHandler.LogError(exception);
            return Json(new { success = false, message = exception.Message }, JsonRequestBehavior.AllowGet);
        }
    }

    private static void TransferAppointmentsAsync(int sourceInstanceId, int targetInstanceId, string userId, string progressKey)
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

    [Authorize]
    public JsonResult GetTransferProgress()
    {
        try
        {
            var progressKey = Session[$"TransferProgressKey_{User.Identity.Name}"] as string;
            if (string.IsNullOrEmpty(progressKey))
                return Json(new { success = false, message = "No transfer in progress." }, JsonRequestBehavior.AllowGet);

            if (!TransferProgressDict.TryGetValue(progressKey, out var progress))
                return Json(new { success = false, message = "Progress not found." }, JsonRequestBehavior.AllowGet);

            var percent = progress.Total > 0 ? (progress.Processed * 100.0 / progress.Total) : 0;

            // Clean up if completed
            if (progress.IsCompleted)
            {
                TransferProgressDict.TryRemove(progressKey, out _);
                Session.Remove($"TransferProgressKey_{User.Identity.Name}");
            }

            return Json(new
            {
                success = true,
                total = progress.Total,
                processed = progress.Processed,
                transferred = progress.Transferred,
                skipped = progress.Skipped,
                currentSubject = progress.CurrentItem,
                percent = Math.Round(percent, 2),
                isCompleted = progress.IsCompleted,
                hasError = progress.HasError,
                isCancelled = progress.IsCancelled,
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
            if (string.IsNullOrEmpty(progressKey))
                return Json(new { success = false, message = "No transfer in progress." }, JsonRequestBehavior.AllowGet);

            if (TransferProgressDict.TryGetValue(progressKey, out var progress))
            {
                progress.IsCancelled = true;
                return Json(new { success = true, message = "Transfer cancellation requested." }, JsonRequestBehavior.AllowGet);
            }

            return Json(new { success = false, message = "Progress not found." }, JsonRequestBehavior.AllowGet);
        }
        catch (Exception exception)
        {
            LogHandler.LogError(exception);
            return Json(new { success = false, message = exception.Message }, JsonRequestBehavior.AllowGet);
        }
    }
    #endregion
}