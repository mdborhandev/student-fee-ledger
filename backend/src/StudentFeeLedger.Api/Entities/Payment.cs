namespace StudentFeeLedger.Api.Entities;

/// <summary>
/// Immutable money-in record. Never edited, never deleted. Reversed via <see cref="Reversal"/>.
/// </summary>
public class Payment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid StudentId { get; set; }
    public Student Student { get; set; } = null!;

    /// <summary>The branch that received this payment.</summary>
    public Guid BranchId { get; set; }
    public Branch Branch { get; set; } = null!;

    public int Amount { get; set; }

    /// <summary>Always stored in UTC.</summary>
    public DateTime ReceivedAtUtc { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    /// <summary>Exactly 10 digits: 2-digit branch code + 8-digit per-branch sequence.</summary>
    public string ReceiptNumber { get; set; } = string.Empty;

    /// <summary>Optional client key used to make repeated submissions idempotent.</summary>
    public string? IdempotencyKey { get; set; }

    public bool IsReversed { get; set; }

    public Reversal? Reversal { get; set; }
}
