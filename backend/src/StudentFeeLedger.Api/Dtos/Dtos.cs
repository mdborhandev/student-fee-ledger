namespace StudentFeeLedger.Api.Dtos;

// ---------- Branches ----------
public record CreateBranchRequest(string Name, string? Code);
public record BranchDto(Guid Id, string Code, string Name);

// ---------- Programs ----------
public record CreateCourseRequest(string Name, int Fee);
public record CreateProgramRequest(string Name, List<CreateCourseRequest> Courses);
public record UpdateCourseFeeRequest(int Fee);
public record CourseDto(Guid Id, string Name, int CurrentFee);
public record ProgramDto(Guid Id, string Name, List<CourseDto> Courses);

// ---------- Students ----------
public record EnrollStudentRequest(
    string Name,
    string Mobile,
    Guid BranchId,
    Guid ProgramId,
    List<Guid> CourseIds,
    decimal DiscountPercentage);

public record EnrollmentCourseDto(
    Guid CourseId,
    string CourseName,
    int OriginalFee,
    int DiscountAmount,
    int PayableAmount);

public record StudentListItemDto(
    Guid Id,
    string Name,
    string Mobile,
    string ProgramName,
    string BranchName,
    int TotalPayable,
    int TotalCollected,
    int CurrentDue);

public record ReversalDto(
    Guid Id,
    string Reason,
    DateTime ReversedAtUtc,
    Guid ReversedBranchId,
    string ReversedBranchName,
    int Amount);

public record PaymentDto(
    Guid Id,
    Guid StudentId,
    string ReceiptNumber,
    int Amount,
    DateTime ReceivedAtUtc,
    Guid ReceivingBranchId,
    string ReceivingBranchName,
    string Status,
    ReversalDto? Reversal);

public record StudentDetailDto(
    Guid Id,
    string Name,
    string Mobile,
    Guid BranchId,
    string BranchName,
    Guid ProgramId,
    string ProgramName,
    decimal DiscountPercentage,
    IReadOnlyList<EnrollmentCourseDto> Courses,
    int TotalFee,
    int TotalDiscount,
    int TotalPayable,
    int TotalCollected,
    int CurrentDue,
    IReadOnlyList<PaymentDto> Payments);

// ---------- Payments ----------
public record ReceivePaymentRequest(int Amount, Guid BranchId, DateTimeOffset? ReceivedAt, string? IdempotencyKey);
public record ReversePaymentRequest(string Reason, Guid? ReversedBranchId, string? IdempotencyKey);

// ---------- Collections ----------
public record CollectionLineDto(
    string Type,
    string ReceiptNumber,
    string StudentName,
    int Amount,
    int SignedAmount,
    DateTime TimestampUtc,
    Guid PaymentId,
    string? ReversalReason);

public record CollectionReportDto(
    Guid BranchId,
    string BranchName,
    string Date,
    int TotalPayments,
    int TotalReversals,
    int NetCollection,
    IReadOnlyList<CollectionLineDto> Lines);

// ---------- Branch due report (bonus) ----------
public record ProgramDueDto(string ProgramName, int TotalPayable, int TotalCollected, int TotalDue, int StudentCount);
public record BranchDueReportDto(
    Guid BranchId,
    string BranchName,
    int TotalDue,
    int TotalPayable,
    int TotalCollected,
    int StudentCount,
    IReadOnlyList<ProgramDueDto> Programs);
