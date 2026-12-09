using System.Linq;
using Corno.Data.Corno.Masters;
using Corno.Services.Corno.Masters.Interfaces;

namespace Corno.Services.Corno.Masters;

public class StaffService : MainMasterService<Staff>, IStaffService
{
    #region -- Constructors --
    public StaffService()
    {
        SetIncludes(nameof(Staff.StaffSubjectDetails));
    }
    #endregion

    #region -- Public Methods --
    public bool AddStaffSubject(int staffId, int facultyId, int collegeId, int courseId, int coursePartId,
        int subjectId, bool? isInternal = false)
    {
        var staff = Get(p => p.Id == staffId, p => p).FirstOrDefault();
        if (staff == null)
            return false;

        if (staff.StaffSubjectDetails.Any(d => d.CollegeId == collegeId && d.SubjectId == subjectId))
            return true;

        staff.StaffSubjectDetails.Add(new StaffSubjectDetail
        {
            Id = 0,
            StaffId = staffId,
            FacultyId = facultyId,
            CollegeId = collegeId,
            CourseId = courseId,
            CoursePartId = coursePartId,
            SubjectId = subjectId,
            IsInternal = isInternal ?? false,
            IsBarred = false
        });

        UpdateAndSave(staff);
        return true;
    }
    #endregion
}