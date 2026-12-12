namespace StudentFeeLedger.Api.Entities;

public class Branch
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    // Per-branch gap-free receipt sequence. Locked FOR UPDATE while issuing a receipt.
    public long LastReceiptSequence { get; set; }
}
