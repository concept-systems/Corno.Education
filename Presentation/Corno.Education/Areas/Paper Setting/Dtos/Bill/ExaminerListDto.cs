using System;

namespace Corno.Education.Areas.Paper_Setting.Dtos.Bill;

public class ExaminerListDto
{
    public string ExaminerName { get; set; }
    public string StaffIdDisplay { get; set; }
    public string MobileNo { get; set; }
    public string ExaminerDisplay { get; set; }
    public DateTime? BillDate { get; set; }
    public string ProgrammeName { get; set; }
    public string Semester { get; set; }
    public string SubjectName { get; set; }
    public int SetsDrawn { get; set; }
}
