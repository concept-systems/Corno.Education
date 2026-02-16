using System;

namespace Corno.Data.Corno.Question_Bank_V2.Dtos
{
    [Serializable]
    public class QB_AppointmentIndexDto
    {
        public int Id { get; set; }
        public string AppointmentCode { get; set; }
        public string SubjectName { get; set; }
        public int NoOfPapers { get; set; }
        public DateTime? AppointmentDate { get; set; }
        public string Status { get; set; }
        public bool EmailSent { get; set; }
        public bool SmsSent { get; set; }
        public bool WhatsAppSent { get; set; }
        public DateTime? CreatedDate { get; set; }
    }
}
