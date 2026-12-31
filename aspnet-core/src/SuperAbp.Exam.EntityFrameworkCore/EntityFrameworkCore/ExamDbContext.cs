using SuperAbp.Exam.QuestionManagement.Questions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using SuperAbp.Exam.QuestionManagement.QuestionBanks.Events;
using SuperAbp.Exam.ExamManagement.Exams;
using SuperAbp.Exam.ExamManagement.UserExamQuestions;
using SuperAbp.Exam.ExamManagement.UserExams;
using SuperAbp.Exam.Favorites;
using Volo.Abp.AuditLogging.EntityFrameworkCore;
using Volo.Abp.BackgroundJobs.EntityFrameworkCore;
using Volo.Abp.Data;
using Volo.Abp.DependencyInjection;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore.Modeling;
using Volo.Abp.FeatureManagement.EntityFrameworkCore;
using Volo.Abp.Identity;
using Volo.Abp.Identity.EntityFrameworkCore;
using Volo.Abp.OpenIddict.EntityFrameworkCore;
using Volo.Abp.PermissionManagement.EntityFrameworkCore;
using Volo.Abp.SettingManagement.EntityFrameworkCore;
using Volo.Abp.TenantManagement;
using Volo.Abp.TenantManagement.EntityFrameworkCore;
using SuperAbp.MenuManagement.EntityFrameworkCore;
using SuperAbp.Exam.PaperManagement.Papers;
using SuperAbp.Exam.TrainingManagement;
using SmartEnum.EFCore;
using SuperAbp.Exam.ExamManagement.UserExamQuestionReviews;
using SuperAbp.Exam.PaperManagement.PaperQuestionRules;
using SuperAbp.Exam.QuestionManagement.QuestionBanks;
using SuperAbp.Exam.KnowledgePoints;
using SuperAbp.Exam.QuestionManagement.QuestionKnowledgePoints;
using SuperAbp.Exam.Announcements;
using SuperAbp.Exam.Notifications;

using SuperAbp.Exam.PaperManagement.PaperSections;
using SuperAbp.Exam.QuestionManagement.Questions.QuestionOptions;
using SuperAbp.Exam.QuestionManagement.QuestionOptions;
using SuperAbp.Exam.Mistakes;

namespace SuperAbp.Exam.EntityFrameworkCore;

[ReplaceDbContext(typeof(IIdentityDbContext))]
[ReplaceDbContext(typeof(ITenantManagementDbContext))]
[ConnectionStringName("Default")]
public class ExamDbContext :
    AbpDbContext<ExamDbContext>,
    IIdentityDbContext,
    ITenantManagementDbContext, IExamDbContext
{
    /* Add DbSet properties for your Aggregate Roots / Entities here. */

    #region Entities from the modules

    /* Notice: We only implemented IIdentityDbContext and ITenantManagementDbContext
     * and replaced them for this DbContext. This allows you to perform JOIN
     * queries for the entities of these modules over the repositories easily. You
     * typically don't need that for other modules. But, if you need, you can
     * implement the DbContext interface of the needed module and use ReplaceDbContext
     * attribute just like IIdentityDbContext and ITenantManagementDbContext.
     *
     * More info: Replacing a DbContext of a module ensures that the related module
     * uses this DbContext on runtime. Otherwise, it will use its own DbContext class.
     */

    //Identity
    public DbSet<IdentityUser> Users { get; set; }

    public DbSet<IdentityRole> Roles { get; set; }
    public DbSet<IdentityClaimType> ClaimTypes { get; set; }
    public DbSet<OrganizationUnit> OrganizationUnits { get; set; }
    public DbSet<IdentitySecurityLog> SecurityLogs { get; set; }
    public DbSet<IdentityLinkUser> LinkUsers { get; set; }
    public DbSet<IdentityUserDelegation> UserDelegations { get; set; }
    public DbSet<IdentitySession> Sessions { get; }

    // Tenant Management
    public DbSet<Tenant> Tenants { get; set; }

    public DbSet<TenantConnectionString> TenantConnectionStrings { get; set; }

    #endregion Entities from the modules

    public DbSet<Question> Questions { get; set; }
    public DbSet<KnowledgePoint> KnowledgePoints { get; set; }
    public DbSet<QuestionOption> QuestionOptions { get; set; }
    public DbSet<QuestionBank> QuestionBanks { get; set; }
    public DbSet<Paper> Papers { get; set; }

    public DbSet<QuestionKnowledgePoint> QuestionKnowledgePoints { get; set; }
    public DbSet<PaperQuestionRule> PaperQuestionRules { get; set; }
    public DbSet<PaperSection> PaperSections { get; set; }
    public DbSet<PaperQuestion> PaperQuestions { get; set; }

    public DbSet<Examination> Exams { get; set; }

    public DbSet<UserExam> UserExams { get; set; }
    public DbSet<UserExamSection> UserExamSections { get; set; }
    public DbSet<UserExamQuestion> UerExamQuestions { get; set; }
    public DbSet<UserExamQuestionReview> UserExamQuestionReviews { get; set; }

    public DbSet<Training> Trains { get; set; }

    public DbSet<Favorite> Favorites { get; set; }
    public DbSet<Mistake> Mistakes { get; set; }
    public DbSet<Announcement> Announcements { get; set; }
    public DbSet<AnnouncementCategory> AnnouncementCategories { get; set; }
    public DbSet<Notification> Notifications { get; set; }

    public ExamDbContext(DbContextOptions<ExamDbContext> options)
        : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        /* Include modules to your migration db context */

        builder.ConfigurePermissionManagement();
        builder.ConfigureSettingManagement();
        builder.ConfigureBackgroundJobs();
        builder.ConfigureAuditLogging();
        builder.ConfigureIdentity();
        builder.ConfigureOpenIddict();
        builder.ConfigureFeatureManagement();
        builder.ConfigureTenantManagement();
        builder.ConfigureMenuManagement();

        builder.Entity<Question>(b =>
        {
            b.ToTable(ExamConsts.DbTablePrefix + "Questions", ExamConsts.DbSchema);
            b.ConfigureByConvention();
            b.ConfigureAuditedAggregateRoot();

            b.Property(p => p.QuestionType).IsRequired();
            b.Property(p => p.Content).IsRequired().HasMaxLength(QuestionConsts.MaxContentLength);
            b.Property(p => p.Analysis).HasMaxLength(QuestionConsts.MaxAnalysisLength);
        });

        builder.Entity<KnowledgePoint>(b =>
        {
            b.ToTable(ExamConsts.DbTablePrefix + "KnowledgePoints", ExamConsts.DbSchema);
            b.ConfigureByConvention();
            b.ConfigureFullAudited();

            b.Property(p => p.QuestionBankId).IsRequired();
            b.Property(p => p.Name).IsRequired().HasMaxLength(KnowledgePointConsts.MaxNameLength);
            b.HasIndex(p => new { p.QuestionBankId, p.ParentId });
        });

        builder.Entity<QuestionOption>(b =>
        {
            b.ToTable(ExamConsts.DbTablePrefix + "QuestionOptions", ExamConsts.DbSchema);
            b.ConfigureByConvention();
            b.ConfigureAuditedAggregateRoot();

            b.Property(p => p.Content).IsRequired().HasMaxLength(QuestionOptionConsts.MaxContentLength);
            b.Property(p => p.Analysis).HasMaxLength(QuestionOptionConsts.MaxAnalysisLength);
            b.Property(p => p.Sort).IsRequired().HasDefaultValue(0);
        });

        builder.Entity<QuestionBank>(b =>
        {
            b.ToTable(ExamConsts.DbTablePrefix + "QuestionBanks", ExamConsts.DbSchema);
            b.ConfigureByConvention();
            b.ConfigureAuditedAggregateRoot();

            b.Property(p => p.Title).IsRequired().HasMaxLength(QuestionBankConsts.MaxTitleLength);
            b.Property(p => p.Remark).HasMaxLength(QuestionBankConsts.MaxRemarkLength);
            b.Property(p => p.ContentVersion).IsRequired().HasDefaultValue(1L);
        });

        builder.Entity<QuestionKnowledgePoint>(b =>
        {
            b.ToTable(ExamConsts.DbTablePrefix + "QuestionKnowledgePoints", ExamConsts.DbSchema);
            b.ConfigureByConvention();

            b.HasKey(qk => new { qk.QuestionId, qk.KnowledgePointId });
            b.HasIndex(qk => new { qk.QuestionId, qk.KnowledgePointId });
        });

        builder.Entity<Paper>(b =>
        {
            b.ToTable(ExamConsts.DbTablePrefix + "Papers", ExamConsts.DbSchema);
            b.ConfigureByConvention();
            b.ConfigureAuditedAggregateRoot();

            b.Property(p => p.Name).IsRequired().HasMaxLength(PaperConsts.MaxNameLength);
            b.Property(p => p.Description).HasMaxLength(PaperConsts.MaxDescriptionLength);
            b.Property(p => p.Score).HasPrecision(18, 2);
            b.Property(p => p.ManualReview).HasDefaultValue(true);
        });

        builder.Entity<PaperSection>(b =>
        {
            b.ToTable(ExamConsts.DbTablePrefix + "PaperSections", ExamConsts.DbSchema);
            b.ConfigureByConvention();

            b.Property(p => p.Title).IsRequired().HasMaxLength(PaperSectionConsts.MaxTitleLength);
            b.Property(p => p.ScoreEach).HasPrecision(18, 2);
            b.Property(p => p.TotalScore).HasPrecision(18, 2);
        });

        builder.Entity<PaperQuestion>(b =>
        {
            b.ToTable(ExamConsts.DbTablePrefix + "PaperQuestions", ExamConsts.DbSchema);
            b.ConfigureByConvention();

            b.Property(p => p.Score).HasPrecision(18, 2);
        });

        builder.Entity<PaperQuestionRule>(b =>
        {
            b.ToTable(ExamConsts.DbTablePrefix + "PaperQuestionRules", ExamConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(p => p.Score).HasPrecision(18, 2);
        });

        builder.Entity<Examination>(b =>
        {
            b.ToTable(ExamConsts.DbTablePrefix + "Examinations", ExamConsts.DbSchema);
            b.ConfigureByConvention();
            b.ConfigureAuditedAggregateRoot();

            b.Property(p => p.Name).IsRequired().HasMaxLength(PaperConsts.MaxNameLength);
            b.Property(p => p.Description).HasMaxLength(PaperConsts.MaxDescriptionLength);
            b.Property(p => p.Score).HasPrecision(18, 2);
            b.Property(p => p.PassingScore).HasPrecision(18, 2);
            b.HasIndex(p => p.PaperId);
            b.Property(p => p.ManualReview).HasDefaultValue(true);
        });

        builder.Entity<UserExam>(b =>
        {
            b.ToTable(ExamConsts.DbTablePrefix + "UserExams", ExamConsts.DbSchema);
            b.ConfigureByConvention();
            b.ConfigureAuditedAggregateRoot();

            b.Property(p => p.TotalScore).HasPrecision(18, 2);
        });

        builder.Entity<UserExamSection>(b =>
        {
            b.ToTable(ExamConsts.DbTablePrefix + "UserExamSections", ExamConsts.DbSchema);
            b.ConfigureByConvention();

            b.Property(p => p.Title).IsRequired().HasMaxLength(PaperSectionConsts.MaxTitleLength);
            b.Property(p => p.ScoreEach).HasPrecision(18, 2);
            b.Property(p => p.TotalScore).HasPrecision(18, 2);
        });

        builder.Entity<UserExamQuestion>(b =>
        {
            b.ToTable(ExamConsts.DbTablePrefix + "UserExamQuestions", ExamConsts.DbSchema);
            b.ConfigureByConvention();

            b.Property(p => p.Answers).HasMaxLength(UserExamQuestionConsts.MaxAnswersLength);
            b.Property(p => p.Reason).HasMaxLength(UserExamQuestionConsts.MaxReasonLength);
            b.Property(p => p.QuestionScore).HasPrecision(18, 2);
            b.Property(p => p.Score).HasPrecision(18, 2);
            b.HasIndex(p => p.UserExamSectionId);
        });

        builder.Entity<UserExamQuestionReview>(b =>
        {
            b.ToTable(ExamConsts.DbTablePrefix + "UserExamQuestionReviews", ExamConsts.DbSchema);
            b.ConfigureByConvention();
            b.ConfigureFullAudited();

            b.Property(p => p.Reason).HasMaxLength(UserExamQuestionReviewConsts.MaxReasonLength);
            b.Property(p => p.Score).HasPrecision(18, 2);
        });

        builder.Entity<Training>(b =>
        {
            b.ToTable(ExamConsts.DbTablePrefix + "Trainings", ExamConsts.DbSchema);
            b.ConfigureByConvention();
        });

        builder.Entity<Favorite>(b =>
        {
            b.ToTable(ExamConsts.DbTablePrefix + "Favorites", ExamConsts.DbSchema);
            b.ConfigureByConvention();
        });

        builder.Entity<Mistake>(b =>
        {
            b.ToTable(ExamConsts.DbTablePrefix + "Mistakes", ExamConsts.DbSchema);
            b.ConfigureByConvention();
        });

        builder.Entity<Announcement>(b =>
        {
            b.ToTable(ExamConsts.DbTablePrefix + "Announcements", ExamConsts.DbSchema);
            b.ConfigureByConvention();
            b.ConfigureFullAudited();

            b.Property(p => p.Title).IsRequired().HasMaxLength(AnnouncementConsts.MaxTitleLength);
            b.Property(p => p.Content).IsRequired().HasMaxLength(AnnouncementConsts.MaxContentLength);
            b.Property(p => p.Sort).HasDefaultValue(0);
        });

        builder.Entity<AnnouncementCategory>(b =>
        {
            b.ToTable(ExamConsts.DbTablePrefix + "AnnouncementCategories", ExamConsts.DbSchema);
            b.ConfigureByConvention();
            b.ConfigureFullAudited();

            b.Property(p => p.Name).IsRequired().HasMaxLength(AnnouncementCategoryConsts.MaxNameLength);
            b.Property(p => p.Remark).HasMaxLength(AnnouncementCategoryConsts.MaxRemarkLength);
            b.Property(p => p.Sort).HasDefaultValue(0);
        });

        builder.Entity<Notification>(b =>
        {
            b.ToTable(ExamConsts.DbTablePrefix + "Notifications", ExamConsts.DbSchema);
            b.ConfigureByConvention();
            b.ConfigureAuditedAggregateRoot();

            b.Property(p => p.RelatedEntityType).HasMaxLength(128);
            b.HasIndex(p => p.ReceiverId);
            b.HasIndex(p => p.Type);
            b.HasIndex(p => p.IsRead);
        });
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);
        configurationBuilder.ConfigureSmartEnum();
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        ChangeTracker.DetectChanges();
        foreach (var entry in ChangeTracker.Entries())
        {
            if (entry.State != EntityState.Modified)
            {
                continue;
            }

            if (entry.Entity is QuestionBank questionBank && !questionBank.IsDeleted)
            {
                var titleModified = entry.Property(nameof(QuestionBank.Title)).IsModified;
                var remarkModified = entry.Property(nameof(QuestionBank.Remark)).IsModified;
                if (titleModified || remarkModified)
                {
                    questionBank.IncrementContentVersion();
                }
            }

            if (entry.Entity is Question question)
            {
                var bankIdProperty = entry.Property(nameof(Question.QuestionBankId));
                if (bankIdProperty.IsModified &&
                    bankIdProperty.OriginalValue is System.Guid oldBankId &&
                    oldBankId != question.QuestionBankId)
                {
                    question.NotifyPreviousQuestionBankChanged(oldBankId);
                }
            }
        }

        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    protected override void SetModificationAuditProperties(EntityEntry entry)
    {
        if (entry.Entity is Training { HasExplicitModificationTime: true })
        {
            return;
        }

        base.SetModificationAuditProperties(entry);
    }
}