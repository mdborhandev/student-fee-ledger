namespace StudentFeeLedger.Api.Entities;

public class Course
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProgramId { get; set; }
    public TrainingProgram Program { get; set; } = null!;
    public string Name { get; set; } = string.Empty;

    // Current fee in whole Taka. Changing this never alters existing enrollment snapshots.
    public int CurrentFee { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}
