using System;

namespace Corno.Data.Corno.Question_Bank_V2.Dtos
{
    [Serializable]
    public class QB_QuestionBankIndexDto
    {
        public int Id { get; set; }
        public string QuestionCode { get; set; }
        public string SubjectName { get; set; }
        public string QuestionTypeName { get; set; }
        public string DifficultyLevelName { get; set; }
        public string TaxonomyLevelName { get; set; }
        public decimal? Marks { get; set; }
        public string Status { get; set; }
        public DateTime? CreatedDate { get; set; }
    }
}
