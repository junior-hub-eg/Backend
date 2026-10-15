using JuniorHub.Domain.People;
using JuniorHub.Domain.Recruitment;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace JuniorHub.Infrastructure.Persistence.Configurations;

// M6 Recruitment (Simulation) (JH-DCS §4.6)

internal sealed class JobPostingConfiguration : IEntityTypeConfiguration<JobPosting>
{
    public void Configure(EntityTypeBuilder<JobPosting> builder)
    {
        builder.Property(x => x.CompanyName).HasMaxLength(100);
        builder.Property(x => x.Role).HasMaxLength(100);
        builder.Property(x => x.Skills).HasMaxLength(300);
        builder.Property(x => x.Description).HasMaxLength(1500);

        builder.HasOne(x => x.Track).WithMany().HasForeignKey(x => x.TrackId);
        builder.HasMany(x => x.Questions).WithOne().HasForeignKey(x => x.JobPostingId);
    }
}

internal sealed class RecruitmentQuestionConfiguration : IEntityTypeConfiguration<RecruitmentQuestion>
{
    public void Configure(EntityTypeBuilder<RecruitmentQuestion> builder)
    {
        builder.Property(x => x.Prompt).HasMaxLength(600);
        builder.Property(x => x.Feedback).HasMaxLength(300);
    }
}

internal sealed class JobApplicationConfiguration : IEntityTypeConfiguration<JobApplication>
{
    public void Configure(EntityTypeBuilder<JobApplication> builder)
    {
        builder.HasOne<Student>().WithMany().HasForeignKey(x => x.StudentId);
        builder.HasOne(x => x.JobPosting).WithMany().HasForeignKey(x => x.JobPostingId);
        builder.HasMany(x => x.Attempts).WithOne().HasForeignKey(x => x.JobApplicationId);

        // DR-05: a student applies to a job once.
        builder.HasIndex(x => new { x.StudentId, x.JobPostingId }).IsUnique();
    }
}

internal sealed class SimulationAttemptConfiguration : IEntityTypeConfiguration<SimulationAttempt>
{
    public void Configure(EntityTypeBuilder<SimulationAttempt> builder)
    {
        builder.Property(x => x.Answers).HasColumnName("AnswersJson");
        builder.HasOne(x => x.Certificate).WithOne().HasForeignKey<SimulationCertificate>(x => x.SimulationAttemptId);
        builder.HasIndex(x => new { x.JobApplicationId, x.AttemptNo }).IsUnique();
    }
}

internal sealed class SimulationCertificateConfiguration : IEntityTypeConfiguration<SimulationCertificate>
{
    public void Configure(EntityTypeBuilder<SimulationCertificate> builder)
    {
        builder.Property(x => x.CertificateCode).HasMaxLength(20);
        builder.HasIndex(x => x.CertificateCode).IsUnique();
    }
}
