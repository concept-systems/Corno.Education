using System;

namespace Corno.Data.Corno.Question_Bank_V2.Dtos
{
    [Serializable]
    public class QB_PaperGenerationIndexDto
    {
        public int Id { get; set; }
        public string PaperCode { get; set; }
        public int? SetNumber { get; set; }
        public string PaperType { get; set; }
        public decimal? MaxMarks { get; set; }
        public string Status { get; set; }
        public DateTime? GeneratedDate { get; set; }
        public DateTime? DrawnDate { get; set; }
    }
}
