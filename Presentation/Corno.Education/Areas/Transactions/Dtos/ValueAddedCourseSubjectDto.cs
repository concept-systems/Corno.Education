using System;

namespace Corno.Education.Areas.Transactions.Dtos;

public class ValueAddedCourseSubjectDto
{
    public int SerialNo { get; set; }
    public int SubjectId { get; set; }
    public string SubjectName { get; set; }
    public double MaximumCredits { get; set; }
    public DateTime? CompletedDate { get; set; }
    public bool IsCompleted { get; set; }
    public string GradeObtained { get; set; }
}

