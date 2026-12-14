# 02 — تصميم قاعدة البيانات (ERD)

> **القاعدة:** SQL Server — **55 جدولاً** في 6 مجموعات وظيفية.
> **المرجع التنفيذي:** [schema.sql](schema.sql) (DDL كامل) — الاثنان متطابقان؛ أي اختلاف = خطأ يُبلَّغ.
> **القرارات المالية:** [07-financial-architecture.md](07-financial-architecture.md) — **OD-1…OD-6 معتمدة** (10 ديسمبر 2026).
> **عقد API المالي المبدئي:** [10-financial-api-contract.md](10-financial-api-contract.md).

---

## 1. مبادئ التصميم

| المبدأ | القرار |
|---------|--------|
| التسمية | جداول PascalCase جمع، أعمدة PascalCase مطابقة لخصائص C# (EF Core) |
| المفتاح الأساسي | `Id` من نوع `bigint` (Identity)، أو PK مركب حيث يلزم |
| المفتاح الأجنبي | `{Entity}Id` + FK حقيقي في SQL (ليست أسماء نصية) |
| التدقيق | `CreatedAt` (+ `UpdatedAt` حيث يُعدَّل) + `CreatedByUserId`/`PostedByUserId` على المستندات المالية |
| **الحذف** | **ممنوع على السجلات المالية** (تصحيح بعكس/بديل فقط)؛ حذف ناعم `IsDeleted` للسيارات/المصروفات غير المرحَّلة؛ CRUD عادي للبيانات المرجعية |
| **الأموال** | `decimal(19,4)` للمبالغ، `decimal(19,8)` للأسعار، `decimal(9,6)` للنسب — **لا float/double أبداً**، **لا عملة ضمنية**: كل مبلغ يرافقه `CurrencyCode` |
| **تسعير المستندات** | `RecognitionRate` = **سعر المعاملة في تاريخ الاعتراف** (من `FxRates` أو يدوي موثق) — لا يُشتق من قيمة اللوت (OD-4) |
| **تقييم النقد الأجنبي** | **MWA موحد** لكل خزينة/عملة (مشتق من `CurrencyLots`)؛ تغيّراته تذهب لفروقات العملة — لا للسيارات (OD-4) |
| الدقة | محسوبة في C# بـ `decimal` + `AwayFromZero`؛ لا أعمدة محسوبة ضربية في SQL (تفصيل: 07 §10) |
| التواريخ | `datetime2` بتوقيت UTC؛ العرض محلياً |
| **العزل** | `TenantId NOT NULL` في كل جدول معرض/مال + فهرس مركب `(TenantId, …)` + Global Query Filter — ولا يُقبل TenantId من العميل |
| **دورة المستندات** | `Status ∈ {Draft, Posted, Reversed, Replaced}` + `ReversalOfId`/`ReplacedById` + `CorrectionReason` + `IdempotencyKey` |
| **الفترات المحاسبية** | كل مستند يُرحَّل في فترة مفتوحة (`AccountingPeriodId`)؛ لا إقفال مزدوج (OD-2/OD-3) |
| **مصادر الحقيقة** | نقد ← `CashboxEntries`؛ تكلفة سيارة ← `VehicleCostComponents`؛ التزامات ← مستندات − إسندات؛ محاسبة ← `JournalLines` (مولَّد) — لا نسخ متعارضة (07 §9.2) |
| الميزات | فصل صارم: `Features` (سيارة) ≠ `SubscriptionFeatures` (اشتراك) |
| العقود المالية | `FinancialDocuments` رأس موحد لكل المستندات المالية + جداول تفصيل (07 §6) |

---

## 2. المخطط الشامل (Overview)

```mermaid
erDiagram
    TENANTS ||--o{ USERS : "has"
    TENANTS ||--o{ CARS : "owns"
    TENANTS ||--o{ CASHBOXES : "has"
    TENANTS ||--o{ FINANCIAL_DOCUMENTS : "has"
    TENANTS ||--o{ SUPPLIERS : "has"
    TENANTS ||--o{ JOURNAL_ENTRIES : "has"
    TENANTS ||--o{ ACCOUNTING_PERIODS : "closes"

    CASHBOXES ||--o{ CASHBOX_ENTRIES : "ledger"
    CASHBOXES ||--o{ CURRENCY_LOTS : "receipts-log"
    FINANCIAL_DOCUMENTS ||--o{ CURRENCY_LOTS : "creates"
    FINANCIAL_DOCUMENTS ||--o{ CASHBOX_ENTRIES : "generates"

    FINANCIAL_DOCUMENTS ||--o| PURCHASE_LINES : "detail"
    FINANCIAL_DOCUMENTS ||--o| MAINTENANCE_DETAILS : "detail"
    FINANCIAL_DOCUMENTS ||--o| EXPENSE_DETAILS : "detail"
    FINANCIAL_DOCUMENTS ||--o| SALE_DETAILS : "detail"
    FINANCIAL_DOCUMENTS ||--o| EXCHANGE_DEAL_DETAILS : "detail"
    FINANCIAL_DOCUMENTS ||--o{ COST_ALLOCATIONS : "allocates"
    FINANCIAL_DOCUMENTS ||--o{ PAYMENT_APPLICATIONS : "applies"
    FINANCIAL_DOCUMENTS ||--o{ VEHICLE_COST_COMPONENTS : "creates"
    FINANCIAL_DOCUMENTS ||--o{ DOCUMENT_ATTACHMENTS : "evidence"
    FINANCIAL_DOCUMENTS ||--o{ INSTALLMENT_SCHEDULES : "schedule"

    CARS ||--o{ PURCHASE_LINES : "purchased-as"
    CARS ||--o{ COST_ALLOCATIONS : "receives"
    CARS ||--o{ VEHICLE_COST_COMPONENTS : "cost-basis"

    JOURNAL_ENTRIES ||--o{ JOURNAL_LINES : "has"
    CHART_OF_ACCOUNTS ||--o{ JOURNAL_LINES : "posts-to"
```

**خريطة المجموعات:**

| المجموعة | الجداول | القسم |
|----------|---------|-------|
| الهوية والعزل | Tenants, Users, Permissions, UserPermissions, VerificationCodes | §3 |
| بيانات المعرض | CarStatuses, Cars, CarImages, Features, CarFeatureAssignments, Customers | §4 |
| الخزائن والصرافة | Currencies, FxRates, Cashboxes, CashboxEntries, CurrencyLots, ExchangeDealDetails, ExchangeDealAllocations | §5 |
| المستندات والتكاليف | FinancialDocuments, Suppliers, PurchaseLines, PaymentApplications, CostAllocations, VehicleCostComponents, LoanDetails | §6 |
| التشغيل المالي | MaintenanceCenters, MaintenanceCenterPhones, MaintenanceDetails, ExpenseCategories, ExpenseDetails, SaleDetails, InstallmentSchedules | §7 |
| المحاسبة والرقابة | ChartOfAccounts, JournalEntries, JournalLines, AccountingPeriods, DocumentAttachments, FxRevaluationRuns, FxRevaluationRates, FxRevaluationLines, IdempotencyKeys, DocumentCounters | §8 |
| السوق والثقة | PublicShares, ShareViews, DealerVerifications, VerificationDocuments, DealerReviews, ListingReports, MarketplaceEvents | §9 |
| المنصة والفوترة | SubscriptionPlans, SubscriptionFeatures, PlanFeatures, TenantSubscriptions, SubscriptionInvoices, SubscriptionPayments | §10 |

---

## 3. الوحدة 1 — الهوية والعزل

```mermaid
erDiagram
    TENANTS ||--o{ USERS : "has"
    USERS ||--o{ USER_PERMISSIONS : "granted"
    PERMISSIONS ||--o{ USER_PERMISSIONS : "granted"
    USERS ||--o{ VERIFICATION_CODES : "receives"
```

**Tenants** — أعمدة إضافية: `FunctionalCurrencyCode` (FK → Currencies، افتراضي 'LYD') + `Status` + بيانات السوق العام.
**Users** — `TenantId` (NULL = سوق/منصة)، الأدوار، التوكنات، التحقق.
**Permissions / UserPermissions** — تشمل صلاحيات مالية: `TreasuryView/TreasuryManage, ExchangeCreate, PurchasesManage, CostsManage, AccountingView, CogsAdjust` (تعديل ما بعد البيع — OD-3) + `PeriodClose` (إقفال الفترات وإعادة التقييم — قرار 1/ملحق 9؛ المصفوفة = 31).
**VerificationCodes** — OTP.

---

## 4. الوحدة 2 — بيانات المعرض (السيارات والعملاء)

```mermaid
erDiagram
    CAR_STATUSES ||--o{ CARS : "classifies"
    CARS ||--o{ CAR_IMAGES : "has"
    FEATURES ||--o{ CAR_FEATURE_ASSIGNMENTS : "assigned"
    CARS ||--o{ CAR_FEATURE_ASSIGNMENTS : "has"
    CUSTOMERS ||--o{ SALE_DETAILS : "buys"
    CARS ||--o| SALE_DETAILS : "sold-as"
```

**Cars** — بيانات المركبة والتسويق. **لا `CostPrice`/`ShippingCost`** — التكلفة حصراً من `VehicleCostComponents`. `SellingPrice` + `ListingCurrencyCode` (سعر طلب تسويقي — ليس حقيقة مالية). الأعمدة الفنية/التسويقية كما كانت + `IsDeleted/DeletedAt`.
**CarStatuses** — مرجع مزروع (1..4).
**CarImages / Features / CarFeatureAssignments / Customers** — كما كانت.

---

## 5. الوحدة 3 — الخزائن والصرافة (Treasury)

```mermaid
erDiagram
    CURRENCIES ||--o{ CASHBOXES : "denominates"
    CURRENCIES ||--o{ FX_RATES : "quoted"
    CASHBOXES ||--o{ CASHBOX_ENTRIES : "ledger"
    CASHBOXES ||--o{ CURRENCY_LOTS : "receipts-log"
    FINANCIAL_DOCUMENTS ||--o{ CURRENCY_LOTS : "creates"
    FINANCIAL_DOCUMENTS ||--o| EXCHANGE_DEAL_DETAILS : "is-exchange"
    FINANCIAL_DOCUMENTS ||--o{ EXCHANGE_DEAL_ALLOCATIONS : "allocated"
    CARS ||--o{ EXCHANGE_DEAL_ALLOCATIONS : "funded-for"
```

**Currencies** (Code PK, Name, MinorUnits, IsActive) — LYD=3, USD=2, KRW=0, JPY=0…
**FxRates** — سعر مرجعي (CurrencyCode, RateDate, Rate, Source) — **مصدر سعر المعاملة عند الاعتراف** (OD-4).
**Cashboxes** — `Name, CurrencyCode (ثابت), Type ∈ {Cash, Bank}, IsActive, MwaBookRate DECIMAL(19,8) [مشتق — cache]`.
**CashboxEntries** — **دفتر غير قابل للتعديل**: `CashboxId, DocumentId (FK إجباري), Direction ∈ {In, Out}, Amount (>0), CounterEntryId, SequenceNo, OccurredAt`. الرصيد الحالي/التاريخي = SUM مشتق (07 §2).
**CurrencyLots** — **سجل واردات العملة** (OD-4 — المصدر/التاريخ/السعر لكل دفقة): `CashboxId, SourceDocumentId, LotDate, UnitsReceived, EffectiveRate (19,8), BookCostFunctional (19,4), Notes`. **كل حركة In تنشئ لوتاً**؛ المنصرفات تُخصم بقيمة MWA (لا تتبع لوتات). `MwaBookRate = ΣBookCost ÷ ΣUnits` — مشتق دائماً.
**ExchangeDealDetails** (1:1 مع ExchangeDeal): `PaidCashboxId, ReceivedCashboxId, EffectiveRate (19,8), ReferenceRate?, CommissionAmount, CommissionCurrencyCode, CommissionTreatment ∈ {0 Expense [افتراضي], 1 CapitalizeToVehicles [استثناء — OD-1]}, CommissionPaymentMethod ∈ {IncludedInPaidAmount, SeparatePayment, DeductedFromReceived}, CapitalizeJustification? (إلزامي عند الترأيس), CounterpartyName, CounterpartyContact?`.
**ExchangeDealAllocations** — **تتبع اقتصادي فقط** (لا أثر محاسبي): `TargetType ∈ {Car, Liability}, TargetCarId?, TargetDocumentId?, AllocatedReceivedUnits, Notes` — أساس تقرير «التكلفة النقدية الفعلية» (07 §8.3).

---

## 6. الوحدة 4 — المستندات المالية والمشتريات والتكاليف

```mermaid
erDiagram
    SUPPLIERS ||--o{ FINANCIAL_DOCUMENTS : "billed-to"
    FINANCIAL_DOCUMENTS ||--o{ PURCHASE_LINES : "lines"
    CARS ||--o{ PURCHASE_LINES : "line-target"
    FINANCIAL_DOCUMENTS ||--o{ PAYMENT_APPLICATIONS : "target"
    FINANCIAL_DOCUMENTS ||--o{ PAYMENT_APPLICATIONS : "payment"
    FINANCIAL_DOCUMENTS ||--o{ COST_ALLOCATIONS : "allocates"
    CARS ||--o{ COST_ALLOCATIONS : "allocated-to"
    FINANCIAL_DOCUMENTS ||--o{ VEHICLE_COST_COMPONENTS : "source"
    CARS ||--o{ VEHICLE_COST_COMPONENTS : "accumulates"
```

**FinancialDocuments** — رأس موحد (`DocType`): `PurchaseInvoice=1, CostDocument=2, MaintenanceOrder=3, Expense=4, Sale=5, ExchangeDeal=6, Payment=7, Transfer=8, OpeningBalance=9, AllocationAdjustment=10, CogsAdjustment=11, ManualJournal=12, Revaluation=13, Loan=14` (قروض/التزامات نقدية أخرى — نطاق أدنى OD-7).
الأعمدة: `TenantId, DocType, DocNumber (فريد لكل Tenant+Type), DocDate, DueDate? (أساس بيانات Aging — OD-5), Status, CurrencyCode, OriginalAmount, RecognitionRate (19,8 — سعر المعاملة عند الاعتراف), FunctionalAmount, SupplierId?, CustomerId?, AccountingPeriodId? (الفترة المستهدفة — تُثبت عند الترحيل), ReversalOfId?, ReplacedById?, CorrectionReason?, IdempotencyKey? (فريد), Notes, CreatedByUserId, PostedByUserId, PostedAt, RowVersion`.
**Suppliers** — موردون: `Name, Country?, DefaultCurrencyCode, Contact*, Notes, IsActive`.
**PurchaseLines** — سطر شراء لكل سيارة: `PurchaseDocumentId, CarId, Description?, OriginalAmount, RecognitionRate, FunctionalAmount`.
**PaymentApplications** — إسناد دفعة: `PaymentDocumentId, TargetDocumentId, TargetInstallmentId? (إسناد لقسط — OD-5), AppliedOriginal, AppliedFunctional`.
**CostAllocations** — توزيع مستند تكلفة: `CostDocumentId, AllocationDocumentId (الأصلي أو Adjustment), CarId, OriginalAmount (سالب في التعديلات), FunctionalAmount, Method ∈ {Manual, Equal, ByPurchaseValue, ByCount, ByWeight, ByVolume, ByRatio}, RatioValue?, ReversalOfId?, Notes`.
**VehicleCostComponents** — **دفتر تكلفة السيارة (مصدر الحقيقة)**: `CarId, ComponentClass ∈ {PurchaseBase, AllocatedCost, CapitalizedMaintenance, CapitalizedCommission, CreditNote, PostSaleAdjustment, ManualAdjustment}, SourceDocumentId, CurrencyCode, OriginalAmount, RecognitionRate, FunctionalAmount, RecognizedAt, IsPostSale, IsReversed, ReversalOfComponentId?`.
`LandedCost = Σ FunctionalAmount (غير المعكوسة، ما عدا PostSaleAdjustment)` — **بسعر المعاملة عند الاعتراف** (لا MWA ولا قيمة لوت — OD-4).
**LoanDetails** (1:1 مع مستند `Loan` — النطاق الأدنى الموسّع P-2): `CounterpartyName, CounterpartyContact?, LoanType ∈ {Received [مستلم — التزام], Granted [ممنوح — أصل], OtherMonetaryObligation}, StartDate, MaturityDate?, FxTreatment ∈ {AutoPnL, ManualReview} [P-1], Notes` — أصل المبلغ/تاريخ الاعتراف/سعر الصرف من رأس المستند؛ **الرصيد المتبقي يُحتسب** (أصل − التسديدات المسجلة عبر `PaymentApplications`) بالعملة الأجنبية؛ التسديدات عبر محرك الدفع والخزينة (المبلغ المخصص لخفض الأصل محدد)؛ الرصيد المتبقي **بند نقدي يُعاد تقييمه** (ItemType=Loan) مع الاحتفاظ بسعر قبل/بعد والفرق والفترة والقيد والمستخدم والمستندات؛ **الفوائد المستحقة تُثبت كبنود منفصلة يدوية** (مستندات مستقلة) وتدخل نطاق إعادة التقييم حسب طبيعتها — بلا محرك آلي للفوائد. **النطاق كافٍ لإعادة تقييم أصل القرض المتبقي — وليس نظاماً متكاملاً لإدارة التمويل** (بلا جدولة أقساط آلية/فوائد آلية/إطفاء آلي/إدارة تمويل متقدمة).

---

## 7. الوحدة 5 — التشغيل المالي (صيانة/مصروفات/مبيعات/أقساط)

```mermaid
erDiagram
    MAINTENANCE_CENTERS ||--o{ MAINTENANCE_CENTER_PHONES : "has"
    MAINTENANCE_CENTERS ||--o{ MAINTENANCE_DETAILS : "performs"
    CARS ||--o{ MAINTENANCE_DETAILS : "serviced"
    EXPENSE_CATEGORIES ||--o{ EXPENSE_DETAILS : "classified"
    CARS ||--o| SALE_DETAILS : "sold"
    CUSTOMERS ||--o| SALE_DETAILS : "buyer"
    FINANCIAL_DOCUMENTS ||--o{ INSTALLMENT_SCHEDULES : "schedule"
    INSTALLMENT_SCHEDULES ||--o{ PAYMENT_APPLICATIONS : "targeted-by"
```

**MaintenanceCenters / MaintenanceCenterPhones** — كما كانت.
**MaintenanceDetails** (1:1 مع MaintenanceOrder): `CarId, MaintenanceCenterId, IssueDescription, Treatment ∈ {Capitalize, Expense}` — بعد البيع Expense إلزامي (07 §7).
**ExpenseCategories / ExpenseDetails** (1:1 مع Expense): `CategoryId, Description?`.
**SaleDetails** (1:1 مع Sale): `CarId, CogsSnapshot (19,4), GrossProfitSnapshot (19,4)` — **snapshot تاريخي لا يتحرك** (OD-3)؛ تكاليف ما بعد البيع بـ `CogsAdjustment` منفصل.
**InstallmentSchedules** — أقساط (OD-5): `TargetDocumentId (بيع أو شراء), LineNo, DueDate, OriginalAmount, FunctionalAmount, Notes` — الدفعات تُسنَد للمستند أو للقسط (`PaymentApplications.TargetInstallmentId`)؛ الأرصدة المتبقية مشتقة.

---

## 8. الوحدة 6 — المحاسبة والرقابة

```mermaid
erDiagram
    FINANCIAL_DOCUMENTS ||--o{ JOURNAL_ENTRIES : "posts"
    JOURNAL_ENTRIES ||--o{ JOURNAL_LINES : "balanced"
    CHART_OF_ACCOUNTS ||--o{ JOURNAL_LINES : "account"
    ACCOUNTING_PERIODS ||--o{ FINANCIAL_DOCUMENTS : "stamps"
    FINANCIAL_DOCUMENTS ||--o{ DOCUMENT_ATTACHMENTS : "evidence"
    ACCOUNTING_PERIODS ||--o{ FX_REVALUATION_RUNS : "revalues"
    FX_REVALUATION_RUNS ||--o{ FX_REVALUATION_RATES : "closing-rates"
    FX_REVALUATION_RUNS ||--o{ FX_REVALUATION_LINES : "results"
```

**ChartOfAccounts** — دليل مبسط لكل Tenant (قالب مزروع): أصول/خصوم/حقوق/إيرادات/مصروفات + فروقات عملة محققة/غير محققة. الأبعاد (خزينة/مورد/عميل/سيارة) على الأسطر.
**JournalEntries / JournalLines** — قيود مولَّدة متوازنة لكل ترحيل (`ΣDebit = ΣCredit`)؛ أسطر بأبعاد تحليلية؛ غير قابلة للتعديل.
**AccountingPeriods** — (OD-2/OD-3): `TenantId, PeriodKey (مثل '2026-12'), StartDate, EndDate, Status ∈ {Open, Closed}, ClosedAt, ClosedByUserId, RevaluationDocumentId?` — UNIQUE(TenantId, PeriodKey)؛ الإقفال يقفل الترحيل؛ **لا إقفال مزدوج**؛ `RevaluationDocumentId` يربط قيد إعادة التقييم عند الإقفال.
**DocumentAttachments** — مستند مؤيد (OD-3): `DocumentId, FileUrl, Description, UploadedByUserId, CreatedAt`.
**FxRevaluationRuns** — عملية إعادة تقييم (OD-2/OD-7): `TenantId, AccountingPeriodId, ClosingDate, Status ∈ {Preview, Posted, Reversed}, DocumentId? (قيد Revaluation المرتبط), ReversalOfRunId?, ReplacedByRunId?, CreatedByUserId, PostedAt, Notes` — UNIQUE Posted لكل فترة (منع التكرار).
**FxRevaluationRates** — أسعار الإقفال لكل عملة في العملية: `RunId, CurrencyCode, ClosingRate (19,8)` — UNIQUE(RunId, CurrencyCode).
**FxRevaluationLines** — **سجل النتائج الكامل**: `RunId, ItemType ∈ {Cashbox, Receivable, Payable, Loan, Other}, ItemReferenceId (خزينة/مستند), CurrencyCode, ForeignUnits, BookRate, BookValueFunctional, ClosingRate, RevaluedValueFunctional, DifferenceFunctional, Treatment ∈ {AutoPnL, ExcludedManualReview} [P-1], ExclusionReason?, Memo` — أسطر `ExcludedManualReview` تُحفظ بفروقها كـ memo **دون قيد**.
**IdempotencyKeys** — منع تكرار الطلبات.
**DocumentCounters** — `(TenantId, DocType)` → `NextNumber`.

---

## 9. قواعد العمل المُلزمة (Business Rules)

### 9.1 قواعد التكلفة
- **BR-C1:** `LandedCost` = مجموع مكوّنات غير معكوسة من `{PurchaseBase, AllocatedCost, CapitalizedMaintenance, CapitalizedCommission, CreditNote}` — المصدر الوحيد `VehicleCostComponents`.
- **BR-C2:** لا يُنشأ مكوّن تكلفة إلا من ترحيل مستند؛ الدفعات والصرافة والتوزيعات لا تُنشئ تكلفة مستقلة.
- **BR-C3:** `COGS` عند البيع = snapshot لا يتأثر بعدها.
- **BR-C4:** تكلفة بعد البيع = `CogsAdjustment` — لا تلمس snapshot ولا المخزون.
- **BR-C5:** الصيانة تُرأَّس فقط بـ `Treatment=Capitalize` وقبل البيع.
- **BR-C6 (OD-4):** كل مكوّن تكلفة يُحسب **بسعر المعاملة عند تاريخ الاعتراف** — لا MWA ولا قيمة لوت تدخل التكلفة المحاسبية أبداً.

### 9.2 قواعد الصرف والعملة (OD-1/OD-4)
- **BR-X1:** ربط الصرافة بسيارة/التزام = **تتبع اقتصادي فقط** — لا أثر محاسبي.
- **BR-X2:** قيمة اللوت = ما دُفع فعلاً فقط — **العمولة لا تُضاف للوت**.
- **BR-X3 (OD-4):** تقييم الأرصدة الأجنبية = **MWA موحد** لكل خزينة/عملة (مشتق من سجل اللوتات)؛ المنصرفات تُخصم بقيمة MWA والفرق مع الالتزام المحمَّل = فرق عملة محقق.
- **BR-X4:** التحويل بين عملتين = `ExchangeDeal` وحده.
- **BR-X5:** فروقات العملة (محققة/غير محققة) لا تُحمَّل على تكلفة السيارة أبداً.
- **BR-X6 (OD-1):** فرق السعر المضمن (Effective vs Reference) = **memo فقط** — لا يُقيَّد ولا يدخل التكلفة.
- **BR-X7 (OD-1):** العمولة **مصروف افتراضياً**؛ الترأيس استثناءً فقط للسيارات المرتبطة مباشرة (تخصيص إلزامي + `CapitalizeJustification` + مكوّن `CapitalizedCommission`) — **ولا تُسجَّل مرتين** (لا مصروفاً ومكوّناً معاً، ولا داخل اللوت).
- **BR-X8 (OD-4):** التقريران (المحاسبي ↔ النقدي الفعلي) يُعرضان معاً مع جسر فروقات العملة — ممنوع التضارب؛ أي انحراف = خلل ترحيل.

### 9.3 قواعد التوزيع
- **BR-A1:** توزيع صفري مسموح (`>= 0`).
- **BR-A2:** مجموع التوزيعات = مبلغ المستند بالعملتين عند الترحيل؛ فروقات التقريب بأكبر باقٍ.
- **BR-A3:** تعديل التوزيع بعد الترحيل = `AllocationAdjustment` (دلتا صفراء) — **صفر حركات خزينة**.
- **BR-A4:** التكلفة المتأخرة = مستند جديد بتاريخ اعترافه.

### 9.4 قواعد التصحيح والفترات (OD-2/OD-3)
- **BR-R1:** Posted غير قابل للتعديل/الحذف — عكس/بديل فقط بسبب موثق.
- **BR-R2:** لا يُعكس نفس المستند/المكوّن مرتين.
- **BR-R3:** العكس والبديل في معاملة ذرية واحدة؛ إعادة إسند المدفوعات للبديل.
- **BR-R4:** كل حركة خزينة تنبع من مستند.
- **BR-R5:** IdempotencyKey فريد — إعادة الإرسال بلا أثر جديد.
- **BR-R6 (OD-3):** تعديل ما بعد البيع (`CogsAdjustment`) يتطلب **ستة**: سبب + مرفق مؤيد + صلاحية `CogsAdjust` + حفظ القيم الأصلية + فترة مفتوحة + Audit Trail.
- **BR-P1 (OD-2):** كل ترحيل يُسجل في فترة مفتوحة؛ فترة مغلقة = رفض.
- **BR-P2 (OD-2):** لا إقفال مزدوج لنفس الفترة (قيد فريد + حالة).
- **BR-P3 (OD-2/OD-7):** إعادة التقييم تشمل **كل البنود النقدية (أصول والتزامات) بالعملات الأجنبية**: خزائن + AR + AP مفتوحة (شراء/شحن/جمارك/مصروفات) + قروض/التزامات نقدية — وفق تصنيف IAS 21. **البنود غير النقدية لا تُعاد تقييم**: مخزون السيارات والدفعات المقدمة مقابل سيارات/خدمات. **المثال الإلزامي (SC-50):** التزام شراء سيارة 20,000,000 KRW غير مسدد ← يُعاد تقييم الالتزام نهاية الفترة، وتبقى تكلفة السيارة التاريخية دون تغيير.
- **BR-P4 (OD-7):** كل عملية إعادة تقييم تُوثق بسجل كامل (Run + Rates لكل عملة + Line لكل بند) + معاينة قبل الترحيل + قيود متوازنة + **منع تكرار التقييم للفترة نفسها**؛ التصحيح بعكس/إعادة إصدار وفق قواعد الفترات.
- **BR-P5 (P-1):** فروقات التسوية/إعادة تقييم البنود النقدية تُسجَّل **افتراضياً في أرباح/خسائر فروقات العملة**؛ **محاسبة التحوط (IFRS 9) ورسملة فروقات الاقتراض (IAS 23) خارج الدعم الآلي** — والنظام لا يدّعي تغطية جميع الاستثناءات المحاسبية (القيد مفصح عنه في السياسة والوثائق).
- **BR-P6 (P-1):** حالة معروفة تنطبق عليها المعالجتان الاستثنائيتان **لا تُرحَّل آلياً كحالة عادية** — تُستثنى من الترحيل الآلي (`FxTreatment=ManualReview` على البند أو `ExcludedManualReview` على السطر مع سبب) وتُحال إلى **مراجعة محاسبية ومعالجة يدوية موثقة** (سبب + مستند + مستخدم)؛ الفروقات المستثناة تُحفظ في سجل النتائج كـ memo دون قيد.

### 9.5 قواعد العملاء والأقساط (OD-5)
- **BR-D1:** رصيد العميل المستحق = مجموع بيعه المُرحَّل − مجموع إسندات تحصيلاته — مشتق لا مخزن.
- **BR-D2:** الدفعات تُسنَد للمبيعات أو للأقساط (`TargetInstallmentId`)؛ تواريخ الاستحقاق على المستندات/الأقساط محفوظة كأساس لـ Aging مستقبلاً.

### 9.6 قواعد القروض (P-2 — النطاق الأدنى الموسّع)
- **BR-L1:** القرض يُسجَّل بنوعه: **مستلم (التزام)** أو **ممنوح (أصل)** أو التزام نقدي آخر — مع الطرف/العملة/أصل المبلغ/تاريخ الاعتراف/سعر الصرف/الاستحقاق.
- **BR-L2:** الرصيد المتبقي بالعملة الأجنبية **يُحتسب** من أصل المبلغ والتسديدات المسجلة (لا حقل مخزن مصدري).
- **BR-L3:** التسديدات تمر بمحرك الدفع والخزينة مع تحديد الجزء المخصص لخفض الأصل.
- **BR-L4:** الرصيد المتبقي **بند نقدي يُعاد تقييمه** نهاية الفترة (ItemType=Loan) وفق سياسة P-1، مع حفظ (سعر قبل/بعد، الفرق، الفترة، القيد، المستخدم، المستندات) في سجل النتائج.
- **BR-L5:** الفوائد تُثبت كبنود منفصلة يدوية (لا محرك آلي) وتدخل نطاق إعادة التقييم حسب طبيعتها؛ **النطاق كافٍ لإعادة تقييم أصل القرض المتبقي — وليس نظام تمويل متكاملاً** (بلا جدولة آلية/فوائد آلية/إطفاء آلي).

### 9.7 قواعد العزل
- **BR-T1:** كل جدول مالي يحمل TenantId + فهارس مركبة.
- **BR-T2:** تحويل/إسناد بين معرضين مستحيل.
- **BR-T3:** الترقيم واللوتات فريدة داخل Tenant فقط.

---

## 10. الفهارس والقيود المختارة

| الجدول | الفهرس/القيد | السبب |
|--------|--------------|-------|
| FinancialDocuments | UNIQUE (TenantId, DocType, DocNumber) | الترقيم + منع التكرار |
| FinancialDocuments | UNIQUE (TenantId, IdempotencyKey) WHERE NOT NULL | Idempotency |
| FinancialDocuments | INDEX (TenantId, DocType, Status, DocDate) + (AccountingPeriodId) | قوائم + فترات |
| CashboxEntries | INDEX (TenantId, CashboxId, OccurredAt, SequenceNo)؛ CHECK (Amount > 0) | رصيد تاريخي |
| CurrencyLots | INDEX (TenantId, CashboxId, LotDate) | MWA + تقارير |
| PurchaseLines | INDEX (PurchaseDocumentId), (CarId) | تكلفة/تفصيل |
| PaymentApplications | INDEX (PaymentDocumentId), (TargetDocumentId), (TargetInstallmentId) | أرصدة + أقساط |
| CostAllocations | INDEX (CostDocumentId), (AllocationDocumentId), (CarId) | توزيع + تعديلات |
| VehicleCostComponents | INDEX (CarId, IsReversed, ComponentClass) | LandedCost |
| JournalEntries | UNIQUE (TenantId, EntryNumber); INDEX (DocumentId) | ترحيل 1:1 |
| AccountingPeriods | UNIQUE (TenantId, PeriodKey)؛ CHECK (Status IN (0,1)) | منع الإقفال المزدوج |
| FxRevaluationRuns | UNIQUE Posted لكل (AccountingPeriodId)؛ INDEX (Status) | منع تكرار التقييم |
| FxRevaluationRates | UNIQUE (RunId, CurrencyCode) | سعر إقفال واحد لكل عملة |
| FxRevaluationLines | INDEX (RunId), (ItemReferenceId) | سجل النتائج + التتبع |
| InstallmentSchedules | INDEX (TargetDocumentId, DueDate) | Aging مستقبلي |
| DocumentAttachments | INDEX (DocumentId) | المرفقات المؤيدة |
| SaleDetails | UNIQUE (CarId) | بيع واحد للسيارة |
| SubscriptionInvoices | UNIQUE (TenantId, InvoiceNumber) | كما كانت |
| IdempotencyKeys | UNIQUE (TenantId, Key) | منع التكرار |
| DocumentCounters | PK (TenantId, DocType) | الترقيم |

---

## 11. البيانات المبدئية (Seeding)

| القالب | المحتوى |
|--------|---------|
| Currencies | LYD(3), USD(2), EUR(2), KRW(0), JPY(0), SAR(2), AED(2), CNY(2), TRY(2) |
| CarStatuses | 1..4 (كالسابق) |
| ChartOfAccounts (قالب) | نقد وبنوك، مخزون المركبات، موردون، عملاء، إيرادات، COGS، مصروفات تشغيلية، عمولات صرافة، فروقات عملة محققة/غير محققة، حقوق ملكية |
| Permissions | كالسابق + مالية: `Treasury*, Exchange*, Purchases*, Costs*, AccountingView, CogsAdjust` |
| SubscriptionPlans/Features | كما كانت |
| ExpenseCategories | قالب أولي قابل للتعديل |
| AccountingPeriods | فترة جارية مفتوحة عند إنشاء Tenant |

---

## 12. ملاحظات تنفيذية

1. `FunctionalAmount` يُخزَّن محسوباً (لا عمود محسوب) — التحقق عند الترحيل وفق 07 §10.
2. `MwaBookRate` و`CachedBalance` = cache مشتق قابل لإعادة البناء — **ليسا مصدراً للحقيقة**.
3. الأعمدة المالية في Posted محمية على مستوى EF + اختبارات — لا triggers.
4. Views تقارير: `v_CarCost` (المحاسبي)، `v_CarCashCost` (النقدي الفعلي — من اللوتات/التخصيصات)، `v_FxExposure` (الأرصدة الأجنبية)، `v_CashboxBalances`, `v_SupplierBalances`, `v_CustomerBalances`, `v_FinancialActivity`.
5. علاقات FK بـ `ON DELETE` محافظ (NO ACTION في المالية؛ CASCADE في التفاصيل النقية فقط).
