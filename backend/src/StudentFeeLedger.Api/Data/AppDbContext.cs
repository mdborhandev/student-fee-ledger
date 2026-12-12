using Microsoft.EntityFrameworkCore;
using StudentFeeLedger.Api.Entities;

namespace StudentFeeLedger.Api.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<Branch> Branches => Set<Branch>();
    public DbSet<TrainingProgram> Programs => Set<TrainingProgram>();
    public DbSet<Course> Courses => Set<Course>();
    public DbSet<Student> Students => Set<Student>();
    public DbSet<EnrollmentCourse> EnrollmentCourses => Set<EnrollmentCourse>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<Reversal> Reversals => Set<Reversal>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Branch>(b =>
        {
            b.HasKey(x => x.Id);
            b.Property(x => x.Code).HasMaxLength(2).IsRequired();
            b.Property(x => x.Name).HasMaxLength(200).IsRequired();
            b.HasIndex(x => x.Code).IsUnique();
        });

        modelBuilder.Entity<TrainingProgram>(b =>
        {
            b.HasKey(x => x.Id);
            b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        });

        modelBuilder.Entity<Course>(b =>
        {
            b.HasKey(x => x.Id);
            b.Property(x => x.Name).HasMaxLength(200).IsRequired();
            b.Property(x => x.CurrentFee).IsRequired();
            b.HasOne(x => x.Program)
                .WithMany(p => p.Courses)
                .HasForeignKey(x => x.ProgramId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Student>(b =>
        {
            b.HasKey(x => x.Id);
            b.Property(x => x.Name).HasMaxLength(200).IsRequired();
            b.Property(x => x.Mobile).HasMaxLength(30).IsRequired();
            b.Property(x => x.DiscountPercentage).HasPrecision(5, 2);
            b.HasIndex(x => x.Name);
            b.HasIndex(x => x.Mobile);
            b.HasOne(x => x.Branch)
                .WithMany()
                .HasForeignKey(x => x.BranchId)
                .OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.Program)
                .WithMany()
                .HasForeignKey(x => x.ProgramId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<EnrollmentCourse>(b =>
        {
            b.HasKey(x => x.Id);
            b.Property(x => x.CourseName).HasMaxLength(200).IsRequired();
            b.HasOne(x => x.Student)
                .WithMany(s => s.EnrollmentCourses)
                .HasForeignKey(x => x.StudentId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Payment>(b =>
        {
            b.HasKey(x => x.Id);
            b.Property(x => x.ReceiptNumber).HasMaxLength(10).IsRequired();
            b.Property(x => x.IdempotencyKey).HasMaxLength(200);
            b.HasIndex(x => x.ReceiptNumber).IsUnique();
            b.HasIndex(x => x.IdempotencyKey)
                .IsUnique()
                .HasFilter("\"IdempotencyKey\" IS NOT NULL");
            b.HasIndex(x => new { x.BranchId, x.ReceivedAtUtc });
            b.HasOne(x => x.Student)
                .WithMany(s => s.Payments)
                .HasForeignKey(x => x.StudentId)
                .OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.Branch)
                .WithMany()
                .HasForeignKey(x => x.BranchId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Reversal>(b =>
        {
            b.HasKey(x => x.Id);
            b.Property(x => x.Reason).HasMaxLength(1000).IsRequired();
            b.Property(x => x.IdempotencyKey).HasMaxLength(200);
            b.HasIndex(x => x.PaymentId).IsUnique();
            b.HasOne(x => x.Payment)
                .WithOne(p => p.Reversal)
                .HasForeignKey<Reversal>(x => x.PaymentId)
                .OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.ReversedBranch)
                .WithMany()
                .HasForeignKey(x => x.ReversedBranchId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // Force UTC timestamps to timestamptz for every DateTime property.
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            foreach (var property in entityType.GetProperties())
            {
                if (property.ClrType == typeof(DateTime) || property.ClrType == typeof(DateTime?))
                {
                    property.SetColumnType("timestamptz");
                }
            }
        }
    }
}
