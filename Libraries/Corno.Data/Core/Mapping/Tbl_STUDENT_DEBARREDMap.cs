using System.ComponentModel.DataAnnotations.Schema;
using System.Data.Entity.ModelConfiguration;

namespace Corno.Data.Core.Mapping;

public class Tbl_STUDENT_DEBARREDMap : EntityTypeConfiguration<Tbl_STUDENT_DEBARRED>
{
    public Tbl_STUDENT_DEBARREDMap()
    {
        ToTable("Tbl_STUDENT_DEBARRED");
        HasKey(t => t.Id);

        Property(t => t.Id).HasDatabaseGeneratedOption(DatabaseGeneratedOption.Identity);
        Property(t => t.Chr_FK_PRN_NO).HasMaxLength(20).IsRequired();
        Property(t => t.Description).HasMaxLength(1000);
        Property(t => t.Punishment).HasMaxLength(500);
        Property(t => t.Transaction_ID).HasMaxLength(50);
        Property(t => t.Num_MOBILE).HasMaxLength(20);
        Property(t => t.Chr_Student_Email).HasMaxLength(100);
        Property(t => t.Checked_and_Verified_by).HasMaxLength(200);
        Property(t => t.Meeting_Type).HasMaxLength(50);
        Property(t => t.Var_USR_NM).HasMaxLength(50);
    }
}
