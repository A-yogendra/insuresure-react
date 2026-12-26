# InsureSure – Build Specification (for Claude Code)

> Put this file in the repository root and rename it to `CLAUDE.md` (Claude Code reads that file automatically), or paste it at the start of the session.
> Build **one milestone at a time** (Section 12). After each milestone: build, run tests, and wait for the team to review before continuing.

---

## 1. Project summary

**InsureSure** is a health insurance web application covering the journey from **policy purchase** to **claim readiness**.

- A customer registers, buys a health policy (simplified flow with a simulated payment), adds family members and declares pre-existing conditions.
- After a hospitalisation, the customer raises a **reimbursement claim**, enters the bill line items and uploads documents.
- The system runs **configurable rule checks** and produces a **Claim Readiness Report** with:
  - an eligibility result,
  - document completeness, quality and consistency results,
  - a likelihood score (0–95),
  - a payout estimate (what the insurer pays and what the customer pays) with a line-by-line breakdown,
  - action items.
- A Verification Officer reviews submitted claims. An Admin manages all rules and reference data.

This is a **preliminary assessment tool only**. Final claim decisions belong to the insurer. All data is illustrative or synthetic.

**Domain:** BFSI → Insurance Operations → Health Insurance (reimbursement hospitalisation claims)

---

## 2. Tech stack (fixed)

| Area | Choice |
|---|---|
| Framework | ASP.NET Core MVC (.NET 8), C# |
| UI | Razor Views, Bootstrap 5, vanilla JavaScript |
| Database | Microsoft SQL Server (LocalDB for development) |
| ORM | Entity Framework Core 8 (code-first, migrations) |
| Authentication | ASP.NET Core Identity; roles: `Customer`, `Officer`, `Admin` |
| Image quality checks | OpenCvSharp4 (+ runtime package for Windows) |
| PDF → image conversion | A PDFium-based library (e.g. `PDFtoImage` NuGet) |
| PDF report | QuestPDF (Community licence) |
| Tests | xUnit |
| Phase 2 only | Tesseract OCR, ML.NET |
| External AI APIs | **None** |

---

## 3. Solution structure

```
InsureSure.sln
 ├─ src/InsureSure.Web            (MVC: Controllers, Views, ViewModels, Areas/Admin, Areas/Officer)
 ├─ src/InsureSure.Core           (Entities, Enums, DTOs, Interfaces, Rule engine, Payout engine, Score engine)
 ├─ src/InsureSure.Infrastructure (DbContext, EF configurations, Migrations, Seed data, File storage, Image checks, PDF report)
 └─ tests/InsureSure.Tests        (xUnit: rule engine, payout engine, score engine, 40 scenario claims)
```

**Coding rules:**
- Keep the business rules in `Core`, as **pure C# with no EF or HTTP code**, so they can be unit-tested.
- Expose them through interfaces: `IEligibilityService`, `IDocumentCheckService`, `IPayoutService`, `IScoreService`, `IClaimAssessmentService` (which runs all of them in order), `IImageQualityService`, `IFileStorageService`, `IReportService`.
- Every rule check produces a `RuleResult { RuleName, Passed, Severity (Info/Warning/Block), ScoreImpact, Message }`, which is saved to `RuleEvaluationResults`.

---

## 4. Global conventions (must follow)

- **Money:** `decimal(18,2)` in SQL, `decimal` in C#. Never use `double` or `float` for money. Cast to `decimal` before any division, e.g. `cap / actualRate`.
- **Dates:**
  - `AdmissionDate` and `DischargeDate` are `datetime2`, so the 24-hour rule can be tested.
  - Policy dates are `date`.
- **User references:** `UserId`, `ChangedBy` and `AssignedOfficerId` are `nvarchar(450)` foreign keys to `AspNetUsers.Id`.
- **Enums** are stored as strings (`HasConversion<string>()`).
- **Uploaded files:**
  - store them **outside `wwwroot`** (e.g. `App_Data/uploads/{claimId}/`);
  - rename each file to a **GUID**;
  - validate the **file signature (magic bytes)** as well as the extension (PDF `%PDF`, JPG `FF D8 FF`, PNG `89 50 4E 47`);
  - maximum size comes from `RuleSettings`;
  - serve files only through an authorised controller action.
- **Authorisation:** customers can see only their own policies and claims.
- All rule values come from the database (`InsurancePlans`, `PlanDiseaseRules`, `RuleSettings`). **Hard-code no business numbers.**

---

## 5. Database schema (final)

### A. Users and policies

**Customers**
- CustomerId (PK, int)
- UserId (FK → AspNetUsers, unique)
- FullName, DateOfBirth (date), Gender, Phone, Email, AddressLine, City, CreatedOn

**InsurancePlans**
- PlanId (PK)
- PlanName, PlanType (`Individual` / `Floater`)
- MinEntryAge, MaxEntryAge
- RoomRentPercent (e.g. 1.00), IcuRentPercent (e.g. 2.00)
- CoPayPercent, Deductible
- InitialWaitingDays (30), PedWaitingMonths (≤ 36), DefaultSpecificWaitingMonths (e.g. 24)
- FloaterAdultLoadPercent (e.g. 35), FloaterChildLoadPercent (e.g. 20)
- IsActive

**PlanPremiumRates**
- RateId (PK), PlanId (FK)
- AgeFrom, AgeTo, SumInsured, AnnualPremium

**Policies** – **one row per policy year**
- PolicyId (PK), PolicyNumber
- CustomerId (FK), PlanId (FK)
- PreviousPolicyId (self-FK, nullable)
- SumInsured
- FirstInceptionDate (date): **carried forward on continuous renewals; reset only if the renewal is after the grace period**
- StartDate, EndDate (date)
- PremiumAmount
- Status (`PendingPayment` / `Active` / `Expired` / `Lapsed`)

**PolicyMembers**
- MemberId (PK), PolicyId (FK)
- FullName, DateOfBirth, Gender
- Relationship (`Self` / `Spouse` / `Son` / `Daughter` / `Father` / `Mother`)
- **JoinedDate (date):** the date this person was first covered. Copy it forward on renewal.

**MemberConditions** (declared pre-existing diseases)
- Id (PK), MemberId (FK), DiseaseId (FK), DeclaredOn

**PremiumPayments**
- PaymentId (PK), PolicyId (FK)
- Amount, PaidOn, Mode (`UPI` / `Card` / `NetBanking`; simulated)
- Status, TransactionRef

### B. Reference and rule data

**Diseases**
- DiseaseId (PK), Name, Icd10Code, Category
- IsSpecificWaitingDisease (bool)
- IsDayCare (bool)
- IsAccidentCode (bool) – **include ICD-10 injury codes S00–T88** for accident claims

**PlanDiseaseRules**
- Id (PK), PlanId (FK), DiseaseId (FK)
- WaitingMonths (nullable)
- SubLimitAmount (nullable)
- Unique index on (PlanId, DiseaseId)

**PermanentExclusions**
- ExclusionId (PK), DiseaseId (FK, nullable), Description

**NonPayableItems**
- ItemId (PK), ItemName, Category

**BillCategories**
- CategoryId (PK), Name
- IsRoomRent, IsIcu
- IsProportionateApplicable
- IsNonPayable (e.g. "Consumables" = true)
- Seed: Room Rent, ICU Charges, Doctor/Surgeon Fees, OT Charges, Investigations, Pharmacy, Consumables, Nursing, Implants, Other

**Hospitals**
- HospitalId (PK), Name, City, IsNetwork, StandardRoomRate

**DocumentTypes**
- DocTypeId (PK), Name

**ClaimChecklist**
- Id (PK), ClaimType (`Illness` / `Accident` / `DayCare`), DocTypeId (FK), IsMandatory

**RuleSettings**
- SettingKey (PK), SettingValue, DataType, Description

### C. Claims

**Claims**
- ClaimId (PK), ClaimNumber
- PolicyId (FK – the policy-year row covering the admission date)
- MemberId (FK), HospitalId (FK), DiseaseId (FK)
- ClaimType
- AdmissionDate, DischargeDate (datetime2)
- **EnteredBillTotal**: the total printed on the hospital's final bill
- **EnteredReceiptsTotal**: the sum of the payment receipts
- ClaimedAmount
- EligibilityResult (`Eligible` / `NotEligible` / `NeedsReview`)
- LikelihoodScore (int), ScoreBand (`High` / `Medium` / `Low` / `NotEligible`)
- EstimatedPayable, CustomerPays, ApprovedAmount (nullable)
- Status (see Section 7.6)
- AssignedOfficerId (nullable)
- CreatedOn, LastAssessedOn, SubmittedOn

**ClaimBillItems**
- BillItemId (PK), ClaimId (FK), CategoryId (FK)
- NonPayableItemId (FK, nullable)
- Description
- BillDate (date)
- Days (nullable; for room and ICU rows), RatePerDay (nullable)
- BilledAmount, PayableAmount, DeductedAmount, DeductionReason

**ClaimDocuments**
- DocumentId (PK), ClaimId (FK), DocTypeId (FK)
- OriginalFileName, StoredFileName (GUID), ContentType, SizeBytes
- UploadedOn
- BlurScore, Brightness, Width, Height
- QualityStatus (`Ok` / `Poor` / `NotChecked`)
- Remarks

**RuleEvaluationResults**
- ResultId (PK), ClaimId (FK)
- RuleName, Passed, Severity, ScoreImpact, Message
- EvaluatedOn

**ClaimStatusHistory**
- Id (PK), ClaimId (FK)
- OldStatus, NewStatus
- ChangedBy, ChangedOn, Remarks

**AuditLogs**
- LogId (PK), UserId, Action, EntityName, EntityId, Timestamp, Details

### Relationships
- Customer 1–N Policies
- Plan 1–N Policies
- Policy 1–N PolicyMembers, PremiumPayments, Claims
- Policy 0..1–1 Policy (PreviousPolicyId)
- Member 1–N MemberConditions, Claims
- Disease 1–N MemberConditions, Claims, PlanDiseaseRules
- Plan 1–N PlanDiseaseRules, PlanPremiumRates
- Hospital 1–N Claims
- Claim 1–N ClaimBillItems, ClaimDocuments, RuleEvaluationResults, ClaimStatusHistory
- BillCategory 1–N ClaimBillItems
- NonPayableItem 0..1–N ClaimBillItems
- DocumentType 1–N ClaimChecklist, ClaimDocuments

Use `DeleteBehavior.Restrict` on all reference foreign keys. Use cascade only from a Claim to its child rows.

### Indexes and constraints
- Unique indexes on:
  - `Policies.PolicyNumber`
  - `Claims.ClaimNumber`
  - `MemberConditions(MemberId, DiseaseId)`
  - `ClaimChecklist(ClaimType, DocTypeId)`
  - `PlanDiseaseRules(PlanId, DiseaseId)`
- A **filtered unique index** on `Policies.PreviousPolicyId WHERE PreviousPolicyId IS NOT NULL`, so one policy can't be renewed twice.
- `ClaimBillItems`:
  - room and ICU lines require `Days > 0` and `RatePerDay > 0`;
  - all lines require `BilledAmount >= 0`.

---

## 6. Module 1 – Registration and policy issuance

1. **Register** (Identity) → create the `Customers` row → role `Customer`.
2. **Browse active plans** and pick a sum insured.
3. **Add members** (Floater: up to 2 adults + 3 children; Individual: Self only). Check each member's age against MinEntryAge and MaxEntryAge.
4. **Declare conditions** for each member, chosen from `Diseases`.
5. **Premium quote:**
   - Individual: the rate from `PlanPremiumRates` for the member's age band and sum insured.
   - Floater: `rate(eldest member's age band, SI) × (1 + FloaterAdultLoadPercent/100 × extraAdults + FloaterChildLoadPercent/100 × childCount)`, rounded to the rupee.
     - `adultCount` = members whose Relationship is Self, Spouse, Father or Mother.
     - `childCount` = members whose Relationship is Son or Daughter.
     - `extraAdults = Math.Max(0, adultCount - 1)`.
6. **Simulated payment** → `PremiumPayments` (Success) → the policy becomes `Active`.
   - StartDate = today, EndDate = StartDate + 1 year − 1 day.
   - FirstInceptionDate = StartDate.
   - JoinedDate = StartDate for each member.
7. **Renew:** create a **new** policy row with PreviousPolicyId set.
   - If renewed within the grace period (`RuleSettings.RenewalGraceDays`, default 30) after the old EndDate, copy FirstInceptionDate and each member's JoinedDate forward.
   - Otherwise reset them to the new StartDate.
   - **Clone every `PolicyMembers` row and its `MemberConditions` rows** onto the new policy:
     - on a renewal within the grace period, keep JoinedDate and DeclaredOn;
     - after the grace period, reset JoinedDate to the new StartDate.
   - Members added at renewal get JoinedDate = the new StartDate.
   - **Early renewal:** if renewed before the old EndDate, new StartDate = old EndDate + 1 day, so policy-year rows never overlap. The new row stays `PendingPayment` until paid, then becomes `Active` from its StartDate. When a policy's EndDate passes, mark it `Expired`.
8. **Policy view:** members, conditions, payments, and **remaining sum insured** (Section 7.1).

---

## 7. Claim assessment engine (core)

Run the steps in this order every time the customer clicks **"Check readiness"**. Save every `RuleResult`.

### 7.1 Policy verification (Block on failure)
- Find the policy-year row where `Status IN (Active, Expired)` **and** `StartDate ≤ AdmissionDate.Date ≤ EndDate`. Exclude `PendingPayment` and `Lapsed` rows. Keep `Expired` so a claim against last year's policy still resolves after renewal. If there's none → Block: "No active policy on admission date".
- The member belongs to that policy.
- **Remaining SI** = `SumInsured − SUM(ApprovedAmount)` of claims on **that policy row** with Status in (`Approved`, `PartiallyApproved`).
  - If remaining SI = 0 → Block: "Sum insured exhausted".

### 7.2 Eligibility rules
`coverStart = max(Policy.FirstInceptionDate, Member.JoinedDate)`

| Rule | Logic | On failure |
|---|---|---|
| Initial waiting | `ClaimType != Accident` and AdmissionDate < coverStart + InitialWaitingDays | Block |
| Specific disease waiting | Disease.IsSpecificWaitingDisease and AdmissionDate < coverStart + `COALESCE(PlanDiseaseRules.WaitingMonths, Plan.DefaultSpecificWaitingMonths)` months | Block |
| Pre-existing disease waiting | DiseaseId is in MemberConditions for the member, and AdmissionDate < coverStart + Plan.PedWaitingMonths | Block |
| Permanent exclusion | DiseaseId is in PermanentExclusions | Block |
| Minimum stay | `(Discharge − Admission).TotalHours < 24` and not Disease.IsDayCare | Block |
| Dates valid | DischargeDate ≥ AdmissionDate | Block |
| Accident diagnosis | ClaimType = Accident requires Disease.IsAccidentCode | Warning (−15) |
| Moratorium | If continuous years ≥ `MoratoriumYears` (5): Info, "Protected by 5-year moratorium; non-disclosure cannot be used to reject; officer may review only for fraud" | Info |

### 7.3 Document checks
- **Missing mandatory documents:** ClaimChecklist(ClaimType, IsMandatory) minus the uploaded DocTypes → one Warning per missing document (−20 each).
- **Image quality** (OpenCvSharp; PDF pages are converted to images first, and only the first page is checked in Phase 1):
  - BlurScore = variance of the Laplacian on the grayscale image; below `BlurThreshold` (100) → Poor.
  - Brightness = mean grayscale value, outside `MinBrightness` to `MaxBrightness` (50–220) → Poor.
  - Width or Height below the minimum (800 × 600) → Poor.
  - Each Poor document → Warning (−10).
- **Consistency checks** (each failure is a Warning, −15; tolerance = `RuleSettings.AmountTolerance`, default ₹1):
  - SUM(ClaimBillItems.BilledAmount) = EnteredBillTotal
  - EnteredReceiptsTotal = EnteredBillTotal
  - ClaimedAmount ≤ EnteredBillTotal
  - every BillDate is between AdmissionDate.Date and DischargeDate.Date + `PostDischargeBillDays` (default 0)
  - room/ICU rows: Days × RatePerDay = BilledAmount
  - total room + ICU days ≤ stay length in days
    - **Stay length** = `(DischargeDate.Date − AdmissionDate.Date).Days`, with a minimum of 1 day.
- **Late submission:** if today − DischargeDate > `SubmissionDeadlineDays` (30) → **Warning (−10), a soft flag, not a rejection**, because insurers may accept genuine delays.
- **Phase 2 only:** OCR-based name, date and amount matching. Do not implement in Phase 1.

### 7.4 Payout engine (InsureSure's chosen order; documented as a convention)
1. **Non-payable:** any line whose BillCategory.IsNonPayable or NonPayableItemId is not null → Payable = 0, reason "Non-payable item".
2. **Room cap:**
   - wardCap/day = SI × RoomRentPercent/100
   - icuCap/day = SI × IcuRentPercent/100
   - Payable for each room row = Days × min(RatePerDay, cap).
3. **Proportionate ratio** = min(1, wardCap ÷ ward RatePerDay), using the **ward (non-ICU) room row**. Phase 1 assumption: at most one ward row and one ICU row per claim. If there's no ward row, or its RatePerDay ≤ 0, the ratio is 1 (this also guards against dividing by zero).
   - Lines whose category has IsProportionateApplicable → Payable = Billed × ratio, reason "Proportionate deduction (x%)".
4. **Sub-limit:** if a PlanDiseaseRules.SubLimitAmount exists, cap the total payable at the sub-limit.
5. **Deductible:** subtract Plan.Deductible (not below 0).
6. **Co-pay:** subtract CoPayPercent of the remaining amount.
7. **Remaining SI:** cap at the remaining SI. If capped, add a Warning (−10).

**Line level vs claim level:**
- Steps 1–3 work **per bill line**. `SUM(ClaimBillItems.PayableAmount)` is the **subtotal before the sub-limit, deductible and co-pay** (₹1,01,250 for Ravi).
- Steps 4–7 work on the **claim total only**. Do not spread them back across individual lines. The result is `Claims.EstimatedPayable` (₹91,125 for Ravi).
- Store the subtotal and each claim-level deduction (sub-limit, deductible, co-pay, SI cap) as Info rule results, so the report can show them.

**Outputs:**
- EstimatedPayable, rounded to 2 decimals.
- CustomerPays = `Math.Max(0, EnteredBillTotal − EstimatedPayable)`.
- Every line's PayableAmount, DeductedAmount and DeductionReason.

**Room-choice tip:** only when the ward RatePerDay is above wardCap. Run a **hypothetical copy** of the claim (never saved):
- ward RatePerDay = wardCap;
- ward BilledAmount = Days × wardCap;
- **hypothetical EnteredBillTotal = EnteredBillTotal − (actual ward billed − capped ward billed)**;
- run steps 1–7 again.

Show: *"A ₹{cap}/day room would have avoided ₹{X} in room-rent and proportionate deductions, saving you ₹{Y} after co-pay."*
- X = (actual total deducted at line level) − (hypothetical total deducted at line level).
- Y = actual CustomerPays − hypothetical CustomerPays.
- For Ravi: X = 42,750, Y = 39,375. The hypothetical bill is ₹1,41,000 and the hypothetical CustomerPays is ₹19,500.

### 7.5 Likelihood score
- If any **Block** result exists: score = 0, ScoreBand = `NotEligible`, EligibilityResult = `NotEligible`.
- Otherwise: score = 100 + SUM(ScoreImpact), then **clamp to 0–MaxScore** (95). 95 is the maximum shown, because the score is never a guarantee.
- **Sign convention:** every penalty is stored as a **negative integer** in `RuleSettings` and `RuleEvaluationResults.ScoreImpact` (−20, −15, −10, −5). Passed and Info results have ScoreImpact = 0.
- If a pre-existing disease claim falls within `PedReviewWindowMonths` (12) after its waiting period ended: `PedRecentClaimPenalty` (−5), and EligibilityResult = `NeedsReview`.
- **Bands:** score ≥ `HighScoreMin` (80) is High; score ≥ `MediumScoreMin` (50) is Medium; anything lower is Low.

### 7.6 Status – derived separately from the score
| Condition | Status |
|---|---|
| Any Block | `NotEligible` |
| Any **fixable** warning: missing mandatory document, Poor document, failed consistency check, or an accident claim without an injury code | `ActionRequired`, **even when the band is High** |
| Only **non-fixable** warnings (late submission, exceeds remaining SI, recent pre-existing disease claim) or none at all | `Ready`. The customer can still submit, with the reduced score and the flags shown |
| Customer submits a `Ready` claim | `Submitted` |
| Officer opens it | `UnderReview` |
| Officer decides | `Approved` / `PartiallyApproved` / `Rejected`, with ApprovedAmount and remarks |

Write every status change to `ClaimStatusHistory`. A `Draft` claim has never been assessed.

---

## 8. Officer and Admin

**Officer area:**
- Queue of Submitted and UnderReview claims, filterable by status and score band.
- Claim detail page: bill lines with deductions, documents (viewed through a secure action), all RuleEvaluationResults, and the score.
- Actions: approve, partially approve, or reject, with an amount and remarks. Optionally assign to self.

**Admin area:** create, read, update and delete for:
- InsurancePlans, PlanPremiumRates, Diseases, PlanDiseaseRules, PermanentExclusions, NonPayableItems, BillCategories, Hospitals, DocumentTypes, ClaimChecklist, RuleSettings.

Validation:
- percentages between 0 and 100;
- all waiting-period months between 0 and 36, in line with IRDAI's maximum of 3 years;
- entry ages between 0 and 100, with Min ≤ Max.

---

## 9. Readiness report (QuestPDF + screen)

The report contains:
- Header: policy number, member, hospital, dates, claim number.
- Eligibility result and the rule list (✔ / ✖ / ℹ with messages).
- Document table: type, status, quality.
- Payout table: Category / Billed / Payable / Deducted / Reason, then the totals for Insurer pays and Customer pays.
- Score and band, action items, the room-choice tip.
- Footer disclaimer: *"Preliminary assessment only. Final decision rests with the insurer."*

---

## 10. Seed data (Infrastructure/Seed, idempotent)

- **Roles:** Customer, Officer, Admin.
- **Users:** 1 admin, 2 officers, and Customer logins for the 4 demo personas (see below).
  - Seed passwords come from `dotnet user-secrets` or `appsettings.Development.json`. Never commit real passwords.
  - Commit an `appsettings.Development.json.example` with placeholder values, and add the setup steps to the README.
- **InsurancePlans:** 4 plans.

| Plan | Type | Room % | ICU % | Co-pay % | Deductible (₹) | PED months | Specific months | Entry age |
|---|---|---:|---:|---:|---:|---:|---:|---|
| Basic Care | Individual | 1 | 2 | 20 | 0 | 36 | 24 | 18–65 |
| Family Shield | Floater | 1 | 2 | 10 | 0 | 36 | 24 | 0–65 (children allowed) |
| Premium Plus | Floater | 2 | 4 | 0 | 0 | 24 | 24 | 0–65 (children allowed) |
| Senior Secure | Individual | 1 | 2 | 20 | 10000 | 24 | 24 | 60–80 |

- **PlanPremiumRates:** age bands 18–35, 36–45, 46–55, 56–65, 66–80; sum insured ₹3L, ₹5L, ₹10L.
- **Diseases:** about 120, with ICD-10 codes:
  - common illnesses (appendicitis K35, dengue A90, typhoid A01, pneumonia J18…);
  - specific-waiting diseases (cataract H25, hernia K40, knee replacement M17, kidney stones N20, piles K64…);
  - day-care procedures (cataract, chemotherapy, dialysis…);
  - chronic conditions for declared pre-existing diseases (diabetes E11, hypertension I10, asthma J45…);
  - about 20 injury codes (S00–T88).
- **PlanDiseaseRules:** for example, cataract sub-limit ₹40,000; knee replacement sub-limit ₹1,50,000.
- **PermanentExclusions:** about 15 (cosmetic surgery, self-inflicted injury, substance abuse treatment, experimental treatment…).
- **NonPayableItems:** about 100 consumables (gloves, masks, admission kit, toiletries…).
- **BillCategories:** see Section 5B. Room Rent, ICU, Pharmacy and Implants have IsProportionateApplicable = false; Doctor, OT, Investigations and Nursing have it true; Consumables has IsNonPayable = true.
- **Hospitals:** 40 across Hyderabad, Bengaluru, Chennai, Pune and Mumbai.
- **DocumentTypes and ClaimChecklist:**
  - Illness: claim form, discharge summary, final bill with breakup, payment receipts, investigation reports, prescriptions, ID proof, bank details.
  - Accident: the Illness documents + FIR or medico-legal certificate.
  - DayCare: like Illness, with a day-care summary instead of the discharge summary.
- **RuleSettings:**
  - Periods: RenewalGraceDays 30, SubmissionDeadlineDays 30, MoratoriumYears 5, PostDischargeBillDays 0, PedReviewWindowMonths 12.
  - Image checks: BlurThreshold 100, MinBrightness 50, MaxBrightness 220, MinWidth 800, MinHeight 600, MaxFileSizeMB 5.
  - Score: MaxScore 95, HighScoreMin 80, MediumScoreMin 50, AmountTolerance 1.
  - Penalties (**negative** values): MissingDocPenalty −20, PoorQualityPenalty −10, ConsistencyPenalty −15, LateSubmissionPenalty −10, ExceedsSiPenalty −10, AccidentCodePenalty −15, PedRecentClaimPenalty −5.
- **Synthetic data generator** (C#, fixed random seed so results repeat):
  - 80 customers;
  - their policies with **StartDates back-dated by 0–5 years**, with renewal chains;
  - about 200 members, with declared conditions on about 25% of them;
  - **400 historical claims** with outcomes, approved amounts, bill items and status history.
  - Use fictional Indian names and cities. **No real personal data.**
- **Demo personas** (each has a Customer login):
  - **Ravi (34)** – Family Shield ₹5L. FirstInceptionDate 3 years ago, renewed continuously, so there are 3 policy-year rows → the main demo (Section 11, scenario 1).
  - **Priya** – policy started 2 months ago → cataract claim blocked by the specific waiting period.
  - **Suresh** – Basic Care; FirstInceptionDate and DeclaredOn (diabetes) both about 1 year ago → a diabetes-related claim blocked by the 36-month pre-existing disease waiting period.
  - **Anita** – a ₹3L policy whose current year is fully used by Approved claims → "Sum insured exhausted".

---

## 11. Acceptance tests

**Scenario 1 – Ravi (must pass exactly):**
- Plan: SI ₹5,00,000, ward cap 1%, co-pay 10%.
- Stay: 3 days in a ₹8,000/day room; appendicitis K35; ClaimType Illness.
- Bill lines:

| Line | Billed | Expected payable |
|---|---|---|
| Room (3 × 8,000) | 24,000 | 15,000 |
| Doctor | 40,000 | 25,000 |
| OT | 30,000 | 18,750 |
| Investigations | 20,000 | 12,500 |
| Pharmacy | 30,000 | 30,000 |
| Consumables | 6,000 | 0 |
| **Total** | **1,50,000** | **1,01,250** |

- Co-pay 10,125 → **EstimatedPayable 91,125**, **CustomerPays 58,875**.
- Room tip: avoided deductions **42,750**; out-of-pocket saving **39,375**.
- **First assessment:** itemised bill missing (−20), blurry discharge summary (−10), receipts total ≠ bill total (−15) → **score 55, Medium, ActionRequired**.
- **After fixes:** **score 95, High, Ready**.

**Scenarios 2–40:** create xUnit data-driven tests covering every rule:
- each Block;
- each Warning;
- day-care under 24 hours (passes);
- an accident inside the initial 30 days (passes);
- a member added at renewal (waiting period counted from JoinedDate);
- renewal after the grace period (FirstInceptionDate resets);
- a sub-limit cap;
- the deductible;
- capping at remaining SI;
- remaining SI = 0;
- the score clamped at 0 and at 95;
- a High band with a missing mandatory document → ActionRequired;
- the moratorium Info result;
- late submission only → still `Ready` (non-fixable warning);
- early renewal → the new StartDate is the old EndDate + 1 day, and members and conditions are cloned;
- claims against PendingPayment or Lapsed policies → Block;
- the room tip for Ravi → X = 42,750 and Y = 39,375.

The test runner prints the **detection rate** (expected issues found ÷ expected issues). The target is **≥ 80%**; aim for 100% with the rule engine.

---

## 12. Milestones (build in this order; stop after each one for review)

1. **Skeleton:** the solution and its projects, Identity with roles, layout, EF DbContext, all entities and configurations, the first migration.
   - **After generating the migration, print a schema summary:** every table with its columns, SQL types, keys, indexes (including the filtered unique index) and delete behaviours. The team checks `decimal(18,2)`, `datetime2` and `Restrict` before Milestone 2.
2. **Seed data:** reference data + demo personas + the synthetic data generator.
3. **Module 1:** plans, members, conditions, premium quote, simulated payment, policy issue, renewal, policy view with remaining SI.
4. **Claim entry:** claim form, bill line items, document upload (secure storage + magic-byte check).
5. **Core engines (with unit tests first):** eligibility, document checks (without the image check), payout, score, status. Scenario 1 must pass.
6. **Image quality:** OpenCvSharp checks + PDF-to-image conversion.
   - `PDFtoImage` renders to a SkiaSharp `SKBitmap`. Encode it to PNG bytes in memory, then load it with `Cv2.ImDecode`.
   - Use `OpenCvSharp4.runtime.win` on Windows. Document the Linux/macOS runtime packages in the README, and add a `RuleSettings.ImageChecksEnabled` switch so the app still runs without the native runtime.
7. **Readiness report:** screen view + QuestPDF export + room-choice tip.
   - Set `QuestPDF.Settings.License = LicenseType.Community;` in `Program.cs`, otherwise QuestPDF throws at runtime.
8. **Officer area:** queue, detail, decision, status history.
9. **Admin area:** create, read, update and delete for every reference and rule table.
10. **Tests:** all 40 scenarios + the detection-rate report; README with setup steps (LocalDB, migrations, seed, OpenCvSharp runtime).
11. **(Phase 2, optional)** Tesseract OCR matching, ML.NET approval model, analytics dashboard, maternity, no-claim bonus, sum-insured restoration.

---

## 13. Out of scope (Phase 1)

Cashless claims, real payment gateways, real insurer integration, maternity, no-claim bonus, sum-insured restoration, OCR, ML, handwritten documents, medical underwriting, and multiple ward-room segments in one claim.
