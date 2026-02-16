using System.Collections.Generic;

namespace Corno.Data.ViewModels.PaperGeneration;

/// <summary>
/// Wrapper ViewModel for PaperGeneration Index page containing both grids
/// </summary>
public class PaperGenerationIndexViewModel
{
    public List<AppointedSubjectViewModel> AppointedSubjects { get; set; } = new();
    public List<GeneratedPaperViewModel> GeneratedPapers { get; set; } = new();
}
