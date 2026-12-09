using Corno.Data.Corno.Paper_Setting.Models;
using Corno.Data.Corno.Question_Bank.Dtos;
using Corno.Data.Corno.Question_Bank.Models;
using Corno.Data.Helpers;
using Corno.Data.ViewModels;
using Corno.Globals.Constants;
using Corno.Logger;
using Corno.Services.Corno.Admin.Interfaces;
using Corno.Services.Corno.Masters.Interfaces;
using Corno.Services.Corno.Paper_Setting.Interfaces;
using Corno.Services.Corno.Question_Bank.Interfaces;
using Corno.Services.Email.Interfaces;
using LinqKit;
using Mapster;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data.Entity;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Linq.Expressions;
using System.Net.Mail;
using System.Text;
using System.Web.Hosting;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;

namespace Corno.Services.Corno.Question_Bank;

// Service for managing Question Appointment logic, including validation, staff retrieval, and notifications.
public class QuestionAppointmentService : MainService<QuestionAppointment>, IQuestionAppointmentService
{
    #region -- Constructors --
    // Constructor initializes dependencies and sets up entity includes for eager loading.
    public QuestionAppointmentService(IStaffService staffService, IInstanceService instanceService, ICourseService courseService,
        ICoursePartService coursePartService, ISubjectService subjectService, IUserService userService,
        IEmailService emailService, IScheduleService scheduleService, IStructureService structureService)
    {
        _staffService = staffService;
        _instanceService = instanceService;
        _courseService = courseService;
        _coursePartService = coursePartService;
        _subjectService = subjectService;
        _userService = userService;
        _emailService = emailService;
        _scheduleService = scheduleService;
        _structureService = structureService;

        SetIncludes($"{nameof(QuestionAppointment.QuestionAppointmentDetails)},{nameof(QuestionAppointment.QuestionAppointmentTypeDetails)}");
    }
    #endregion

    #region -- Data Members --
    // Service dependencies for staff, course, subject, user, and email operations.
    private readonly IStaffService _staffService;
    private readonly IInstanceService _instanceService;
    private readonly ICourseService _courseService;
    private readonly ICoursePartService _coursePartService;
    private readonly ISubjectService _subjectService;
    private readonly IUserService _userService;
    private readonly IEmailService _emailService;
    private readonly IScheduleService _scheduleService;
    private readonly IStructureService _structureService;
    #endregion

    #region -- Private Methods --

    // Validates the main fields of the appointment header.
    public void ValidateHeader(QuestionAppointmentDto dto)
    {
        // Validate common fields
        ValidateCommonHeader(dto);

        if (dto.SubjectId.ToInt() <= 0)
            throw new Exception("Invalid Subject.");
    }

    // Validates common header fields for appointment.
    private void ValidateCommonHeader(QuestionAppointmentDto dto)
    {
        if (dto.CollegeId.ToInt() <= 0)
            throw new Exception("Invalid College.");
        if (dto.CourseId.ToInt() <= 0)
            throw new Exception("Invalid Course.");
        if (dto.CoursePartId.ToInt() <= 0)
            throw new Exception("Invalid Course Part.");
        if (dto.CategoryId.ToInt() <= 0)
            throw new Exception("Invalid Subject Category.");
    }

    // Adds user login details to the email body by creating a user and inserting credentials.
    private string AddUserDetail(string emailBody, string mobileNo, List<string> roles)
    {
        var user = _userService.CreateUser(mobileNo, roles);

        /*var loginBody = "\n\n";
        loginBody += "Your login credentials are as follows:\n";
        loginBody += $"User Name: {user.UserName}\n";
        loginBody += $"Password: {user.Password}\n\n\n";

        emailBody = emailBody.Replace("@loginDetails", loginBody);*/

        emailBody = emailBody.Replace("@userName", user.UserName);
        emailBody = emailBody.Replace("@password", user.Password);

        return emailBody;
    }

    // Retrieves email settings from configuration.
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

    private string GetFinancialYear(DateTime date)
    {
        var startYear = date.Month >= 4 ? date.Year : date.Year - 1;
        return $"{startYear}-{startYear + 1}";
    }

    private string FormatAddressLine(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
    }

    private string BuildStaffAddressBlock(global::Corno.Data.Corno.Masters.Staff staff)
    {
        var staffName = staff?.Name;
        if (!string.IsNullOrWhiteSpace(staff?.Salutation))
            staffName = $"{staff.Salutation} {staffName}";

        var lines = new List<string>
        {
            staffName,
            FormatAddressLine(staff?.Designation),
            FormatAddressLine(staff?.Organization),
            FormatAddressLine(staff?.Address1),
            FormatAddressLine(staff?.Address2)
        };

        lines = lines.Where(line => !string.IsNullOrWhiteSpace(line)).ToList();

        if (!string.IsNullOrWhiteSpace(staff?.Mobile))
            lines.Add($"Mob. : {staff.Mobile}");

        return string.Join(Environment.NewLine, lines);
    }

    private string BuildStaffInfoBlock(IEnumerable<global::Corno.Data.Corno.Masters.Staff> staffs)
    {
        var blocks = staffs
            .Where(staff => staff != null)
            .Select(BuildStaffAddressBlock)
            .Where(block => !string.IsNullOrWhiteSpace(block))
            .ToList();

        return string.Join(Environment.NewLine + Environment.NewLine, blocks);
    }

    private sealed class AppointmentInfoRow
    {
        public string Header { get; }
        public string Value { get; }

        public AppointmentInfoRow(string header, string value)
        {
            Header = header;
            Value = value;
        }
    }

    private static List<AppointmentInfoRow> BuildSetterAppointmentInfoRows(EmailSmsDto record)
    {
        return
        [
            new AppointmentInfoRow("Session:", record.InstanceName),
            new AppointmentInfoRow("Course:", $"({record.CourseId}) - {record.CourseName}"),
            new AppointmentInfoRow("Semester:", $"({record.CoursePartId}) - {record.CoursePartName}"),
            new AppointmentInfoRow("Subject:", $"({record.SubjectId}) - {record.SubjectName}"),
            new AppointmentInfoRow("Sets to draw:", record.SetsToBeDrawn?.ToString() ?? string.Empty)
        ];
    }

    private static List<AppointmentInfoRow> BuildModeratorAppointmentInfoRows(EmailSmsDto record, DateTime? appointmentDateTime)
    {
        var dayDate = appointmentDateTime?.ToString("dddd, dd/MM/yyyy", CultureInfo.InvariantCulture) ?? string.Empty;
        var time = appointmentDateTime?.ToString("h:mm tt", CultureInfo.InvariantCulture) ?? string.Empty;

        return
        [
            new AppointmentInfoRow("Session:", record.InstanceName),
            new AppointmentInfoRow("Programme:", $"({record.CourseId}) - {record.CourseName}"),
            new AppointmentInfoRow("Semester:", $"({record.CoursePartId}) - {record.CoursePartName}"),
            new AppointmentInfoRow("Course:", $"({record.SubjectId}) - {record.SubjectName}"),
            new AppointmentInfoRow("Sets to draw:", record.SetsToBeDrawn?.ToString() ?? string.Empty),
            new AppointmentInfoRow("Day & Date:", dayDate),
            new AppointmentInfoRow("Time:", time),
            new AppointmentInfoRow("Mode:", "Online")
        ];
    }

    private static string GetAppointmentLetterTemplateFileName(int? categoryId, bool isSetter, bool isModerator)
    {
        if (categoryId == 58 || isSetter)
            return "QbAppointmentLetter_Setter.docx";

        if (categoryId == 59 || isModerator)
            return "QbAppointmentLetter_Moderator.docx";

        return "QbAppointmentLetter.docx";
    }

    private ScheduleDetail GetScheduleDetail(QuestionAppointment appointment)
    {
        if (appointment == null)
            return null;

        var schedule = _scheduleService.FirstOrDefault(s =>
            (s.InstanceId ?? 0) == (appointment.InstanceId ?? 0) &&
            (s.FacultyId ?? 0) == (appointment.FacultyId ?? 0) &&
            (s.CollegeId ?? 0) == (appointment.CollegeId ?? 0) &&
            (s.CourseId ?? 0) == (appointment.CourseId ?? 0) &&
            (s.CoursePartId ?? 0) == (appointment.CoursePartId ?? 0) &&
            (s.BranchId ?? 0) == (appointment.BranchId ?? 0) &&
            (s.CategoryId ?? 0) == (appointment.CategoryId ?? 0), s => s);

        if (appointment.SubjectId.ToInt() <= 0)
            return schedule?.ScheduleDetails?.FirstOrDefault();

        return schedule?.ScheduleDetails?.FirstOrDefault(d => d.SubjectId == appointment.SubjectId);
    }

    private DateTime? GetAppointmentDateTime(EmailSmsDto record)
    {
        var appointment = FirstOrDefault(a => a.Id == record.AppointmentId, a => a);
        var scheduleDetail = GetScheduleDetail(appointment);
        if (scheduleDetail == null)
            return null;

        var scheduleDate = scheduleDetail.FromDate;
        if (appointment?.CategoryId is 58 or 59)
            scheduleDate = scheduleDetail.ToDate ?? scheduleDetail.FromDate;

        if (scheduleDate == null)
            return null;

        var appointmentDate = scheduleDate.Value;
        if (scheduleDetail.Time.HasValue)
        {
            appointmentDate = appointmentDate.Date
                .AddHours(scheduleDetail.Time.Value.Hours)
                .AddMinutes(scheduleDetail.Time.Value.Minutes);
        }

        return appointmentDate;
    }

    private List<AppointmentInfoRow> BuildAppointmentInfoForLetter(string templateFileName, EmailSmsDto record)
    {
        if (templateFileName == "QbAppointmentLetter_Moderator.docx")
            return BuildModeratorAppointmentInfoRows(record, GetAppointmentDateTime(record));

        return BuildSetterAppointmentInfoRows(record);
    }

    private byte[] CreateAppointmentLetterPdf(EmailSmsDto record, IEnumerable<global::Corno.Data.Corno.Masters.Staff> staffs,
        string templateFileName = "QbAppointmentLetter.docx", List<AppointmentInfoRow> appointmentInfoRows = null)
    {
        var templatePath = HostingEnvironment.MapPath($"~/Content/Templates/{templateFileName}");

        if (string.IsNullOrWhiteSpace(templatePath) || !System.IO.File.Exists(templatePath))
            return CreateFallbackAppointmentLetterPdf(record, staffs);

        var reference = $"Ref No.: BVDU/Exam/{GetFinancialYear(DateTime.Now)}/{record.AppointmentId}";
        var staffAddress = BuildStaffInfoBlock(staffs);
        appointmentInfoRows ??= BuildSetterAppointmentInfoRows(record);
        var completionDate = DateTime.Today.AddDays(25).ToString("dd/MM/yyyy");

        var templateBytes = System.IO.File.ReadAllBytes(templatePath);
        using var templateStream = new MemoryStream();
        templateStream.Write(templateBytes, 0, templateBytes.Length);
        templateStream.Position = 0;

        using (var wordDocument = WordprocessingDocument.Open(templateStream, true))
        {
            ReplacePlaceholder(wordDocument, "Ref No.: BVDU/Exam/2025-2026/235", reference, false);
            ReplacePlaceholder(wordDocument, "{CURRENT_DATE}", DateTime.Today.ToString("dd/MM/yyyy"), false);
            ReplacePlaceholder(wordDocument, "@referenceNo", reference, false);
            ReplacePlaceholder(wordDocument, "{REF_NO}", reference, false);
            ReplacePlaceholder(wordDocument, "@staffAddress", staffAddress, true);
            ReplacePlaceholder(wordDocument, "{STAFF_ADDRESS}", staffAddress, true);
            ReplaceAppointmentInfoPlaceholder(wordDocument, "@appointmentInfo", appointmentInfoRows);
            ReplaceAppointmentInfoPlaceholder(wordDocument, "{APPOINTMENT_INFO}", appointmentInfoRows);
            ReplaceAppointmentInfoPlaceholder(wordDocument, "{Appointment_Info}", appointmentInfoRows);
            ReplacePlaceholder(wordDocument, "@completionDate", completionDate, false);
            ReplacePlaceholder(wordDocument, "{COMPLETION_DATE}", completionDate, false);
        }

        var modifiedDocxBytes = templateStream.ToArray();
        using var richEditServer = new DevExpress.XtraRichEdit.RichEditDocumentServer();
        richEditServer.LoadDocument(modifiedDocxBytes, DevExpress.XtraRichEdit.DocumentFormat.OpenXml);
        ConfigurePdfPageSettings(richEditServer);
        using var pdfStream = new MemoryStream();
        richEditServer.ExportToPdf(pdfStream);
        return pdfStream.ToArray();
    }

    private string SaveAppointmentLetterPdf(byte[] letterPdf, EmailSmsDto record, string roleConstant)
    {
        var letterDirectory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "App_Data", "QuestionAppointmentLetters");
        Directory.CreateDirectory(letterDirectory);

        var roleToken = new string((roleConstant ?? string.Empty)
            .Where(char.IsLetterOrDigit)
            .ToArray());
        if (string.IsNullOrWhiteSpace(roleToken))
            roleToken = "Role";

        var letterPath = Path.Combine(letterDirectory,
            $"AppointmentLetter_{record.AppointmentId}_{record.StaffId}_{roleToken}.pdf");
        System.IO.File.WriteAllBytes(letterPath, letterPdf);
        return letterPath;
    }

    private byte[] CreateFallbackAppointmentLetterPdf(EmailSmsDto record, IEnumerable<global::Corno.Data.Corno.Masters.Staff> staffs)
    {
        using var documentStream = new MemoryStream();
        using (var wordDocument = WordprocessingDocument.Create(documentStream, WordprocessingDocumentType.Document))
        {
            var mainPart = wordDocument.AddMainDocumentPart();
            mainPart.Document = new Document(new Body());
            var body = mainPart.Document.Body;

            var reference = $"Ref No.: BVDU/Exam/{GetFinancialYear(DateTime.Now)}/{record.AppointmentId}";
            body.Append(CreateParagraph(reference, false));
            body.Append(CreateParagraph(string.Empty, false));
            body.Append(CreateParagraph(BuildStaffInfoBlock(staffs), false));
            body.Append(CreateParagraph(string.Empty, false));
            body.Append(CreateBorderlessAppointmentInfoTable(BuildSetterAppointmentInfoRows(record)));
            body.Append(CreateParagraph(string.Empty, false));
            var completionDate = DateTime.Today.AddDays(25).ToString("dd/MM/yyyy");
            body.Append(CreateParagraph($"Completion Date: {completionDate}", false));
        }

        var docxBytes = documentStream.ToArray();
        using var richEditServer = new DevExpress.XtraRichEdit.RichEditDocumentServer();
        richEditServer.LoadDocument(docxBytes, DevExpress.XtraRichEdit.DocumentFormat.OpenXml);
        ConfigurePdfPageSettings(richEditServer);
        using var pdfStream = new MemoryStream();
        richEditServer.ExportToPdf(pdfStream);
        return pdfStream.ToArray();
    }

    private static void ConfigurePdfPageSettings(DevExpress.XtraRichEdit.RichEditDocumentServer richEditServer)
    {
        var section = richEditServer.Document.Sections.FirstOrDefault();
        if (section == null)
            return;

        section.Page.PaperKind = DevExpress.Drawing.Printing.DXPaperKind.A4;
        section.Page.Landscape = false;
    }

    private static void ReplacePlaceholder(WordprocessingDocument document, string placeholder, string replacement, bool allowLineBreaks)
    {
        if (string.IsNullOrEmpty(placeholder))
            return;

        var textElements = document.MainDocumentPart?.Document?.Body?.Descendants<Text>()
            .Where(t => t.Text.Contains(placeholder)).ToList();
        if (textElements == null || textElements.Count == 0)
            return;

        foreach (var text in textElements)
        {
            if (allowLineBreaks && text.Text == placeholder)
            {
                if (text.Parent is not Run run || run.Parent is null)
                {
                    text.Text = text.Text.Replace(placeholder, replacement ?? string.Empty);
                    continue;
                }

                var lines = (replacement ?? string.Empty)
                    .Split([Environment.NewLine], StringSplitOptions.None);
                var parent = run.Parent;
                var insertIndex = parent.ChildElements.ToList().IndexOf(run);
                run.Remove();
                for (var index = 0; index < lines.Length; index++)
                {
                    parent.InsertAt(new Run(new Text(lines[index]) { Space = SpaceProcessingModeValues.Preserve }), insertIndex++);
                    if (index < lines.Length - 1)
                        parent.InsertAt(new Run(new Break()), insertIndex++);
                }

                continue;
            }

            text.Text = text.Text.Replace(placeholder, replacement ?? string.Empty);
        }
    }

    private static void ReplaceAppointmentInfoPlaceholder(WordprocessingDocument document, string placeholder, List<AppointmentInfoRow> rows)
    {
        if (string.IsNullOrEmpty(placeholder) || rows == null || rows.Count == 0)
            return;

        var body = document.MainDocumentPart?.Document?.Body;
        if (body == null)
            return;

        var paragraphs = body.Descendants<Paragraph>()
            .Where(p => p.InnerText.Contains(placeholder))
            .ToList();

        foreach (var paragraph in paragraphs)
        {
            paragraph.InsertAfterSelf(CreateBorderlessAppointmentInfoTable(rows));
            paragraph.Remove();
        }
    }

    private static Table CreateBorderlessAppointmentInfoTable(IEnumerable<AppointmentInfoRow> rows)
    {
        var table = new Table();
        table.AppendChild(new TableProperties(
            new TableBorders(
                new TopBorder { Val = BorderValues.Nil },
                new LeftBorder { Val = BorderValues.Nil },
                new BottomBorder { Val = BorderValues.Nil },
                new RightBorder { Val = BorderValues.Nil },
                new InsideHorizontalBorder { Val = BorderValues.Nil },
                new InsideVerticalBorder { Val = BorderValues.Nil }),
            new TableWidth { Width = "5000", Type = TableWidthUnitValues.Pct }));

        var tableGrid = new TableGrid();
        tableGrid.Append(new GridColumn { Width = "2200" });
        tableGrid.Append(new GridColumn { Width = "7800" });
        table.AppendChild(tableGrid);

        foreach (var row in rows)
        {
            var tableRow = new TableRow();
            tableRow.Append(CreateAppointmentInfoTableCell(row.Header));
            tableRow.Append(CreateAppointmentInfoTableCell(row.Value));
            table.Append(tableRow);
        }

        return table;
    }

    private static TableCell CreateAppointmentInfoTableCell(string text)
    {
        return new TableCell(
            new TableCellProperties(new TableCellBorders(
                new TopBorder { Val = BorderValues.Nil },
                new LeftBorder { Val = BorderValues.Nil },
                new BottomBorder { Val = BorderValues.Nil },
                new RightBorder { Val = BorderValues.Nil })),
            new Paragraph(new Run(new Text(text ?? string.Empty) { Space = SpaceProcessingModeValues.Preserve })));
    }

    private static Paragraph CreateParagraph(string text, bool bold)
    {
        var paragraph = new Paragraph();
        var run = new Run();
        var runProperties = new RunProperties();
        if (bold)
            runProperties.Append(new Bold());
        run.Append(runProperties);
        run.Append(new Text(text ?? string.Empty) { Space = SpaceProcessingModeValues.Preserve });
        paragraph.Append(run);
        return paragraph;
    }

    private Expression<Func<QuestionAppointment, bool>> GetAppointmentPredicate(QuestionAppointmentDto dto)
    {
        Expression<Func<QuestionAppointment, bool>> predicate = p => p.InstanceId == dto.InstanceId;
        if ((dto.FacultyId ?? 0) > 0)
            predicate = predicate.And(s => s.FacultyId == dto.FacultyId);
        if ((dto.CollegeId ?? 0) > 0)
            predicate = predicate.And(s => s.CollegeId == dto.CollegeId);
        if ((dto.CourseId ?? 0) > 0)
            predicate = predicate.And(s => s.CourseId == dto.CourseId);
        if ((dto.CoursePartId ?? 0) > 0)
            predicate = predicate.And(s => s.CoursePartId == dto.CoursePartId);
        if ((dto.BranchId ?? 0) > 0)
            predicate = predicate.And(s => s.BranchId == dto.BranchId);

        if ((dto.SubjectId ?? 0) > 0)
            predicate = predicate.And(s => s.SubjectId == dto.SubjectId);
        if ((dto.CategoryId ?? 0) > 0)
            predicate = predicate.And(s => s.CategoryId == dto.CategoryId);

        return predicate;
    }

    // Builds a query to get all appointments matching the given criteria for email/SMS notification.
    private IQueryable<EmailSmsDto> GetAppointments(QuestionAppointmentDto dto)
    {
        var appointmentPredicate = GetAppointmentPredicate(dto);

        // Query appointments and join with staff, course, course part, and subject for details.
        var query = GetQuery().Where(appointmentPredicate).Include(nameof(QuestionAppointment.QuestionAppointmentDetails)) as IEnumerable<QuestionAppointment>;
        var records = from appointment in query
                      from detail in appointment.QuestionAppointmentDetails.Where(d => d.IsSetter || d.IsChecker || d.IsModerator)
                      join staff in _staffService.GetQuery() on detail.StaffId equals staff.Id
                      join course in _courseService.GetQuery() on appointment.CourseId equals course.Id into courseJoin
                      from course in courseJoin.DefaultIfEmpty()
                      join coursePart in _coursePartService.GetQuery() on appointment.CoursePartId equals coursePart.Id into coursePartJoin
                      from coursePart in coursePartJoin.DefaultIfEmpty()
                      join subject in _subjectService.GetQuery() on appointment.SubjectId equals subject.Id into subjectJoin
                      from subject in subjectJoin.DefaultIfEmpty()
                      join instance in _instanceService.GetQuery() on appointment.InstanceId equals instance.Id into instanceJoin
                      from instance in instanceJoin.DefaultIfEmpty()
                      select new EmailSmsDto
                      {
                          AppointmentId = appointment.Id,
                          CourseId = appointment.CourseId,
                          CoursePartId = appointment.CoursePartId,
                          InstanceName = instance.Name,
                          CourseName = course.Name,
                          CoursePartCode = coursePart.Code,
                          CoursePartName = coursePart.Name,
                          SubjectId = appointment.SubjectId,
                          SubjectCode = subject.Code,
                          SubjectName = subject.Name,
                          StaffId = detail.StaffId,
                          StaffName = staff.Name,
                          MobileNo = staff.Mobile,
                          EmailId = staff.Email,
                          IsSetter = detail.IsSetter,
                          IsChecker = detail.IsChecker,
                          IsModerator = detail.IsModerator,
                          SetsToBeDrawn = appointment.SetsToBeDrawn
                      };

        return records.AsQueryable();
    }

    // Sends email notifications to all staff involved in the appointment (setter/checker/moderator).
    private void SendEmail(QuestionAppointmentDto dto)
    {
        // Get appointments for notification.
        var emailSmsDtos = GetAppointments(dto).ToList();

        var meetingDate = DateTime.Now;
        var emailSettings = GetEmailSettings();

        foreach (var record in emailSmsDtos)
        {
            LogHandler.LogInfo($"Appointment Info : {JsonConvert.SerializeObject(record)}");

            // Skip if not setter, checker, or moderator.
            if (record.IsSetter == false && record.IsChecker == false && record.IsModerator == false)
                continue;
            if (record.SetsToBeDrawn.ToInt() <= 0)
                throw new Exception($"Invalid sets to be drawn for subject : {record.SubjectId}");

            // Ensure email is present before sending.
            if (string.IsNullOrEmpty(record.EmailId))
                throw new Exception(
                    $"Email id is not assigned for staff : ({record.StaffId}) {record.StaffName}, Subject : {record.SubjectId}");

            var roles = new List<string>();
            if (record.IsSetter == true)
                roles.Add(RoleConstants.QuestionSetter);
            if (record.IsChecker == true)
                roles.Add(RoleConstants.QuestionChecker);
            if (record.IsModerator == true)
                roles.Add(RoleConstants.QuestionModerator);

            // Generate credentials once per staff record and assign all selected roles
            var userCredentials = GenerateUserCredentials(record.MobileNo, roles);

            // Get staff list for appointment letter
            var staffIds = emailSmsDtos
                .Where(d => d.SubjectId == record.SubjectId)
                .Select(d => d.StaffId)
                .Distinct()
                .ToList();

            var staffs = _staffService.GetQuery()
                .Where(s => staffIds.Contains(s.Id))
                .ToList();

            if (staffs.Count == 0)
                throw new Exception($"Staff not found for appointment : {record.AppointmentId}");

            // Send setter email if applicable
            if (record.IsSetter == true)
            {
                SendRoleSpecificEmail(dto, record, meetingDate, emailSettings, staffs, 
                    "Question Setter", RoleConstants.QuestionSetter, userCredentials, isSetter: true);
            }

            // Send checker email if applicable
            if (record.IsChecker == true)
            {
                SendRoleSpecificEmail(dto, record, meetingDate, emailSettings, staffs,
                    "Question Checker", RoleConstants.QuestionChecker, userCredentials, isChecker: true);
            }

            // Send moderator email if applicable
            if (record.IsModerator == true)
            {
                SendRoleSpecificEmail(dto, record, meetingDate, emailSettings, staffs,
                    "Moderator", RoleConstants.QuestionModerator, userCredentials, isModerator: true);
            }
        }
    }

    private (string UserName, string Password) GenerateUserCredentials(string mobileNo, List<string> roles)
    {
        if (roles == null || roles.Count == 0)
            throw new Exception("No roles selected for appointment user.");

        roles = roles.Distinct().ToList();
        var user = _userService.CreateUser(mobileNo, roles);
        return (user.UserName, user.Password);
    }

    private void SendRoleSpecificEmail(QuestionAppointmentDto dto, EmailSmsDto record, DateTime meetingDate,
        EmailSetting emailSettings, List<global::Corno.Data.Corno.Masters.Staff> staffs, 
        string staffType, string roleConstant, (string UserName, string Password) credentials,
        bool isSetter = false, bool isChecker = false, bool isModerator = false)
    {
        var emailBody = ConfigurationManager.AppSettings["QuestionEmailBody"];
        var emailSubject = ConfigurationManager.AppSettings["QuestionEmailSubject"];

        if (isModerator)
        {
            emailSubject = ConfigurationManager.AppSettings["QuestionModeratorEmailSubject"];
            emailBody = ConfigurationManager.AppSettings["QuestionModeratorEmailBody"];
        }

        // Replace placeholders in email body with actual values
        emailBody = emailBody.Replace("@instanceName", $"({dto.InstanceId.ToInt()}) {record.InstanceName}");
        emailBody = emailBody.Replace("@courseName", $"({dto.CourseId.ToInt()}) {record.CourseName}");
        emailBody = emailBody.Replace("@coursePartName", $"({record.CoursePartCode}) {record.CoursePartName}");
        emailBody = emailBody.Replace("@subjectName", $"({record.SubjectCode}) {record.SubjectName}");
        emailBody = emailBody.Replace("@meetingDate", meetingDate.ToString("dd/MM/yyyy"));
        emailBody = emailBody.Replace("@setsToBeDrawn", record.SetsToBeDrawn.ToString());
        emailBody = emailBody.Replace("@staffType", staffType);

        // Add credentials (reused for all roles of same staff)
        emailBody = emailBody.Replace("@userName", credentials.UserName);
        emailBody = emailBody.Replace("@password", credentials.Password);

        // Remove question entry instruction for checker/moderator
        if (isChecker || isModerator)
        {
            emailBody = emailBody.Replace("It is requested to enter 5 questions for each unit and each question type.", "");
        }

        emailBody = emailBody.Replace("\n", "<br>");
        emailBody = emailBody.Replace("\\n", "<br>");

        // Set email settings and send email
        emailSettings.To = record.EmailId;
        emailSettings.Subject = emailSubject;
        emailSettings.Body = emailBody;
        emailSettings.EnableSsl = true;

        var templateFileName = GetAppointmentLetterTemplateFileName(dto.CategoryId, isSetter, isModerator);
        var appointmentInfoRows = BuildAppointmentInfoForLetter(templateFileName, record);
        var letterPdf = CreateAppointmentLetterPdf(record, staffs, templateFileName, appointmentInfoRows);
        var letterPath = SaveAppointmentLetterPdf(letterPdf, record, roleConstant);
        using (var attachment = new Attachment(letterPath, "application/pdf"))
        {
            emailSettings.StreamAttachments = [attachment];
            _emailService.SendEmail(emailSettings);
        }

        emailSettings.StreamAttachments = null;
    }
    #endregion

    #region -- Public Methods --

    // Validates the appointment DTO for required fields and details.
    public void ValidateDto(QuestionAppointmentDto dto)
    {
        // Validate Header
        ValidateHeader(dto);

        // Validate only during save.
        if (dto.SetsToBeDrawn.ToInt() <= 0)
            throw new Exception("Invalid sets to be drawn.");

        if (dto.QuestionAppointmentDetailDtos.Count <= 0)
            throw new Exception("No rows in appointment.");
        if (dto.QuestionAppointmentDetailDtos.All(d => null == d.StaffId))
            throw new Exception("All rows are blank.");
    }

    // Gets an existing appointment matching the DTO's criteria.
    public QuestionAppointment GetExisting(QuestionAppointmentDto dto)
    {
        var existing = FirstOrDefault(p =>
            (p.InstanceId ?? 0) == (dto.InstanceId ?? 0) &&
            (p.FacultyId ?? 0) == (dto.FacultyId ?? 0) &&
            (p.CollegeId ?? 0) == (dto.CollegeId ?? 0) &&
            (p.CourseId ?? 0) == (dto.CourseId ?? 0) &&
            (p.CoursePartId ?? 0) == (dto.CoursePartId ?? 0) &&
            (p.BranchId ?? 0) == (dto.BranchId ?? 0) &&
            (p.CategoryId ?? 0) == (dto.CategoryId ?? 0) &&
            (p.SubjectId ?? 0) == (dto.SubjectId ?? 0), a => a);

        return existing;
    }

    // Populates the appointment DTO with staff details for the given subject and college.
    public void GetStaffs(QuestionAppointmentDto dto)
    {
        // Validate Header
        ValidateHeader(dto);
        dto.QuestionAppointmentDetailDtos.Clear();

        var appointment = GetExisting(dto);
        appointment?.Adapt(dto);

        // Get staffs for the subject and college.
        var staffs = _staffService.Get(p => p.StaffSubjectDetails.Any(m =>
                m.CollegeId == dto.CollegeId && m.SubjectId == dto.SubjectId &&
                p.Status != StatusConstants.Closed), p => p).ToList();

        foreach (var staff in staffs)
        {
            var staffSubjectDetail = staff.StaffSubjectDetails.FirstOrDefault(d => d.CollegeId == dto.CollegeId &&
                d.SubjectId == dto.SubjectId);
            if (null == staffSubjectDetail)
                continue;

            var appointmentDetailDto = dto.QuestionAppointmentDetailDtos.FirstOrDefault(a => a.StaffId == staff.Id);
            if (null != appointmentDetailDto)
            {
                appointmentDetailDto.StaffName = $"{staff.Salutation} {staff.Name}";
                appointmentDetailDto.EmailId = staff.Email;
                appointmentDetailDto.MobileNo = staff.Mobile;

                continue;
            }

            dto.QuestionAppointmentDetailDtos.Add(new QuestionAppointmentDetailDto()
            {
                StaffId = staff.Id,
                StaffName = $"{staff.Salutation} {staff.Name}",
                EmailId = staff.Email,
                MobileNo = staff.Mobile,
            });
        }

        // Remove any staff not in the current list.
        var staffIds = staffs.Select(p => p.Id).ToList();
        dto.QuestionAppointmentDetailDtos.RemoveAll(d => !staffIds.Contains(d.StaffId));
    }

    public void UpdateCompletedCount(Question question, int instanceId)
    {
        var appointment = FirstOrDefault(p => p.InstanceId == instanceId &&
                                              p.SubjectId == question.SubjectId && p.QuestionAppointmentDetails.Any(d =>
                                                  d.StaffId == question.StaffId), p => p);
        if (null == appointment)
            throw new Exception("Appointment not found for the question.");

        var appointmentTypeDetail = appointment.QuestionAppointmentTypeDetails.FirstOrDefault(d =>
                d.StaffId == question.StaffId && d.QuestionTypeId == question.QuestionTypeId);
        if (null == appointmentTypeDetail)
            throw new Exception("Appointment type detail not found for the question.");
        if (appointmentTypeDetail.CompletedCount >= appointmentTypeDetail.QuestionCount)
            throw new Exception($"Completed Count {appointmentTypeDetail.CompletedCount} should not exceed question count {appointmentTypeDetail.QuestionCount}");

        appointmentTypeDetail.CompletedCount ??= 0;
        appointmentTypeDetail.CompletedCount += 1;

        UpdateAndSave(appointment);
    }

    // Sends email or SMS notifications based on the type parameter.
    public void SendEmailSms(QuestionAppointmentDto dto, string type)
    {
        // Validate header
        ValidateCommonHeader(dto);

        switch (type)
        {
            case "Email":
                SendEmail(dto);
                break;
            case "SMS":
                //SendSms(model);
                break;
        }
    }

    public int GetStaffQuestionCount(Appointment paperAppointment, int staffId)
    {
        var questionAppointment = GetExisting(paperAppointment);
        if (questionAppointment == null)
            return 0;

        return questionAppointment.QuestionAppointmentTypeDetails
            .Where(d => d.StaffId == staffId)
            .Sum(d => d.CompletedCount ?? 0);
    }

    public QuestionAppointment SyncFromPaperAppointment(Appointment paperAppointment)
    {
        var categoryId = paperAppointment.CategoryId ?? 0;
        if (categoryId is not (58 or 59))
            return null;

        if (paperAppointment.SubjectId.ToInt() <= 0)
            throw new Exception("Invalid Subject.");

        var setsToBeDrawn = GetSetsToBeDrawnFromSchedule(paperAppointment);
        var existing = GetExisting(paperAppointment);
        QuestionAppointment questionAppointment;

        if (existing != null)
        {
            questionAppointment = existing;
            ApplyPaperAppointmentHeader(questionAppointment, paperAppointment, setsToBeDrawn);
            SyncQuestionAppointmentDetails(questionAppointment, paperAppointment, categoryId);
            RegenerateTypeDetails(questionAppointment);
            UpdateAndSave(questionAppointment);
            return questionAppointment;
        }

        questionAppointment = new QuestionAppointment();
        ApplyPaperAppointmentHeader(questionAppointment, paperAppointment, setsToBeDrawn);
        SyncQuestionAppointmentDetails(questionAppointment, paperAppointment, categoryId);
        RegenerateTypeDetails(questionAppointment);
        AddAndSave(questionAppointment);
        return questionAppointment;
    }

    private static void ApplyPaperAppointmentHeader(QuestionAppointment questionAppointment,
        Appointment paperAppointment, int? setsToBeDrawn)
    {
        questionAppointment.InstanceId = paperAppointment.InstanceId;
        questionAppointment.FacultyId = paperAppointment.FacultyId;
        questionAppointment.CollegeId = paperAppointment.CollegeId;
        questionAppointment.CourseId = paperAppointment.CourseId;
        questionAppointment.CoursePartId = paperAppointment.CoursePartId;
        questionAppointment.BranchId = paperAppointment.BranchId;
        questionAppointment.CategoryId = paperAppointment.CategoryId;
        questionAppointment.SubjectId = paperAppointment.SubjectId;
        questionAppointment.SetsToBeDrawn = setsToBeDrawn;
    }

    private QuestionAppointment GetExisting(Appointment appointment)
    {
        return FirstOrDefault(p =>
            (p.InstanceId ?? 0) == (appointment.InstanceId ?? 0) &&
            (p.FacultyId ?? 0) == (appointment.FacultyId ?? 0) &&
            (p.CollegeId ?? 0) == (appointment.CollegeId ?? 0) &&
            (p.CourseId ?? 0) == (appointment.CourseId ?? 0) &&
            (p.CoursePartId ?? 0) == (appointment.CoursePartId ?? 0) &&
            (p.BranchId ?? 0) == (appointment.BranchId ?? 0) &&
            (p.CategoryId ?? 0) == (appointment.CategoryId ?? 0) &&
            (p.SubjectId ?? 0) == (appointment.SubjectId ?? 0), a => a);
    }

    private int? GetSetsToBeDrawnFromSchedule(Appointment appointment)
    {
        var schedule = _scheduleService.FirstOrDefault(s =>
            (s.InstanceId ?? 0) == (appointment.InstanceId ?? 0) &&
            (s.FacultyId ?? 0) == (appointment.FacultyId ?? 0) &&
            (s.CollegeId ?? 0) == (appointment.CollegeId ?? 0) &&
            (s.CourseId ?? 0) == (appointment.CourseId ?? 0) &&
            (s.CoursePartId ?? 0) == (appointment.CoursePartId ?? 0) &&
            (s.BranchId ?? 0) == (appointment.BranchId ?? 0) &&
            (s.CategoryId ?? 0) == (appointment.CategoryId ?? 0), s => s);

        return schedule?.ScheduleDetails
            .FirstOrDefault(d => d.SubjectId == appointment.SubjectId)?.SetsToBeDrawn;
    }

    private static bool ShouldSyncPaperAppointmentDetail(AppointmentDetail detail, int categoryId)
    {
        if (categoryId == 58)
            return detail.IsPaperSetter && detail.IsChairman;
        if (categoryId == 59)
            return detail.IsPaperSetter && detail.IsChairman && detail.IsModerator;
        return false;
    }

    private static void SyncQuestionAppointmentDetails(QuestionAppointment questionAppointment,
        Appointment paperAppointment, int categoryId)
    {
        var eligibleDetails = paperAppointment.AppointmentDetails
            .Where(d => ShouldSyncPaperAppointmentDetail(d, categoryId))
            .ToList();

        questionAppointment.QuestionAppointmentDetails.RemoveAll(d => eligibleDetails.All(e => e.StaffId != d.StaffId));

        foreach (var paperDetail in eligibleDetails)
        {
            var existingDetail = questionAppointment.QuestionAppointmentDetails
                .FirstOrDefault(d => d.StaffId == paperDetail.StaffId);
            if (existingDetail == null)
            {
                questionAppointment.QuestionAppointmentDetails.Add(new QuestionAppointmentDetail
                {
                    StaffId = paperDetail.StaffId,
                    IsSetter = categoryId == 58,
                    IsChecker = false,
                    IsModerator = categoryId == 59,
                    EmailCount = paperDetail.EmailCount,
                    SmsCount = paperDetail.SmsCount
                });
                continue;
            }

            existingDetail.IsSetter = categoryId == 58;
            existingDetail.IsChecker = false;
            existingDetail.IsModerator = categoryId == 59;
            existingDetail.EmailCount = paperDetail.EmailCount;
            existingDetail.SmsCount = paperDetail.SmsCount;
        }
    }

    private void RegenerateTypeDetails(QuestionAppointment appointment)
    {
        var existingProgress = appointment.QuestionAppointmentTypeDetails
            .Select(d => new
            {
                d.PaperCategoryId,
                d.QuestionTypeId,
                d.StaffId,
                d.CompletedCount
            })
            .ToList();

        appointment.QuestionAppointmentTypeDetails.Clear();

        var structures = _structureService.Get(p => p.SubjectId == appointment.SubjectId, p => p).ToList();
        if (!structures.Any())
            throw new Exception($"No structure found for subjectId: {appointment.SubjectId}");

        var staffIds = appointment.QuestionAppointmentDetails
            .Select(d => d.StaffId)
            .Where(id => id.HasValue)
            .Distinct()
            .ToList();
        if (!staffIds.Any())
            staffIds.Add(null);

        foreach (var structure in structures)
        {
            var groups = structure.StructureDetails.GroupBy(p => p.QuestionTypeId);
            foreach (var group in groups)
            {
                foreach (var staffId in staffIds)
                {
                    var questionTypeId = group.FirstOrDefault()?.QuestionTypeId;
                    var existingDetail = existingProgress.FirstOrDefault(d =>
                        d.PaperCategoryId == structure.PaperCategoryId &&
                        d.QuestionTypeId == questionTypeId &&
                        d.StaffId == staffId);

                    appointment.QuestionAppointmentTypeDetails.Add(new QuestionAppointmentTypeDetail
                    {
                        PaperCategoryId = structure.PaperCategoryId,
                        QuestionTypeId = questionTypeId,
                        StaffId = staffId,
                        QuestionCount = group.Sum(d => d.NofOptions) * appointment.SetsToBeDrawn,
                        CompletedCount = existingDetail?.CompletedCount
                    });
                }
            }
        }
    }
    #endregion
}