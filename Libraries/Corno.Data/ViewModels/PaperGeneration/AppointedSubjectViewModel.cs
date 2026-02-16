namespace Corno.Data.ViewModels.PaperGeneration;

/// <summary>
/// ViewModel for displaying appointed subjects with appointment details
/// </summary>
public class AppointedSubjectViewModel
{
    public int? SubjectId { get; set; }
    public int? FacultyId { get; set; }
    public int? CourseId { get; set; }
    public int? CoursePartId { get; set; }
    public int? BranchId { get; set; }
    
    public string SubjectName { get; set; }
    public string FacultyName { get; set; }
    public string CourseName { get; set; }
    public string CoursePartName { get; set; }
    public string BranchName { get; set; }
    
    public int SetsToBeDrawn { get; set; }
}
