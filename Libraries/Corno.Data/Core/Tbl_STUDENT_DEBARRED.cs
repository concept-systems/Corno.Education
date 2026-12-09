using System;
using System.ComponentModel.DataAnnotations;

namespace Corno.Data.Core;

public class Tbl_STUDENT_DEBARRED
{
    [Key]
    public int Id { get; set; }

    public string Chr_FK_PRN_NO { get; set; }
    public short? Num_FK_COPRT_NO { get; set; }
    public short? Num_FK_INST_NO { get; set; }
    public int? CertificateId { get; set; }
    public int? Num_PK_CO_CD { get; set; }
    public int? Num_PK_FA_CD { get; set; }
    public int? Num_PK_COLLEGE_CD { get; set; }
    public int? Num_PK_DistCenter_ID { get; set; }
    public int? Num_PK_BR_CD { get; set; }
    public string Description { get; set; }
    public DateTime? Meeting_Date { get; set; }
    public string Punishment { get; set; }
    public DateTime? Link_sent_date { get; set; }
    public double? Fine_Amount { get; set; }
    public string Transaction_ID { get; set; }
    public DateTime? Transaction_Date { get; set; }
    public double? Transaction_Amount { get; set; }
    public string Num_MOBILE { get; set; }
    public string Chr_Student_Email { get; set; }
    public string Checked_and_Verified_by { get; set; }
    public string Meeting_Type { get; set; }
    public string Var_USR_NM { get; set; }
    public DateTime? Dtm_DTE_CR { get; set; }
    public DateTime? Dtm_DTE_UP { get; set; }
}
