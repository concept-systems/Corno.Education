using System;
using System.Drawing;
using System.Linq;
using System.Linq.Expressions;
using Corno.Data.Helpers;
using Corno.Education.Properties;
using Corno.Logger;
using Corno.Reports;
using Corno.Reports.Base;
using Corno.Services.Bootstrapper;
using Corno.Services.Corno.Paper_Setting.Interfaces;
using LinqKit;

namespace Corno.Education.Areas.Paper_Setting.Reports.Bill;

public partial class RemunerationRpt : BaseReport
{
    public RemunerationRpt(Data.Corno.Paper_Setting.Models.Appointment appointment)
    {
        InitializeComponent();

        var imageConverter = new ImageConverter();
        pictureBox1.Value = imageConverter.ConvertFrom(Resources.logo1_min);
        pictureBox2.Value = imageConverter.ConvertFrom(Resources.logo2_min);

        var appointmentService = Bootstrapper.Get<IAppointmentService>();

        Expression<Func<Data.Corno.Paper_Setting.Models.Appointment, bool>> appointmentPredicate = p =>
            (p.InstanceId ?? 0) == (appointment.InstanceId ?? 0) &&
            (p.FacultyId ?? 0) == (appointment.FacultyId ?? 0) &&
            (p.CollegeId ?? 0) == (appointment.CollegeId ?? 0) &&
            (p.CourseId ?? 0) == (appointment.CourseId ?? 0) &&
            (p.CoursePartId ?? 0) == (appointment.CoursePartId ?? 0) &&
            (p.CategoryId ?? 0) == (appointment.CategoryId ?? 0) &&
            (p.SubjectId ?? 0) == (appointment.SubjectId ?? 0) &&
            p.AppointmentDetails.Any(d => d.IsPaperSetter && d.StaffId == appointment.StaffId);
        if ((appointment.BranchId ?? 0) > 0)
            appointmentPredicate = appointmentPredicate.And(s => s.BranchId == appointment.BranchId);

        var appointments = appointmentService.Get(appointmentPredicate, p => p).ToList();

        Expression<Func<Data.Corno.Paper_Setting.Models.Schedule, bool>> schedulePredicate = p =>
            (p.InstanceId ?? 0) == (appointment.InstanceId ?? 0) &&
            (p.FacultyId ?? 0) == (appointment.FacultyId ?? 0) &&
            (p.CollegeId ?? 0) == (appointment.CollegeId ?? 0) &&
            (p.CourseId ?? 0) == (appointment.CourseId ?? 0);
        if ((appointment.BranchId ?? 0) > 0)
            schedulePredicate = schedulePredicate.And(s => s.BranchId == appointment.BranchId);

        var scheduleService = Bootstrapper.Get<IScheduleService>();
        var schedules = scheduleService.Get(schedulePredicate, p => p).ToList();

        var dataSource = appointmentService.GetData(appointments, schedules, false, appointment.BranchId)
            .Where(d => d.StaffId == appointment.StaffId).ToList();

        dataSource.ForEach(d =>
        {
            var courseFee = d.BillModel.CourseFee;
            var setsDrawn = d.BillModel.SetsDrawn;
            var chairmanAllowance = d.BillModel.ChairmanAllowance;
            var hindiFee = d.BillModel.HindiFee;
            var marathiFee = d.BillModel.MarathiFee;
            var modelAnswersFee = d.BillModel.ModelAnswersFee;
            var courseFeeAmount = courseFee.ToDouble() * setsDrawn.ToDouble();
            var totalAmount = courseFeeAmount + chairmanAllowance.ToDouble() + hindiFee.ToDouble() +
                              marathiFee.ToDouble() + modelAnswersFee.ToDouble();

            LogHandler.LogInfo(
                $"RemunerationRpt AmountInWords fields | StaffId: {d.StaffId} | CourseFee: {courseFee} | SetsDrawn: {setsDrawn} | CourseFee*SetsDrawn: {courseFeeAmount} | ChairmanAllowance: {chairmanAllowance} | HindiFee: {hindiFee} | MarathiFee: {marathiFee} | ModelAnswersFee: {modelAnswersFee} | Total: {totalAmount}");
        });

        dataSource.ForEach(d => d.InWords = TelerikReportHelper.GetAmountInWords(
            d.BillModel.Ta.ToDouble() + d.BillModel.Da.ToDouble() + d.BillModel.Travel.ToDouble()));

        if (dataSource.Count <= 0)
            return;

        DataSource = dataSource;
    }

    public static int RoundToNearestZero(double? value)
    {
        return (int)Math.Round(value ?? 0, 1);
    }

    public static string GetAmountInWords(double? value)
    {
        LogHandler.LogInfo($"GetAmountInWords called with value: {value}");

        return TelerikReportHelper.GetAmountInWords(value.ToDouble());
    }
}
