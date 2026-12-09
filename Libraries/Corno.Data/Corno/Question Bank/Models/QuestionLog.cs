using System;
using System.ComponentModel.DataAnnotations;
using Corno.Data.Common;

namespace Corno.Data.Corno.Question_Bank.Models;

[Serializable]
public class QuestionLog : BaseModel
{
    #region -- Properties --
    [Required]
    public int? QuestionId { get; set; }

    public int? InstanceId { get; set; }

    public int? PaperId { get; set; }

    public DateTime? Date { get; set; } = DateTime.Now;

    public string Remarks { get; set; }

    public virtual Question Question { get; set; }
    #endregion

    #region -- Methods --
    public override void Copy(BaseModel other)
    {
        if (other is not QuestionLog model) return;

        base.Copy(other);

        QuestionId = model.QuestionId;
        InstanceId = model.InstanceId;
        PaperId = model.PaperId;
        Date = model.Date;
        Remarks = model.Remarks;
    }
    #endregion
}
