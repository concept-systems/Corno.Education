using System.Linq;
using Corno.Data.Helpers;
using Corno.Education.Areas.Paper_Setting.Dtos.Bill;
using Corno.Reports.Base;
using Corno.Services.Bootstrapper;
using Corno.Services.Corno.Masters.Interfaces;
using Corno.Services.Corno.Paper_Setting.Interfaces;

namespace Corno.Education.Areas.Paper_Setting.Reports.Bill;

public partial class ExaminerListRpt : BaseReport
{
    public ExaminerListRpt(Data.Corno.Paper_Setting.Models.Appointment appointment)
    {
        InitializeComponent();
        _appointment = appointment;
    }

    private readonly Data.Corno.Paper_Setting.Models.Appointment _appointment;

    private void ExaminerListRpt_NeedDataSource(object sender, System.EventArgs e)
    {
        if (sender is not Telerik.Reporting.Processing.Report report) return;

        var fromDate = report.Parameters["FromDate"].Value.ToDateTime().Date;
        var toDateExclusive = report.Parameters["ToDate"].Value.ToDateTime().Date.AddDays(1);

        var appointmentService = Bootstrapper.Get<IAppointmentService>();
        var staffService = Bootstrapper.Get<IStaffService>();
        var courseService = Bootstrapper.Get<ICourseService>();
        var coursePartService = Bootstrapper.Get<ICoursePartService>();
        var subjectService = Bootstrapper.Get<ISubjectService>();

        var query = from appointment in appointmentService.GetQuery()
                    from bill in appointment.AppointmentBillDetails
                    from detail in appointment.AppointmentDetails
                    where appointment.InstanceId == _appointment.InstanceId
                          && bill.BillDate >= fromDate
                          && bill.BillDate < toDateExclusive
                          && detail.StaffId == bill.StaffId
                          && detail.IsPaperSetter
                          && (detail.IsInternal ?? false)
                    select new
                    {
                        appointment.FacultyId,
                        appointment.CollegeId,
                        appointment.CourseId,
                        appointment.CoursePartId,
                        appointment.SubjectId,
                        bill.StaffId,
                        bill.BillDate,
                        bill.SetsDrawn,
                        detail.IsChairman
                    };

        if ((_appointment.FacultyId ?? 0) > 0)
            query = query.Where(x => x.FacultyId == _appointment.FacultyId);
        if ((_appointment.CollegeId ?? 0) > 0)
            query = query.Where(x => x.CollegeId == _appointment.CollegeId);
        if ((_appointment.CourseId ?? 0) > 0)
            query = query.Where(x => x.CourseId == _appointment.CourseId);
        if ((_appointment.CoursePartId ?? 0) > 0)
            query = query.Where(x => x.CoursePartId == _appointment.CoursePartId);

        var rows = query.ToList();
        if (!rows.Any())
            return;

        var staffIds = rows.Select(x => x.StaffId).Where(id => id.HasValue).Distinct().ToList();
        var courseIds = rows.Select(x => x.CourseId).Where(id => id.HasValue).Distinct().ToList();
        var coursePartIds = rows.Select(x => x.CoursePartId).Where(id => id.HasValue).Distinct().ToList();
        var subjectIds = rows.Select(x => x.SubjectId).Where(id => id.HasValue).Distinct().ToList();

        var staffs = staffService.Get(p => staffIds.Contains(p.Id), p => p).ToList();
        var courses = courseService.Get(p => courseIds.Contains(p.Id), p => p).ToList();
        var courseParts = coursePartService.Get(p => coursePartIds.Contains(p.Id), p => p).ToList();
        var subjects = subjectService.Get(p => subjectIds.Contains(p.Id), p => p).ToList();

        var dataSource = rows
            .Select(row =>
            {
                var staff = staffs.FirstOrDefault(s => s.Id == row.StaffId);
                var course = courses.FirstOrDefault(c => c.Id == row.CourseId);
                var coursePart = courseParts.FirstOrDefault(c => c.Id == row.CoursePartId);
                var subject = subjects.FirstOrDefault(s => s.Id == row.SubjectId);

                var examinerName = staff != null
                    ? $"{staff.Salutation} {staff.Name}".Trim()
                    : string.Empty;
                if (row.IsChairman && !string.IsNullOrWhiteSpace(examinerName))
                    examinerName = $"{examinerName} (Chairman)";

                var staffIdDisplay = row.StaffId.HasValue ? $"({row.StaffId})" : string.Empty;
                var mobileNo = staff?.Mobile ?? string.Empty;
                var examinerDisplay = string.Join("\r\n", new[]
                {
                    examinerName,
                    staffIdDisplay,
                    mobileNo
                }.Where(part => !string.IsNullOrWhiteSpace(part)));

                var programmeName = course != null
                    ? $"({course.Id}) {course.Name}"
                    : string.Empty;
                var semester = coursePart != null
                    ? $"({coursePart.Code}) {coursePart.Name}"
                    : string.Empty;
                var subjectName = subject != null
                    ? $"({subject.Code}) {subject.Name}"
                    : string.Empty;

                return new ExaminerListDto
                {
                    ExaminerName = examinerName,
                    StaffIdDisplay = staffIdDisplay,
                    MobileNo = mobileNo,
                    ExaminerDisplay = examinerDisplay,
                    BillDate = row.BillDate,
                    ProgrammeName = programmeName,
                    Semester = semester,
                    SubjectName = subjectName,
                    SetsDrawn = row.SetsDrawn ?? 0
                };
            })
            .OrderBy(x => x.ExaminerName)
            .ThenBy(x => x.BillDate)
            .ThenBy(x => x.SubjectName)
            .ToList();

        if (!dataSource.Any())
            return;

        table1.DataSource = dataSource;
    }
}
