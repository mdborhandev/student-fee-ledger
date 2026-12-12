namespace StudentFeeLedger.Api.Entities;

/// <summary>
/// Cancels a payment exactly once. The original payment is preserved untouched.
/// </summary>
public class Reversal
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid PaymentId { get; set; }
    public Payment Payment { get; set; } = null!;

    public string Reason { get; set; } = string.Empty;

    /// <summary>Branch where the reversal was performed. Always stored UTC.</summary>
    public Guid ReversedBranchId { get; set; }
    public Branch ReversedBranch { get; set; } = null!;

    public DateTime ReversedAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public string? IdempotencyKey { get; set; }
}
