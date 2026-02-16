using System.Collections.Generic;

namespace Corno.Education.Areas.Transactions.Dtos;

public class ValueAddedCourseDto
{
    public string Prn { get; set; }
    public string StudentName { get; set; }

    public int InstanceId { get; set; }
    public string InstanceName { get; set; }

    public int CollegeId { get; set; }
    public string CollegeName { get; set; }

    public int CourseId { get; set; }
    public string CourseName { get; set; }

    public int BranchId { get; set; }
    public string BranchName { get; set; }

    public List<ValueAddedCourseSubjectDto> Subjects { get; set; } = [];
}

