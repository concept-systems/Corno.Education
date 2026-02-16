namespace Corno.Data.ViewModels.PaperGeneration;

/// <summary>
/// ViewModel for displaying generated papers
/// </summary>
public class GeneratedPaperViewModel
{
    public int? Id { get; set; }
    public int? InstanceId { get; set; }
    public int? FacultyId { get; set; }
    public int? CourseId { get; set; }
    public int? CoursePartId { get; set; }
    public int? BranchId { get; set; }
    public int? SubjectId { get; set; }
    public int? PaperCategoryId { get; set; }
    
    public string FacultyName { get; set; }
    public string CourseName { get; set; }
    public string CoursePartName { get; set; }
    public string BranchName { get; set; }
    public string SubjectName { get; set; }
    public string PaperCategoryName { get; set; }
    
    public int SerialNo { get; set; }
    public string Status { get; set; }
}
