namespace StudentFeeLedger.Api.Entities;

public class Student
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;
    public string Mobile { get; set; } = string.Empty;
    public Guid BranchId { get; set; }
    public Branch Branch { get; set; } = null!;
    public Guid ProgramId { get; set; }
    public TrainingProgram Program { get; set; } = null!;

    // Discount percentage 0..100 with up to two decimals.
    public decimal DiscountPercentage { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public ICollection<EnrollmentCourse> EnrollmentCourses { get; set; } = new List<EnrollmentCourse>();
    public ICollection<Payment> Payments { get; set; } = new List<Payment>();
}
