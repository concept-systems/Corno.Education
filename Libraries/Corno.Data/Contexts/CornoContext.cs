using Corno.Data.Admin;
using Microsoft.AspNet.Identity.EntityFramework;
using System.Data.Entity;
using Corno.Data.Common;
using Corno.Data.Core;
using Corno.Data.Core.Mapping;
using Corno.Data.Corno;
using Corno.Data.Corno.Mapping;
using Corno.Data.Corno.Masters;
using Corno.Data.Corno.Online_Education;
using Corno.Data.Corno.Paper_Setting.Models;
using Corno.Data.Corno.Question_Bank.Models;
using Corno.Data.Corno.Certificates;
using Corno.Data.Payment;

namespace Corno.Data.Contexts;

/// <summary>
/// Single DbContext for the app: domain data + Identity (AspNetUsers, AspNetRoles, etc.).
/// Replaces the former ApplicationDbContext to avoid a second EF model on cold start.
/// </summary>
public class CornoContext : IdentityDbContext<ApplicationUser>
{
    #region -- Constructors --
    public CornoContext(string connectionString)
        : base(connectionString, throwIfV1Schema: false)
    {
    }

    public CornoContext()
        : base("DefaultConnection", throwIfV1Schema: false)
    {
    }
    #endregion

    #region -- Data Members --

    public DbSet<EnvironmentStudy> EnvironmentStudies { get; set; }

    //public DbSet<Registration> Registrations { get; set; }
    public DbSet<Exam> Exams { get; set; }
    //public DbSet<Instance> Instances { get; set; }

    public DbSet<ConvocationFee> ConvocationFees { get; set; }
    public DbSet<Complaint> Complaints { get; set; }
    //public DbSet<Verification> Verifications { get; set; }
    public DbSet<Convocation> Convocations { get; set; }
    public DbSet<Revalution> Revalutions { get; set; }
    public DbSet<RevalutionSubject> RevalutionSubjects { get; set; }
    //public DbSet<ExamSchedule> ExamSchedules { get; set; }
    public DbSet<ExamSubject> ExamSubjects { get; set; }

    public DbSet<Certificate> Certificates { get; set; }
    public DbSet<CertificateSubjectDetail> CertificateSubjectDetails { get; set; }
    public DbSet<CertificateFee> CertificateFees { get; set; }
    public DbSet<CertificatePayment> CertificatePayments { get; set; }
    #endregion

    #region -- Mappings --
    protected override void OnModelCreating(DbModelBuilder modelBuilder)
    {
        // Must call base so Identity entities (ApplicationUser, IdentityRole, IdentityUserRole, IdentityUserLogin, IdentityUserClaim) get their keys and table mappings.
        base.OnModelCreating(modelBuilder);

        // Masters
        modelBuilder.Entity<Instance>().ToTable(nameof(Instance));
        modelBuilder.Entity<Faculty>().ToTable(nameof(Faculty));
        modelBuilder.Entity<College>().ToTable(nameof(College));
        modelBuilder.Entity<CollegeCourseDetail>().ToTable(nameof(CollegeCourseDetail));
        modelBuilder.Entity<Course>().ToTable(nameof(Course));
        modelBuilder.Entity<CourseCategoryDetail>().ToTable(nameof(CourseCategoryDetail));
        modelBuilder.Entity<CoursePart>().ToTable(nameof(CoursePart));
        modelBuilder.Entity<Branch>().ToTable(nameof(Branch));
        modelBuilder.Entity<BranchSubjectDetail>().ToTable(nameof(BranchSubjectDetail));
        modelBuilder.Entity<Category>().ToTable(nameof(Category));
        modelBuilder.Entity<Subject>().ToTable(nameof(Subject));
        modelBuilder.Entity<SubjectCategoryDetail>().ToTable(nameof(SubjectCategoryDetail));
        modelBuilder.Entity<SubjectChapterDetail>().ToTable(nameof(SubjectChapterDetail));
        modelBuilder.Entity<SubjectInstructionDetail>().ToTable(nameof(SubjectInstructionDetail));
        modelBuilder.Entity<SubjectSectionDetail>().ToTable(nameof(SubjectSectionDetail));
        modelBuilder.Entity<Staff>().ToTable(nameof(Staff));
        modelBuilder.Entity<StaffSubjectDetail>().ToTable(nameof(StaffSubjectDetail));
        modelBuilder.Entity<Student>().ToTable(nameof(Student));
        modelBuilder.Entity<StudentAddressDetail>().ToTable(nameof(StudentAddressDetail));
        modelBuilder.Entity<MiscMaster>().ToTable(nameof(MiscMaster));

        //modelBuilder.Configurations.Add(new RegistrationMap());
        modelBuilder.Configurations.Add(new EnvironmentStudyMap());
        modelBuilder.Configurations.Add(new ExamMap());
        //modelBuilder.Configurations.Add(new InstanceMap());
        modelBuilder.Configurations.Add(new ConvocationFeeMap());
        modelBuilder.Configurations.Add(new ComplaintMap());
        modelBuilder.Configurations.Add(new ConvocationMap());
        modelBuilder.Configurations.Add(new RevalutionMap());
        modelBuilder.Configurations.Add(new ExamSubjectMap());
        modelBuilder.Configurations.Add(new RevalutionSubjectMap());

        modelBuilder.Entity<Registration>().ToTable("Registration");
        //modelBuilder.Entity<TestRegistration>().ToTable("TestRegistration");

        modelBuilder.Entity<TimeTable>().ToTable("TimeTable");
        modelBuilder.Entity<TimeTableTheoryDetail>().ToTable("TimeTableTheoryDetail");
        modelBuilder.Entity<TimeTablePracticalDetail>().ToTable("TimeTablePracticalDetail");
        modelBuilder.Entity<TimeTableCoursePartDetail>().ToTable("TimeTableCoursePartDetail");
        modelBuilder.Entity<AnswerSheet>().ToTable("AnswerSheet");
        modelBuilder.Entity<AnswerSheetSubject>().ToTable("AnswerSheetSubject");

        // Enrollment
        modelBuilder.Entity<Link>().ToTable(nameof(Link));
        modelBuilder.Entity<LinkDetail>().ToTable(nameof(LinkDetail));

        modelBuilder.Entity<TransactionOtp>().ToTable("TransactionOtp");

        modelBuilder.Entity<EnvironmentSetting>().ToTable("EnvironmentSetting");

        // Paper Setting
        modelBuilder.Entity<Appointment>().ToTable(nameof(Appointment));
        modelBuilder.Entity<AppointmentDetail>().ToTable(nameof(AppointmentDetail));
        modelBuilder.Entity<AppointmentBillDetail>().ToTable(nameof(AppointmentBillDetail));
        modelBuilder.Entity<Schedule>().ToTable(nameof(Schedule));
        modelBuilder.Entity<ScheduleDetail>().ToTable(nameof(ScheduleDetail));
        modelBuilder.Entity<Remuneration>().ToTable(nameof(Remuneration));
        modelBuilder.Entity<RemunerationDetail>().ToTable(nameof(RemunerationDetail));

        // Question Bank
        modelBuilder.Entity<Structure>().ToTable(nameof(Structure));
        modelBuilder.Entity<StructureDetail>().ToTable(nameof(StructureDetail));
        modelBuilder.Entity<Question>().ToTable(nameof(Question));
        modelBuilder.Entity<QuestionLog>().ToTable(nameof(QuestionLog));
        modelBuilder.Entity<QuestionAppointment>()
            .ToTable(nameof(QuestionAppointment))
            .HasMany(q => q.QuestionAppointmentDetails);
        modelBuilder.Entity<QuestionAppointmentDetail>()
            .ToTable(nameof(QuestionAppointmentDetail));
        modelBuilder.Entity<QuestionAppointmentTypeDetail>()
            .ToTable(nameof(QuestionAppointmentTypeDetail));

        modelBuilder.Entity<Paper>().ToTable(nameof(Paper));
        modelBuilder.Entity<PaperDetail>().ToTable(nameof(PaperDetail));

        // Payment Gateway
        modelBuilder.Entity<Payout>().ToTable(nameof(Payout));

        // Online Education
        modelBuilder.Entity<OnlineStudent>().ToTable(nameof(OnlineStudent));
        modelBuilder.Entity<College45OptionalSubject>().ToTable(nameof(College45OptionalSubject));

        // Certificates
        modelBuilder.Entity<Certificate>()
            .ToTable(nameof(Certificate))
            .HasMany(c => c.CertificateSubjectDetails)
            .WithRequired(d => d.Certificate)
            .HasForeignKey(d => d.CertificateId);

        modelBuilder.Entity<CertificateSubjectDetail>()
            .ToTable(nameof(CertificateSubjectDetail));

        modelBuilder.Entity<CertificateFee>()
            .ToTable(nameof(CertificateFee));

        modelBuilder.Entity<CertificatePayment>()
            .ToTable(nameof(CertificatePayment))
            .HasRequired(p => p.Certificate)
            .WithMany(c => c.CertificatePayments)
            .HasForeignKey(p => p.CertificateId);

        /*// Question Bank V2
        modelBuilder.Entity<QB_QuestionType>().ToTable("QB_QuestionType");
        modelBuilder.Entity<QB_DifficultyLevel>().ToTable("QB_DifficultyLevel");
        modelBuilder.Entity<QB_TaxonomyLevel>().ToTable("QB_TaxonomyLevel");
        modelBuilder.Entity<QB_QuestionBank>().ToTable("QB_QuestionBank");
        modelBuilder.Entity<QB_QuestionOptions>().ToTable("QB_QuestionOptions");
        modelBuilder.Entity<QB_RoleAssignment>().ToTable("QB_RoleAssignment");
        modelBuilder.Entity<QB_Appointment>().ToTable("QB_Appointment");
        modelBuilder.Entity<QB_AppointmentDetail>().ToTable("QB_AppointmentDetail");
        modelBuilder.Entity<QB_Paper>().ToTable("QB_Paper");
        modelBuilder.Entity<QB_PaperDetail>().ToTable("QB_PaperDetail");
        modelBuilder.Entity<QB_QuestionWorkflow>().ToTable("QB_QuestionWorkflow");
        modelBuilder.Entity<QB_QuestionChangeLog>().ToTable("QB_QuestionChangeLog");*/
    }
    #endregion
}