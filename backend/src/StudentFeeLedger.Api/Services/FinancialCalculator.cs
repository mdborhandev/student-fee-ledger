namespace StudentFeeLedger.Api.Services;

public record CourseFeeInput(Guid CourseId, string CourseName, int Fee);

public record CourseAllocation(Guid CourseId, string CourseName, int OriginalFee, int DiscountAmount, int PayableAmount);

public record EnrollmentAllocation(IReadOnlyList<CourseAllocation> Courses, int TotalFee, int TotalDiscount, int TotalPayable);

/// <summary>
/// Money is always whole Taka. Discount is computed on the total fee and rounded half-up,
/// then distributed across courses with the largest-remainder method so the sum is exact.
/// </summary>
public static class FinancialCalculator
{
    public static EnrollmentAllocation Allocate(IReadOnlyList<CourseFeeInput> courses, decimal discountPercentage)
    {
        if (courses.Count == 0)
        {
            return new EnrollmentAllocation(Array.Empty<CourseAllocation>(), 0, 0, 0);
        }

        if (discountPercentage < 0m || discountPercentage > 100m)
        {
            throw new ArgumentOutOfRangeException(nameof(discountPercentage), "Discount percentage must be between 0 and 100.");
        }

        var totalFee = courses.Sum(c => c.Fee);

        // Total discount = Total Fee * pct / 100, rounded half-up.
        var exactTotalDiscount = totalFee * discountPercentage / 100m;
        var totalDiscount = RoundHalfUp(exactTotalDiscount);

        // Per-course raw discount and integer floor.
        var floors = new int[courses.Count];
        var fractions = new decimal[courses.Count];
        for (var i = 0; i < courses.Count; i++)
        {
            var raw = courses[i].Fee * discountPercentage / 100m;
            floors[i] = (int)decimal.Floor(raw);
            fractions[i] = raw - floors[i];
        }

        var remainder = totalDiscount - floors.Sum();

        // Distribute the remaining Taka to the largest fractional parts first (stable by index).
        if (remainder > 0)
        {
            var order = Enumerable.Range(0, courses.Count)
                .OrderByDescending(i => fractions[i])
                .ThenBy(i => i)
                .ToArray();

            for (var k = 0; k < remainder && k < order.Length; k++)
            {
                floors[order[k]] += 1;
            }
        }

        var allocations = new List<CourseAllocation>(courses.Count);
        for (var i = 0; i < courses.Count; i++)
        {
            var discount = Math.Clamp(floors[i], 0, courses[i].Fee);
            var payable = courses[i].Fee - discount;
            allocations.Add(new CourseAllocation(courses[i].CourseId, courses[i].CourseName, courses[i].Fee, discount, payable));
        }

        var totalPayable = allocations.Sum(a => a.PayableAmount);
        return new EnrollmentAllocation(allocations, totalFee, totalDiscount, totalPayable);
    }

    /// <summary>Rounds to the nearest whole Taka, with .5 rounded upward (away from zero for positives).</summary>
    public static int RoundHalfUp(decimal value) =>
        (int)Math.Round(value, 0, MidpointRounding.AwayFromZero);
}
