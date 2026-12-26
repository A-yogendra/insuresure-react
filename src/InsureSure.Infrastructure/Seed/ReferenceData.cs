using InsureSure.Core.Entities;
using InsureSure.Core.Enums;
using InsureSure.Core.Rules;

namespace InsureSure.Infrastructure.Seed;

/// <summary>Static reference data from CLAUDE.md Section 10. All names are fictional/illustrative.</summary>
public static class ReferenceData
{
    public const string BasicCare = "Basic Care";
    public const string FamilyShield = "Family Shield";
    public const string PremiumPlus = "Premium Plus";
    public const string SeniorSecure = "Senior Secure";

    public static List<InsurancePlan> Plans() => new()
    {
        new() { PlanName = BasicCare, PlanType = PlanType.Individual, MinEntryAge = 18, MaxEntryAge = 65, RoomRentPercent = 1, IcuRentPercent = 2,
                CoPayPercent = 20, Deductible = 0, InitialWaitingDays = 30, PedWaitingMonths = 36, DefaultSpecificWaitingMonths = 24,
                FloaterAdultLoadPercent = 35, FloaterChildLoadPercent = 20, IsActive = true },
        new() { PlanName = FamilyShield, PlanType = PlanType.Floater, MinEntryAge = 0, MaxEntryAge = 65, RoomRentPercent = 1, IcuRentPercent = 2,
                CoPayPercent = 10, Deductible = 0, InitialWaitingDays = 30, PedWaitingMonths = 36, DefaultSpecificWaitingMonths = 24,
                FloaterAdultLoadPercent = 35, FloaterChildLoadPercent = 20, IsActive = true },
        new() { PlanName = PremiumPlus, PlanType = PlanType.Floater, MinEntryAge = 0, MaxEntryAge = 65, RoomRentPercent = 2, IcuRentPercent = 4,
                CoPayPercent = 0, Deductible = 0, InitialWaitingDays = 30, PedWaitingMonths = 24, DefaultSpecificWaitingMonths = 24,
                FloaterAdultLoadPercent = 35, FloaterChildLoadPercent = 20, IsActive = true },
        new() { PlanName = SeniorSecure, PlanType = PlanType.Individual, MinEntryAge = 60, MaxEntryAge = 80, RoomRentPercent = 1, IcuRentPercent = 2,
                CoPayPercent = 20, Deductible = 10000, InitialWaitingDays = 30, PedWaitingMonths = 24, DefaultSpecificWaitingMonths = 24,
                FloaterAdultLoadPercent = 35, FloaterChildLoadPercent = 20, IsActive = true },
    };

    public static readonly (int From, int To)[] AgeBands = { (18, 35), (36, 45), (46, 55), (56, 65), (66, 80) };
    public static readonly decimal[] SumInsuredOptions = { 300000m, 500000m, 1000000m };

    /// <summary>Annual premium for the ₹3L sum insured by age band (illustrative).</summary>
    private static readonly decimal[] BasePremium3L = { 5600m, 7400m, 10800m, 16200m, 24500m };

    private static readonly Dictionary<string, decimal> PlanFactor = new()
    {
        [BasicCare] = 1.00m, [FamilyShield] = 1.10m, [PremiumPlus] = 1.60m, [SeniorSecure] = 1.25m
    };

    private static readonly Dictionary<decimal, decimal> SiFactor = new() { [300000m] = 1.00m, [500000m] = 1.35m, [1000000m] = 1.90m };

    public static List<PlanPremiumRate> PremiumRates(IEnumerable<InsurancePlan> plans)
    {
        var list = new List<PlanPremiumRate>();
        foreach (var plan in plans)
        foreach (var si in SumInsuredOptions)
        for (var i = 0; i < AgeBands.Length; i++)
        {
            var premium = BasePremium3L[i] * PlanFactor[plan.PlanName] * SiFactor[si];
            list.Add(new PlanPremiumRate
            {
                PlanId = plan.PlanId,
                AgeFrom = AgeBands[i].From,
                AgeTo = AgeBands[i].To,
                SumInsured = si,
                AnnualPremium = decimal.Round(premium / 10m, 0, MidpointRounding.AwayFromZero) * 10m
            });
        }
        return list;
    }

    // ---------------- Diseases (~135) ----------------
    // Flags: S = specific waiting disease, D = day-care, A = accident / injury code
    private static Disease D(string name, string icd, string cat, string flags = "") => new()
    {
        Name = name, Icd10Code = icd, Category = cat,
        IsSpecificWaitingDisease = flags.Contains('S'), IsDayCare = flags.Contains('D'), IsAccidentCode = flags.Contains('A')
    };

    public static List<Disease> Diseases() => new()
    {
        // Common illnesses
        D("Acute appendicitis", "K35", "Digestive"),
        D("Dengue fever", "A90", "Infectious"),
        D("Typhoid fever", "A01.0", "Infectious"),
        D("Pneumonia", "J18", "Respiratory"),
        D("Plasmodium falciparum malaria", "B50", "Infectious"),
        D("Infectious gastroenteritis", "A09", "Digestive"),
        D("Urinary tract infection", "N39.0", "Genitourinary"),
        D("Acute bronchitis", "J20", "Respiratory"),
        D("Viral fever", "B34.9", "Infectious"),
        D("Chikungunya fever", "A92.0", "Infectious"),
        D("Acute cholecystitis", "K81.0", "Digestive"),
        D("Acute pancreatitis", "K85", "Digestive"),
        D("Cellulitis", "L03", "Skin"),
        D("Acute hepatitis A", "B15", "Infectious"),
        D("Acute myocardial infarction", "I21", "Cardiac"),
        D("Cerebral infarction (stroke)", "I63", "Neurological"),
        D("Heart failure", "I50", "Cardiac"),
        D("Atrial fibrillation", "I48", "Cardiac"),
        D("COVID-19", "U07.1", "Respiratory"),
        D("Influenza", "J11", "Respiratory"),
        D("Sepsis", "A41.9", "Infectious"),
        D("Acute kidney injury", "N17", "Genitourinary"),
        D("Acute pyelonephritis", "N10", "Genitourinary"),
        D("Peptic ulcer", "K27", "Digestive"),
        D("Upper gastrointestinal haemorrhage", "K92.2", "Digestive"),
        D("Intestinal obstruction", "K56", "Digestive"),
        D("Bacterial meningitis", "G03", "Neurological"),
        D("Migraine", "G43", "Neurological"),
        D("Vertigo of vestibular origin", "H81", "ENT"),
        D("Anaemia", "D64.9", "Blood"),
        D("Leptospirosis", "A27", "Infectious"),
        D("Pulmonary tuberculosis", "A15", "Infectious"),
        D("Volume depletion (dehydration)", "E86", "Metabolic"),
        D("Bacterial food poisoning", "A05", "Digestive"),
        D("Acute tonsillitis", "J03", "ENT"),
        D("Pulmonary embolism", "I26", "Cardiac"),
        D("Deep vein thrombosis", "I80", "Cardiac"),
        D("Diverticulitis of intestine", "K57", "Digestive"),
        D("Hypertensive crisis", "I16", "Cardiac"),
        D("Angina pectoris", "I20", "Cardiac"),
        D("Acute hepatitis B", "B16", "Infectious"),
        D("Obstructive jaundice", "K83.1", "Digestive"),
        D("Acute asthma attack", "J46", "Respiratory"),
        D("Pleural effusion", "J90", "Respiratory"),
        D("Scrub typhus", "A75.3", "Infectious"),
        D("Acute otitis media", "H66", "ENT"),
        D("Ectopic pregnancy", "O00", "Gynaecology"),
        D("Malignant neoplasm of breast", "C50", "Oncology"),
        D("Malignant neoplasm of colon", "C18", "Oncology"),
        D("Lymphoma", "C85", "Oncology"),
        D("Seizure disorder (acute)", "R56", "Neurological"),
        D("Hypokalaemia", "E87.6", "Metabolic"),

        // Specific waiting diseases
        D("Senile cataract", "H25", "Specific waiting", "SD"),
        D("Inguinal hernia", "K40", "Specific waiting", "S"),
        D("Umbilical hernia", "K42", "Specific waiting", "S"),
        D("Osteoarthritis of knee (knee replacement)", "M17", "Specific waiting", "S"),
        D("Osteoarthritis of hip (hip replacement)", "M16", "Specific waiting", "S"),
        D("Calculus of kidney and ureter (kidney stones)", "N20", "Specific waiting", "S"),
        D("Haemorrhoids (piles)", "K64", "Specific waiting", "S"),
        D("Anal fissure", "K60", "Specific waiting", "S"),
        D("Anal fistula", "K60.3", "Specific waiting", "S"),
        D("Benign prostatic hyperplasia", "N40", "Specific waiting", "S"),
        D("Varicose veins of lower extremities", "I83", "Specific waiting", "S"),
        D("Cholelithiasis (gallstones)", "K80", "Specific waiting", "S"),
        D("Hydrocele", "N43", "Specific waiting", "S"),
        D("Leiomyoma of uterus (fibroids)", "D25", "Specific waiting", "S"),
        D("Deviated nasal septum", "J34.2", "Specific waiting", "S"),
        D("Chronic sinusitis", "J32", "Specific waiting", "S"),
        D("Chronic tonsillitis (tonsillectomy)", "J35", "Specific waiting", "SD"),
        D("Intervertebral disc disorder", "M51", "Specific waiting", "S"),
        D("Endometriosis", "N80", "Specific waiting", "S"),
        D("Glaucoma", "H40", "Specific waiting", "SD"),
        D("Pilonidal sinus", "L05", "Specific waiting", "S"),
        D("Excessive menstruation (hysterectomy)", "N92", "Specific waiting", "S"),
        D("Ureteric calculus (lithotripsy)", "N20.1", "Specific waiting", "SD"),
        D("Internal derangement of knee (arthroscopy)", "M23", "Specific waiting", "SD"),

        // Day-care procedures
        D("Chemotherapy session", "Z51.1", "Day care", "D"),
        D("Radiotherapy session", "Z51.0", "Day care", "D"),
        D("Dialysis", "Z49", "Day care", "D"),
        D("Blood transfusion for thalassaemia", "D56", "Day care", "D"),
        D("Excision of sebaceous cyst", "L72.1", "Day care", "D"),
        D("Excision of lipoma", "D17", "Day care", "D"),
        D("Colonic polypectomy", "K63.5", "Day care", "D"),
        D("Myringotomy for otitis media with effusion", "H65", "Day care", "D"),
        D("Carpal tunnel release", "G56.0", "Day care", "D"),
        D("Dilatation and curettage", "N85.0", "Day care", "D"),
        D("Coronary angioplasty", "Z95.5", "Day care", "D"),
        D("Cystoscopic removal of bladder stone", "N21", "Day care", "D"),
        D("Endoscopic variceal banding", "I85", "Day care", "D"),
        D("Excision of breast lump (fibroadenoma)", "D24", "Day care", "D"),

        // Chronic conditions (declared pre-existing diseases)
        D("Type 2 diabetes mellitus", "E11", "Chronic"),
        D("Type 1 diabetes mellitus", "E10", "Chronic"),
        D("Essential hypertension", "I10", "Chronic"),
        D("Asthma", "J45", "Chronic"),
        D("Hypothyroidism", "E03", "Chronic"),
        D("Hyperthyroidism", "E05", "Chronic"),
        D("Chronic ischaemic heart disease", "I25", "Chronic"),
        D("Chronic kidney disease", "N18", "Chronic"),
        D("Rheumatoid arthritis", "M05", "Chronic"),
        D("Hyperlipidaemia", "E78", "Chronic"),
        D("Chronic obstructive pulmonary disease", "J44", "Chronic"),
        D("Epilepsy", "G40", "Chronic"),
        D("Parkinson's disease", "G20", "Chronic"),
        D("Cirrhosis of liver", "K74", "Chronic"),
        D("Psoriasis", "L40", "Chronic"),
        D("Ankylosing spondylitis", "M45", "Chronic"),
        D("Systemic lupus erythematosus", "M32", "Chronic"),
        D("Obesity", "E66", "Chronic"),
        D("Depressive episode", "F32", "Chronic"),
        D("Chronic viral hepatitis B", "B18.1", "Chronic"),

        // Injury codes S00–T88 (accident claims)
        D("Open wound of head", "S01", "Injury", "A"),
        D("Fracture of skull and facial bones", "S02", "Injury", "A"),
        D("Intracranial injury (head injury)", "S06", "Injury", "A"),
        D("Dislocation of cervical vertebra", "S13", "Injury", "A"),
        D("Fracture of rib, sternum and thoracic spine", "S22", "Injury", "A"),
        D("Injury of intrathoracic organs", "S27", "Injury", "A"),
        D("Fracture of lumbar spine and pelvis", "S32", "Injury", "A"),
        D("Injury of intra-abdominal organs", "S36", "Injury", "A"),
        D("Fracture of shoulder and upper arm", "S42", "Injury", "A"),
        D("Dislocation of shoulder joint", "S43", "Injury", "A"),
        D("Fracture of forearm", "S52", "Injury", "A"),
        D("Fracture at wrist and hand level", "S62", "Injury", "A"),
        D("Fracture of femur", "S72", "Injury", "A"),
        D("Fracture of lower leg, including ankle", "S82", "Injury", "A"),
        D("Ligament tear of knee", "S83", "Injury", "A"),
        D("Fracture of foot", "S92", "Injury", "A"),
        D("Multiple injuries, unspecified", "T07", "Injury", "A"),
        D("Injury of unspecified body region", "T14", "Injury", "A"),
        D("Foreign body in respiratory tract", "T17", "Injury", "A"),
        D("Burn of head and neck", "T20", "Injury", "A"),
        D("Burn of lower limb", "T24", "Injury", "A"),
        D("Toxic effect of snake venom (snake bite)", "T63.0", "Injury", "A"),

        // Conditions mapped to permanent exclusions
        D("Cosmetic correction of keloid scar", "L91.0", "Excluded"),
        D("Intentional self-harm", "X84", "Excluded"),
        D("Alcohol dependence (de-addiction)", "F10.2", "Excluded"),
        D("Drug dependence (de-addiction)", "F19.2", "Excluded"),
        D("Morbid obesity (weight-control surgery)", "E66.01", "Excluded"),
        D("Female infertility", "N97", "Excluded"),
        D("Male infertility", "N46", "Excluded"),
        D("Gender dysphoria (reassignment surgery)", "F64.0", "Excluded"),
        D("Myopia (refractive error correction)", "H52.1", "Excluded"),
        D("Localised adiposity (liposuction)", "E65", "Excluded"),
        D("Androgenic alopecia (hair transplant)", "L64", "Excluded"),
    };

    public static List<PermanentExclusion> Exclusions(IReadOnlyDictionary<string, int> diseaseIdByIcd) => new()
    {
        new() { DiseaseId = diseaseIdByIcd["L91.0"], Description = "Cosmetic or plastic surgery not required for reconstruction after an accident, burn or cancer" },
        new() { DiseaseId = diseaseIdByIcd["X84"], Description = "Intentional self-inflicted injury or attempted suicide" },
        new() { DiseaseId = diseaseIdByIcd["F10.2"], Description = "Treatment for alcoholism and alcohol abuse" },
        new() { DiseaseId = diseaseIdByIcd["F19.2"], Description = "Treatment for drug or substance abuse" },
        new() { DiseaseId = diseaseIdByIcd["E66.01"], Description = "Obesity or weight-control treatment (bariatric surgery outside policy conditions)" },
        new() { DiseaseId = diseaseIdByIcd["N97"], Description = "Sterility and infertility treatment (female)" },
        new() { DiseaseId = diseaseIdByIcd["N46"], Description = "Sterility and infertility treatment (male)" },
        new() { DiseaseId = diseaseIdByIcd["F64.0"], Description = "Change-of-gender treatment" },
        new() { DiseaseId = diseaseIdByIcd["H52.1"], Description = "Refractive error correction below 7.5 dioptres" },
        new() { DiseaseId = diseaseIdByIcd["E65"], Description = "Liposuction and body contouring" },
        new() { DiseaseId = diseaseIdByIcd["L64"], Description = "Hair transplant and baldness treatment" },
        new() { DiseaseId = null, Description = "Unproven or experimental treatment" },
        new() { DiseaseId = null, Description = "Injury from hazardous or adventure sports" },
        new() { DiseaseId = null, Description = "Treatment arising from a breach of law with criminal intent" },
        new() { DiseaseId = null, Description = "War, invasion, nuclear or chemical contamination" },
    };

    public static List<(string Plan, string Icd, int? WaitingMonths, decimal? SubLimit)> PlanDiseaseRuleSpecs() => new()
    {
        (BasicCare, "H25", null, 40000m),
        (BasicCare, "M17", null, 150000m),
        (BasicCare, "M16", null, 150000m),
        (FamilyShield, "H25", null, 40000m),
        (FamilyShield, "M17", null, 150000m),
        (FamilyShield, "N20", null, 50000m),
        (PremiumPlus, "H25", 12, 60000m),
        (PremiumPlus, "M17", null, 250000m),
        (PremiumPlus, "K40", 12, null),
        (SeniorSecure, "H25", null, 40000m),
        (SeniorSecure, "M17", 24, 150000m),
        (SeniorSecure, "N40", 24, 75000m),
    };

    // ---------------- Non-payable items (~100) ----------------
    public static List<NonPayableItem> NonPayableItems()
    {
        var groups = new Dictionary<string, string[]>
        {
            ["Toiletries"] = new[] { "Baby food", "Baby utilities charges", "Beauty services", "Belts / braces", "Buds", "Cold pack / hot pack",
                "Carry bags", "Email / internet charges", "Food charges (other than patient's diet)", "Leggings", "Laundry charges",
                "Mineral water", "Sanitary pad", "Telephone charges", "Guest services", "Crepe bandage", "Diaper of any type", "Eyelet collar",
                "Slings", "Blood grouping and cross-matching of donors' samples", "Service charges where nursing charge also charged",
                "Television charges", "Surcharges", "Attendant charges", "Extra diet of patient", "Birth certificate", "Certificate charges",
                "Courier charges", "Conveyance charges", "Medical certificate", "Medical records", "Photocopies charges", "Mortuary charges",
                "Walking aids charges", "Oxygen cylinder (for usage outside the hospital)", "Spacer", "Spirometer", "Nebulizer kit",
                "Steam inhaler", "Armsling", "Thermometer", "Cervical collar", "Splint", "Diabetic foot wear", "Knee braces",
                "Knee immobilizer / shoulder immobilizer", "Lumbo sacral belt", "Nimbus bed or water or air bed charges",
                "Ambulance collar", "Ambulance equipment", "Abdominal binder", "Private nurses charges – special nursing charges",
                "Sugar free tablets", "Creams, powders, lotions (toiletries are not payable)", "ECG electrodes", "Gloves",
                "Nebulisation kit", "Any kit with no details mentioned", "Kidney tray", "Mask", "Ounce glass", "Oxygen mask",
                "Pelvic traction belt", "Pan can", "Trolly cover", "Urometer, urine jug", "Vasofix safety" } ,
            ["Room items"] = new[] { "Admission kit", "Barber charges", "Comb", "Eau-de-cologne / room fresheners", "Foot cover", "Gown",
                "Slippers", "Tissue paper", "Tooth paste", "Tooth brush", "Bed pan", "Face mask", "Flexi mask", "Hand holder",
                "Sputum cup", "Disinfectant lotions", "Luxury tax", "HVAC charges", "House keeping charges", "Air conditioner charges",
                "IM / IV injection charges", "Clean sheet", "Blanket / warmer blanket", "Admission charges", "Diabetic chart charges",
                "Documentation charges / administrative expenses", "Discharge procedure charges", "Daily chart charges",
                "Entrance pass / visitors pass charges", "Expenses related to prescription on discharge", "File opening charges" },
        };

        return groups.SelectMany(g => g.Value.Select(n => new NonPayableItem { ItemName = n, Category = g.Key })).ToList();
    }

    public static List<BillCategory> BillCategories() => new()
    {
        new() { Name = "Room Rent", IsRoomRent = true, IsProportionateApplicable = false },
        new() { Name = "ICU Charges", IsIcu = true, IsProportionateApplicable = false },
        new() { Name = "Doctor/Surgeon Fees", IsProportionateApplicable = true },
        new() { Name = "OT Charges", IsProportionateApplicable = true },
        new() { Name = "Investigations", IsProportionateApplicable = true },
        new() { Name = "Pharmacy", IsProportionateApplicable = false },
        new() { Name = "Consumables", IsNonPayable = true },
        new() { Name = "Nursing", IsProportionateApplicable = true },
        new() { Name = "Implants", IsProportionateApplicable = false },
        new() { Name = "Other", IsProportionateApplicable = false },
    };

    public static List<Hospital> Hospitals()
    {
        var cities = new (string City, string[] Names)[]
        {
            ("Hyderabad", new[] { "Charminar Multispeciality Hospital", "Banjara Care Hospital", "Deccan Lifeline Hospital", "Golconda Heart Institute",
                                  "Hussain Sagar Medical Centre", "Kondapur Family Hospital", "Secunderabad General Hospital", "Jubilee Hills Healing Centre" }),
            ("Bengaluru", new[] { "Cubbon Park Hospital", "Indiranagar Multispeciality Clinic", "Garden City Medical Centre", "Whitefield Care Hospital",
                                  "Jayanagar Lotus Hospital", "Koramangala Sunrise Hospital", "Malleshwaram Health Centre", "Hebbal Lake Hospital" }),
            ("Chennai", new[] { "Marina Coast Hospital", "Adyar River Medical Centre", "Mylapore Heritage Hospital", "T. Nagar Care Clinic",
                                "Velachery Lifeline Hospital", "Anna Nagar Multispeciality", "Guindy Health Institute", "Besant Nagar Hospital" }),
            ("Pune", new[] { "Shaniwar Wada Hospital", "Koregaon Park Medical Centre", "Deccan Gymkhana Hospital", "Kothrud Care Hospital",
                             "Hinjewadi Lifeline Hospital", "Aundh Sahyadri Clinic", "Viman Nagar Hospital", "Baner Hills Health Centre" }),
            ("Mumbai", new[] { "Gateway Multispeciality Hospital", "Marine Drive Medical Centre", "Bandra Seaside Hospital", "Andheri Care Hospital",
                               "Powai Lake Hospital", "Dadar Central Hospital", "Juhu Sunrise Clinic", "Colaba Heritage Hospital" }),
        };

        var rates = new[] { 8000m, 4500m, 6000m, 9500m, 3500m, 5000m, 2800m, 7000m };
        var list = new List<Hospital>();
        foreach (var (city, names) in cities)
        {
            for (var i = 0; i < names.Length; i++)
            {
                list.Add(new Hospital { Name = names[i], City = city, IsNetwork = i % 3 != 0, StandardRoomRate = rates[i] });
            }
        }
        return list;
    }

    public const string DocClaimForm = "Claim form";
    public const string DocDischargeSummary = "Discharge summary";
    public const string DocFinalBill = "Final bill with breakup";
    public const string DocReceipts = "Payment receipts";
    public const string DocInvestigations = "Investigation reports";
    public const string DocPrescriptions = "Prescriptions";
    public const string DocIdProof = "ID proof";
    public const string DocBankDetails = "Bank details (cancelled cheque)";
    public const string DocFir = "FIR / Medico-legal certificate";
    public const string DocDayCareSummary = "Day-care summary";

    public static List<DocumentType> DocumentTypes() => new[]
    {
        DocClaimForm, DocDischargeSummary, DocFinalBill, DocReceipts, DocInvestigations, DocPrescriptions,
        DocIdProof, DocBankDetails, DocFir, DocDayCareSummary
    }.Select(n => new DocumentType { Name = n }).ToList();

    public static List<(ClaimType Type, string Doc)> Checklist()
    {
        var illness = new[] { DocClaimForm, DocDischargeSummary, DocFinalBill, DocReceipts, DocInvestigations, DocPrescriptions, DocIdProof, DocBankDetails };
        var accident = illness.Append(DocFir);
        var dayCare = illness.Select(d => d == DocDischargeSummary ? DocDayCareSummary : d);
        return illness.Select(d => (ClaimType.Illness, d))
            .Concat(accident.Select(d => (ClaimType.Accident, d)))
            .Concat(dayCare.Select(d => (ClaimType.DayCare, d)))
            .ToList();
    }

    public static List<RuleSetting> RuleSettings()
    {
        RuleSetting S(string key, string value, SettingDataType type, string description) =>
            new() { SettingKey = key, SettingValue = value, DataType = type, Description = description };

        return new()
        {
            // Periods
            S(RuleSettingKeys.RenewalGraceDays, "30", SettingDataType.Int, "Days after EndDate within which a renewal keeps continuity (FirstInceptionDate and JoinedDate carried forward)."),
            S(RuleSettingKeys.SubmissionDeadlineDays, "30", SettingDataType.Int, "Days after discharge to submit; later submissions get a soft late-submission flag."),
            S(RuleSettingKeys.MoratoriumYears, "5", SettingDataType.Int, "Continuous years after which the moratorium protects against non-disclosure rejection."),
            S(RuleSettingKeys.PostDischargeBillDays, "0", SettingDataType.Int, "Days after discharge for which bill dates are still accepted."),
            S(RuleSettingKeys.PedReviewWindowMonths, "12", SettingDataType.Int, "Months after the pre-existing disease waiting period ends in which a PED claim is flagged for review."),
            // Image checks
            S(RuleSettingKeys.ImageChecksEnabled, "true", SettingDataType.Bool, "Run OpenCvSharp image quality checks on uploaded documents."),
            S(RuleSettingKeys.BlurThreshold, "100", SettingDataType.Decimal, "Minimum variance of the Laplacian; lower is blurry."),
            S(RuleSettingKeys.MinBrightness, "50", SettingDataType.Decimal, "Minimum mean grayscale brightness (0–255)."),
            S(RuleSettingKeys.MaxBrightness, "220", SettingDataType.Decimal, "Maximum mean grayscale brightness (0–255)."),
            S(RuleSettingKeys.MinWidth, "800", SettingDataType.Int, "Minimum image width in pixels."),
            S(RuleSettingKeys.MinHeight, "600", SettingDataType.Int, "Minimum image height in pixels."),
            S(RuleSettingKeys.MaxFileSizeMB, "5", SettingDataType.Int, "Maximum upload size in MB."),
            // Score
            S(RuleSettingKeys.MaxScore, "95", SettingDataType.Int, "Maximum likelihood score shown (never a guarantee)."),
            S(RuleSettingKeys.HighScoreMin, "80", SettingDataType.Int, "Minimum score for the High band."),
            S(RuleSettingKeys.MediumScoreMin, "50", SettingDataType.Int, "Minimum score for the Medium band."),
            S(RuleSettingKeys.AmountTolerance, "1", SettingDataType.Decimal, "Tolerance in rupees for amount consistency checks."),
            // Penalties (negative)
            S(RuleSettingKeys.MissingDocPenalty, "-20", SettingDataType.Int, "Score impact per missing mandatory document."),
            S(RuleSettingKeys.PoorQualityPenalty, "-10", SettingDataType.Int, "Score impact per poor-quality document."),
            S(RuleSettingKeys.ConsistencyPenalty, "-15", SettingDataType.Int, "Score impact per failed consistency check."),
            S(RuleSettingKeys.LateSubmissionPenalty, "-10", SettingDataType.Int, "Score impact for a late submission (soft flag)."),
            S(RuleSettingKeys.ExceedsSiPenalty, "-10", SettingDataType.Int, "Score impact when the payout is capped at the remaining sum insured."),
            S(RuleSettingKeys.AccidentCodePenalty, "-15", SettingDataType.Int, "Score impact for an accident claim without an injury (S00–T88) code."),
            S(RuleSettingKeys.PedRecentClaimPenalty, "-5", SettingDataType.Int, "Score impact for a pre-existing disease claim soon after its waiting period ended."),
            // Policy purchase
            S(RuleSettingKeys.FloaterMaxAdults, "2", SettingDataType.Int, "Maximum adults (Self, Spouse, Father, Mother) on a floater policy."),
            S(RuleSettingKeys.FloaterMaxChildren, "3", SettingDataType.Int, "Maximum children (Son, Daughter) on a floater policy."),
        };
    }
}
