using System.Collections.Generic;

namespace Corno.Services.Corno.Question_Bank.Models;

public class PaperAnalysisDto
{
    public int Id { get; set; }

    public List<PaperAnalysisDifficultyDto> DifficultyDtos { get; set; } = new();
    public List<PaperAnalysisTaxonomyDto> TaxonomyDtos { get; set; } = new();
    public List<PaperAnalysisChapterDto> ChapterDtos { get; set; } = new();
}

public class PaperAnalysisDifficultyDto
{
    public int DifficultyLevelId { get; set; }
    public string DifficultyLevelName { get; set; } = string.Empty;
    public int Count { get; set; }
    public double Percentage { get; set; }
}

public class PaperAnalysisTaxonomyDto
{
    public int SerialNo { get; set; }
    public string TaxonomyName { get; set; } = string.Empty;
    public int Count { get; set; }
    public double Percentage { get; set; }
}

public class PaperAnalysisChapterDto
{
    public int SerialNo { get; set; }
    public string ChapterName { get; set; } = string.Empty;
    public int Count { get; set; }
    public double Percentage { get; set; }
}
