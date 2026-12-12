namespace StudentFeeLedger.Api.Entities;

/// <summary>
/// Immutable financial snapshot of a single selected course at enrollment time.
/// Course fee changes after enrollment must never modify these values.
/// </summary>
public class EnrollmentCourse
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid StudentId { get; set; }
    public Student Student { get; set; } = null!;

    public Guid CourseId { get; set; }
    public string CourseName { get; set; } = string.Empty;

    public int OriginalFee { get; set; }
    public int DiscountAmount { get; set; }
    public int PayableAmount { get; set; }
}
