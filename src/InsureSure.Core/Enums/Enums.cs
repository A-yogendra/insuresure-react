namespace InsureSure.Core.Enums;

// All enums are stored as strings in SQL Server (HasConversion<string>()).

public enum PlanType { Individual, Floater }

public enum PolicyStatus { PendingPayment, Active, Expired, Lapsed }

public enum Relationship { Self, Spouse, Son, Daughter, Father, Mother }

public enum Gender { Male, Female, Other }

public enum PaymentMode { UPI, Card, NetBanking }

public enum PaymentStatus { Pending, Success, Failed }

public enum ClaimType { Illness, Accident, DayCare }

public enum EligibilityResult { Eligible, NotEligible, NeedsReview }

public enum ScoreBand { High, Medium, Low, NotEligible }

public enum ClaimStatus
{
    Draft,
    ActionRequired,
    Ready,
    NotEligible,
    Submitted,
    UnderReview,
    Approved,
    PartiallyApproved,
    Rejected
}

public enum QualityStatus { Ok, Poor, NotChecked }

public enum RuleSeverity { Info, Warning, Block }

public enum SettingDataType { Int, Decimal, Bool, String }
