using System.Data.Entity;
using System.Linq;
using Corno.Data.Helpers;
using Corno.Reports.Base;
using Corno.Services.Bootstrapper;
using Corno.Services.Corno.Masters.Interfaces;
using Corno.Services.Corno.Paper_Setting.Interfaces;

namespace Corno.Education.Areas.Paper_Setting.Reports.Bill;

public partial class RemunerationPaidExaminerWiseRpt : BaseReport
{
    public RemunerationPaidExaminerWiseRpt(Data.Corno.Paper_Setting.Models.Appointment appointment)
    {
        // Required for telerik Reporting designer support
        InitializeComponent();

        _appointment = appointment;

        /*sdsMain.ConnectionString = ApplicationGlobals.ConnectionString;
        sdsMain.SelectCommand = sdsMain.SelectCommand.Replace("@InstanceId", ApplicationGlobals.InstanceId.ToString());

        ReportHelper.CreateFacultyParameter(this);
        ReportHelper.CreateCollegeParameter(this);*/
    }

    #region -- Data Members --
    private readonly Data.Corno.Paper_Setting.Models.Appointment _appointment;
    #endregion

    private void RemunerationPaidExaminerWiseRpt_NeedDataSource(object sender, System.EventArgs e)
    {
        if (sender is not Telerik.Reporting.Processing.Report report) return;

        var fromDate = report.Parameters["FromDate"].Value.ToDateTime().Date;
        // Make the upper bound exclusive for an index-friendly range filter
        var toDateExclusive = report.Parameters["ToDate"].Value.ToDateTime().Date.AddDays(1);

        var appointmentService = Bootstrapper.Get<IAppointmentService>();
        var staffService = Bootstrapper.Get<IStaffService>();
        var facultyService = Bootstrapper.Get<IFacultyService>();
        var collegeService = Bootstrapper.Get<ICollegeService>();

        // SubjectCategoryId IN (2,53,54)
        var allowedCategories = new[] { 2, 53, 54 };

        // Base query: join appointments with their bill details and appointment details,
        // and filter in a way that stays index-friendly on BillDate.
        var query = from appointment in appointmentService.GetQuery()
                    from bill in appointment.AppointmentBillDetails
                    from detail in appointment.AppointmentDetails
                    where appointment.InstanceId == _appointment.InstanceId
                          && allowedCategories.Contains(appointment.CategoryId ?? 0)
                          && bill.BillDate >= fromDate
                          && bill.BillDate < toDateExclusive
                          && detail.StaffId == bill.StaffId
                          && detail.IsPaperSetter
                          && (detail.IsInternal ?? false)
                    select new
                    {
                        appointment.FacultyId,
                        appointment.CollegeId,
                        bill.StaffId,
                        bill.Travel,
                        bill.SetsDrawn,
                        bill.CourseFee,
                        bill.ChairmanAllowance,
                        bill.TranslationCharges,
                        detail.IsChairman
                    };

        // WHERE Bill.FacultyId IN (@FacultyId) AND Bill.CollegeId IN (@CollegeId)
        if ((_appointment.FacultyId ?? 0) > 0)
            query = query.Where(x => x.FacultyId == _appointment.FacultyId);

        if ((_appointment.CollegeId ?? 0) > 0)
            query = query.Where(x => x.CollegeId == _appointment.CollegeId);

        // Group BY FacultyId, CollegeId, StaffId and compute aggregates in SQL
        var grouped = query
            .GroupBy(x => new { x.FacultyId, x.CollegeId, x.StaffId })
            .Select(g => new
            {
                g.Key.FacultyId,
                g.Key.CollegeId,
                g.Key.StaffId,
                Travel = g.Sum(x => x.Travel ?? 0d),
                Remuneration = g.Sum(x =>
                    (x.SetsDrawn ?? 0) * (x.CourseFee ?? 0d) +
                    (x.ChairmanAllowance ?? 0d) +
                    (x.TranslationCharges ?? 0d)),
                IsChairman = g.Max(x => x.IsChairman ? 1 : 0) == 1
            })
            .ToList();

        if (!grouped.Any())
            return;

        // Load master data for names
        var staffIds = grouped.Select(x => x.StaffId).Distinct().ToList();
        var facultyIds = grouped.Select(x => x.FacultyId).Distinct().ToList();
        var collegeIds = grouped.Select(x => x.CollegeId).Distinct().ToList();

        var staffs = staffService.Get(p => staffIds.Contains(p.Id), p => p).ToList();
        var faculties = facultyService.Get(p => facultyIds.Contains(p.Id), p => p).ToList();
        var colleges = collegeService.Get(p => collegeIds.Contains(p.Id), p => p).ToList();

        // Final projection with names, ordered for display
        var dataSource = grouped
            .Select(g =>
            {
                var faculty = faculties.FirstOrDefault(f => f.Id == g.FacultyId);
                var college = colleges.FirstOrDefault(c => c.Id == g.CollegeId);
                var staff = staffs.FirstOrDefault(s => s.Id == g.StaffId);

                var staffName = staff != null
                    ? $"{staff.Salutation} {staff.Name}".Trim()
                    : string.Empty;

                if (g.IsChairman)
                    staffName = $"{staffName} (Chairman)";

                return new
                {
                    FacultyId = g.FacultyId ?? 0,
                    FacultyName = faculty?.Name ?? string.Empty,
                    CollegeId = g.CollegeId ?? 0,
                    CollegeName = college?.Name ?? string.Empty,
                    StaffId = g.StaffId ?? 0,
                    StaffName = staffName,
                    g.Travel,
                    g.Remuneration
                };
            })
            .OrderBy(x => x.CollegeName)
            .ThenBy(x => x.StaffName)
            .ToList();

        if (!dataSource.Any())
            return;

        table1.DataSource = dataSource;
    }
}