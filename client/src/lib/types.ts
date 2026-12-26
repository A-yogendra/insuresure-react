export type Role = "Customer" | "Officer" | "Admin";
export type Gender = "Male" | "Female" | "Other";
export type Relationship = "Self" | "Spouse" | "Son" | "Daughter" | "Father" | "Mother";
export type PlanType = "Individual" | "Floater";
export type PolicyStatus = "PendingPayment" | "Active" | "Expired" | "Lapsed";
export type PaymentMode = "UPI" | "Card" | "NetBanking";
export type ClaimType = "Illness" | "Accident" | "DayCare";
export type ClaimStatus = "Draft" | "ActionRequired" | "Ready" | "NotEligible" | "Submitted" | "UnderReview" | "Approved" | "PartiallyApproved" | "Rejected";
export type ScoreBand = "High" | "Medium" | "Low" | "NotEligible";
export type QualityStatus = "Ok" | "Poor" | "NotChecked";
export type Severity = "Info" | "Warning" | "Block";

export type User = { id: string; name: string; email: string; role: Role };
export type AuthResponse = { token: string; expiresAt: string; user: User };
export type Option = { id: number; label: string; group: string | null };
export type Hospital = { id: number; name: string; city: string; isNetwork: boolean; standardRoomRate: number };
export type BillCategory = { id: number; name: string; isRoomOrIcu: boolean; isNonPayable: boolean };

export type PlanSummary = {
  id: number; name: string; type: PlanType; minEntryAge: number; maxEntryAge: number; roomRentPercent: number; icuRentPercent: number;
  coPayPercent: number; deductible: number; initialWaitingDays: number; pedWaitingMonths: number; defaultSpecificWaitingMonths: number;
  floaterAdultLoadPercent: number; floaterChildLoadPercent: number; fromPremium: number; sumInsuredOptions: number[];
};
export type PlanDetails = {
  plan: PlanSummary;
  rates: { ageFrom: number; ageTo: number; sumInsured: number; annualPremium: number }[];
  diseaseRules: { disease: string; icd10Code: string; waitingMonths: number | null; subLimitAmount: number | null }[];
};

export type MemberInput = { fullName: string; dateOfBirth: string; gender: Gender; relationship: Relationship; diseaseIds: number[] };
export type Quote = { isValid: boolean; annualPremium: number; baseRate: number; ratedAge: number; adultCount: number; childCount: number; loadFactor: number; errors: string[] };

export type PolicyListItem = {
  id: number; number: string; planName: string; planType: PlanType; status: PolicyStatus; startDate: string; endDate: string;
  sumInsured: number; remainingSumInsured: number; premium: number; memberCount: number; canRenew: boolean; awaitingPayment: boolean;
};
export type Member = {
  id: number; fullName: string; dateOfBirth: string; age: number; gender: Gender; relationship: Relationship; joinedDate: string;
  conditions: { disease: string; icd10Code: string; declaredOn: string }[];
};
export type PolicyDetails = {
  summary: PolicyListItem; firstInceptionDate: string; approvedTotal: number; plan: PlanSummary; members: Member[];
  payments: { amount: number; paidOn: string; mode: PaymentMode; status: string; transactionRef: string | null }[];
  claims: { id: number; number: string; member: string; status: ClaimStatus; claimed: number; approved: number | null; createdOn: string }[];
  previousYears: { id: number; number: string; startDate: string; endDate: string; status: PolicyStatus }[];
  renewalId: number | null;
};
export type RenewalPreview = {
  policyId: number; newStartDate: string; newEndDate: string; isContinuous: boolean; isEarly: boolean; carriedMembers: Member[]; quote: Quote; sumInsured: number;
};

export type ClaimInput = {
  memberId: number; hospitalId: number; diseaseId: number; claimType: ClaimType; admissionDate: string; dischargeDate: string;
  enteredBillTotal: number; enteredReceiptsTotal: number; claimedAmount: number;
};
export type ClaimMemberOption = { memberId: number; fullName: string; relationship: Relationship; planName: string; policyNumber: string };
export type ClaimListItem = {
  id: number; number: string; member: string; hospital: string; diagnosis: string; type: ClaimType; admissionDate: string; billTotal: number;
  claimed: number; score: number | null; band: ScoreBand | null; estimatedPayable: number | null; approved: number | null; status: ClaimStatus; createdOn: string;
};
export type BillItem = {
  id: number; category: string; categoryId: number; isRoomOrIcu: boolean; nonPayableItem: string | null; description: string; billDate: string;
  days: number | null; ratePerDay: number | null; billed: number; payable: number; deducted: number; deductionReason: string | null;
};
export type DocumentInfo = {
  id: number; docTypeId: number; documentType: string; fileName: string; contentType: string; sizeBytes: number; uploadedOn: string;
  quality: QualityStatus; remarks: string | null; blurScore: number | null; brightness: number | null;
};
export type RuleResult = { ruleName: string; passed: boolean; severity: Severity; message: string; scoreImpact: number };
export type StatusHistory = { from: ClaimStatus | null; to: ClaimStatus; changedBy: string; changedOn: string; remarks: string | null };
export type ClaimDetails = {
  summary: ClaimListItem; input: ClaimInput; policyId: number; policyNumber: string; planName: string; policyStatus: PolicyStatus;
  remainingSumInsured: number | null; receiptsTotal: number; customerPays: number | null; eligibility: string | null; lastAssessedOn: string | null;
  submittedOn: string | null; editable: boolean; canSubmit: boolean; billItems: BillItem[]; billItemsTotal: number;
  checklist: { docTypeId: number; documentType: string; isMandatory: boolean; uploaded: DocumentInfo[] }[];
  otherDocuments: DocumentInfo[]; ruleResults: RuleResult[]; history: StatusHistory[]; maxFileSizeMb: number;
};
export type CheckResult = { status: ClaimStatus; score: number; band: ScoreBand; estimatedPayable: number; message: string };

export type ReportMark = "Passed" | "Failed" | "Warning" | "Info";
export type ReadinessReport = {
  claimNumber: string; policyNumber: string; planName: string; memberName: string; relationship: string; hospital: string; diagnosis: string;
  claimType: ClaimType; admissionDate: string; dischargeDate: string; status: ClaimStatus; assessedOn: string | null; eligibility: string | null;
  score: number | null; band: ScoreBand | null;
  rules: { mark: ReportMark; ruleName: string; message: string; scoreImpact: number }[];
  documents: { documentType: string; requirement: string; uploaded: boolean; fileName: string | null; quality: QualityStatus | null; remarks: string | null }[];
  lines: { category: string; description: string; billed: number; payable: number; deducted: number; reason: string | null }[];
  claimLevelSteps: string[]; actionItems: string[]; roomTip: string | null; billTotal: number; linesBilled: number; linesPayable: number;
  linesDeducted: number; insurerPays: number | null; customerPays: number | null; approvedAmount: number | null; isAssessed: boolean;
};

export type QueueItem = {
  id: number; number: string; customer: string; patient: string; relationship: Relationship; diagnosis: string; hospital: string; type: ClaimType;
  submittedOn: string | null; score: number | null; band: ScoreBand | null; billTotal: number; estimatedPayable: number | null; status: ClaimStatus;
  assignedTo: string | null; assignedToMe: boolean;
};
export type OfficerClaim = {
  summary: QueueItem; report: ReadinessReport; customerEmail: string; customerPhone: string | null; customerCity: string | null;
  remainingSumInsured: number; suggestedAmount: number; canDecide: boolean; documents: DocumentInfo[]; history: StatusHistory[];
};

export type AuditLog = { id: number; user: string | null; action: string; entity: string; entityId: string | null; timestamp: string; details: string | null };
export type FieldSchema = {
  name: string; label: string; editor: "text" | "textarea" | "number" | "decimal" | "checkbox" | "select" | "date"; required: boolean; nullable: boolean;
  keyField: boolean; inList: boolean; help: string | null; options: { value: string; label: string }[];
};
export type TableInfo = { name: string; title: string; description: string; rows: number };
export type TableSchema = { name: string; title: string; description: string; keyGenerated: boolean; fields: FieldSchema[] };
export type Row = { key: string; display: Record<string, string>; values: Record<string, unknown> };
export type TablePage = { schema: TableSchema; rows: Row[]; page: number; pages: number; total: number };
