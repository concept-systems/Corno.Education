using Corno.Data.Corno.Masters;
using Corno.Services.Corno.Interfaces;

namespace Corno.Services.Corno.Masters.Interfaces;

public interface IStaffService : IMainMasterService<Staff>
{
    bool AddStaffSubject(int staffId, int facultyId, int collegeId, int courseId, int coursePartId,
        int subjectId, bool? isInternal = false);
}