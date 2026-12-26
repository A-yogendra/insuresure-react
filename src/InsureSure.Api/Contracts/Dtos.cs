using System.ComponentModel.DataAnnotations;
using InsureSure.Core.Enums;

namespace InsureSure.Api.Contracts;

// ---------- auth ----------
public record LoginRequest([Required, EmailAddress] string Email, [Required] string Password);

public record RegisterRequest(
    [Required, StringLength(120, MinimumLength = 2)] string FullName,
    [Required, EmailAddress] string Email,
    [Required, StringLength(100, MinimumLength = 8)] string Password,
    [Required] DateOnly DateOfBirth,
    [Required] Gender Gender,
    [Phone] string? Phone,
    [StringLength(200)] string? AddressLine,
    [StringLength(80)] string? City);

public record UserDto(string Id, string Name, string Email, string Role);
public record AuthResponse(string Token, DateTime ExpiresAt, UserDto User);

// ---------- lookups ----------
public record Option(int Id, string Label, string? Group = null);
public record HospitalDto(int Id, string Name, string City, bool IsNetwork, decimal StandardRoomRate);
public record BillCategoryDto(int Id, string Name, bool IsRoomOrIcu, bool IsNonPayable);

// ---------- plans ----------
public record PlanSummaryDto(
    int Id, string Name, PlanType Type, int MinEntryAge, int MaxEntryAge, decimal RoomRentPercent, decimal IcuRentPercent,
    decimal CoPayPercent, decimal Deductible, int InitialWaitingDays, int PedWaitingMonths, int DefaultSpecificWaitingMonths,
    decimal FloaterAdultLoadPercent, decimal FloaterChildLoadPercent, decimal FromPremium, IReadOnlyList<decimal> SumInsuredOptions);
public record RateDto(int AgeFrom, int AgeTo, decimal SumInsured, decimal AnnualPremium);
public record DiseaseRuleDto(string Disease, string Icd10Code, int? WaitingMonths, decimal? SubLimitAmount);
public record PlanDetailsDto(PlanSummaryDto Plan, IReadOnlyList<RateDto> Rates, IReadOnlyList<DiseaseRuleDto> DiseaseRules);

// ---------- policies ----------
public record MemberInput(
    [Required, StringLength(120, MinimumLength = 2)] string FullName,
    [Required] DateOnly DateOfBirth,
    [Required] Gender Gender,
    [Required] Relationship Relationship,
    List<int>? DiseaseIds);
public record QuoteRequest([Required] int PlanId, [Required] decimal SumInsured, [Required, MinLength(1)] List<MemberInput> Members);
public record QuoteDto(bool IsValid, decimal AnnualPremium, decimal BaseRate, int RatedAge, int AdultCount, int ChildCount, decimal LoadFactor, IReadOnlyList<string> Errors);
public record PayRequest([Required] PaymentMode Mode);
public record RenewalRequest(List<MemberInput>? AddedMembers);

public record PolicyListItemDto(
    int Id, string Number, string PlanName, PlanType PlanType, PolicyStatus Status, DateOnly StartDate, DateOnly EndDate,
    decimal SumInsured, decimal RemainingSumInsured, decimal Premium, int MemberCount, bool CanRenew, bool AwaitingPayment);
public record ConditionDto(string Disease, string Icd10Code, DateOnly DeclaredOn);
public record MemberDto(int Id, string FullName, DateOnly DateOfBirth, int Age, Gender Gender, Relationship Relationship, DateOnly JoinedDate, IReadOnlyList<ConditionDto> Conditions);
public record PaymentDto(decimal Amount, DateTime PaidOn, PaymentMode Mode, PaymentStatus Status, string? TransactionRef);
public record PolicyClaimDto(int Id, string Number, string Member, ClaimStatus Status, decimal Claimed, decimal? Approved, DateTime CreatedOn);
public record PolicyChainDto(int Id, string Number, DateOnly StartDate, DateOnly EndDate, PolicyStatus Status);
public record PolicyDetailsDto(
    PolicyListItemDto Summary, DateOnly FirstInceptionDate, decimal ApprovedTotal, PlanSummaryDto Plan, IReadOnlyList<MemberDto> Members,
    IReadOnlyList<PaymentDto> Payments, IReadOnlyList<PolicyClaimDto> Claims, IReadOnlyList<PolicyChainDto> PreviousYears, int? RenewalId);
public record RenewalPreviewDto(
    int PolicyId, DateOnly NewStartDate, DateOnly NewEndDate, bool IsContinuous, bool IsEarly, IReadOnlyList<MemberDto> CarriedMembers, QuoteDto Quote, decimal SumInsured);

// ---------- claims ----------
public record ClaimInput(
    [Required] int MemberId,
    [Required] int HospitalId,
    [Required] int DiseaseId,
    [Required] ClaimType ClaimType,
    [Required] DateTime AdmissionDate,
    [Required] DateTime DischargeDate,
    [Required, Range(typeof(decimal), "0", "100000000")] decimal EnteredBillTotal,
    [Required, Range(typeof(decimal), "0", "100000000")] decimal EnteredReceiptsTotal,
    [Required, Range(typeof(decimal), "1", "100000000")] decimal ClaimedAmount);

public record BillItemInput(
    [Required] int CategoryId,
    int? NonPayableItemId,
    [Required, StringLength(200, MinimumLength = 2)] string Description,
    [Required] DateOnly BillDate,
    [Range(1, 365)] int? Days,
    [Range(typeof(decimal), "0.01", "10000000")] decimal? RatePerDay,
    [Required, Range(typeof(decimal), "0.01", "100000000")] decimal BilledAmount);

public record ClaimMemberOption(int MemberId, string FullName, Relationship Relationship, string PlanName, string PolicyNumber);
public record ClaimListItemDto(
    int Id, string Number, string Member, string Hospital, string Diagnosis, ClaimType Type, DateTime AdmissionDate,
    decimal BillTotal, decimal Claimed, int? Score, ScoreBand? Band, decimal? EstimatedPayable, decimal? Approved, ClaimStatus Status, DateTime CreatedOn);
public record BillItemDto(int Id, string Category, int CategoryId, bool IsRoomOrIcu, string? NonPayableItem, string Description, DateOnly BillDate,
    int? Days, decimal? RatePerDay, decimal Billed, decimal Payable, decimal Deducted, string? DeductionReason);
public record DocumentDto(int Id, int DocTypeId, string DocumentType, string FileName, string ContentType, long SizeBytes, DateTime UploadedOn,
    QualityStatus Quality, string? Remarks, double? BlurScore, double? Brightness);
public record ChecklistRowDto(int DocTypeId, string DocumentType, bool IsMandatory, IReadOnlyList<DocumentDto> Uploaded);
public record RuleResultDto(string RuleName, bool Passed, RuleSeverity Severity, string Message, int ScoreImpact);
public record StatusHistoryDto(ClaimStatus? From, ClaimStatus To, string ChangedBy, DateTime ChangedOn, string? Remarks);
public record ClaimDetailsDto(
    ClaimListItemDto Summary, ClaimInput Input, int PolicyId, string PolicyNumber, string PlanName, PolicyStatus PolicyStatus,
    decimal? RemainingSumInsured, decimal ReceiptsTotal, decimal? CustomerPays, EligibilityResult? Eligibility, DateTime? LastAssessedOn,
    DateTime? SubmittedOn, bool Editable, bool CanSubmit, IReadOnlyList<BillItemDto> BillItems, decimal BillItemsTotal,
    IReadOnlyList<ChecklistRowDto> Checklist, IReadOnlyList<DocumentDto> OtherDocuments, IReadOnlyList<RuleResultDto> RuleResults,
    IReadOnlyList<StatusHistoryDto> History, int MaxFileSizeMb);
public record CheckResultDto(ClaimStatus Status, int Score, ScoreBand Band, decimal EstimatedPayable, string Message);

// ---------- officer ----------
public record QueueItemDto(
    int Id, string Number, string Customer, string Patient, Relationship Relationship, string Diagnosis, string Hospital, ClaimType Type,
    DateTime? SubmittedOn, int? Score, ScoreBand? Band, decimal BillTotal, decimal? EstimatedPayable, ClaimStatus Status, string? AssignedTo, bool AssignedToMe);
public record DecisionRequest([Required] ClaimStatus Decision, decimal? ApprovedAmount, [Required, StringLength(500, MinimumLength = 5)] string Remarks);
public record OfficerClaimDto(
    QueueItemDto Summary, Core.Reports.ReadinessReport Report, string CustomerEmail, string? CustomerPhone, string? CustomerCity,
    decimal RemainingSumInsured, decimal SuggestedAmount, bool CanDecide, IReadOnlyList<DocumentDto> Documents, IReadOnlyList<StatusHistoryDto> History);

// ---------- admin ----------
public record AuditLogDto(long Id, string? User, string Action, string Entity, string? EntityId, DateTime Timestamp, string? Details);
