using Corno.Reports.Base;

namespace Corno.Concept.PaperSetting.Reports.Bill;

public partial class RemunerationPaidExaminer1Rpt : BaseReport
{
    public RemunerationPaidExaminer1Rpt()
    {
        // Required for telerik Reporting designer support
        InitializeComponent();

        ReportHelper.CreateFacultyParameter(this, true);
        ReportHelper.CreateCollegeParameter(this, true);

        sdsMain.SelectCommand = sdsMain.SelectCommand.Replace("@InstanceId", ApplicationGlobals.InstanceId.ToString());
    }
}