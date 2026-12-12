namespace StudentFeeLedger.Api.Entities;

/// <summary>
/// A training program (e.g. "Web Development - Spring 2027 Batch"). Named TrainingProgram
/// to avoid colliding with the top-level entrypoint <c>Program</c> class.
/// </summary>
public class TrainingProgram
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public ICollection<Course> Courses { get; set; } = new List<Course>();
}
