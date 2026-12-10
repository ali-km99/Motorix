# 02 — تصميم قاعدة البيانات (ERD)

> **القاعدة:** SQL Server — **49 جدولاً** في 6 مجموعات وظيفية.
> **المرجع التنفيذي:** [schema.sql](schema.sql) (DDL كامل) — الاثنان متطابقان؛ أي اختلاف = خطأ يُبلَّغ.
> **القرارات المالية والمبررات:** [07-financial-architecture.md](07-financial-architecture.md).
> **المخططات أدناه بصيغة Mermaid** (تُعرض تلقائياً في GitHub).

---

## 1. مبادئ التصميم

| المبدأ | القرار |
|---------|--------|
| التسمية | جداول PascalCase جمع، أعمدة PascalCase مطابقة لخصائص C# (EF Core) |
| المفتاح الأساسي | `Id` من نوع `bigint` (Identity)، أو PK مركب حيث يلزم (PlanFeatures…) |
| المفتاح الأجنبي | `{Entity}Id` + FK حقيقي في SQL (ليست أسماء نصية) |
| التدقيق | `CreatedAt` (+ `UpdatedAt` حيث يُعدَّل) + `CreatedByUserId`/`PostedByUserId` على المستندات المالية |
| **الحذف** | **ممنوع على السجلات المالية** (تصحيح بعكس/بديل فقط)؛ حذف ناعم `IsDeleted` للسيارات/المصروفات غير المرحَّلة؛ CRUD عادي للبيانات المرجعية |
| **الأموال** | `decimal(19,4)` للمبالغ، `decimal(19,8)` للأسعار، `decimal(9,6)` للنسب — **لا float/double أبداً**، **لا عملة ضمنية**: كل مبلغ يرافقه `CurrencyCode` + `RecognitionRate` حيث يلزم |
| الدقة | محسوبة في C# بـ `decimal` + `AwayFromZero`؛ لا أعمدة محسوبة ضربية في SQL (تفصيل: 07 §10) |
| التواريخ | `datetime2` بتوقيت UTC؛ العرض محلياً |
| **العزل** | `TenantId NOT NULL` في كل جدول معرض/مال + فهرس مركب `(TenantId, …)` + Global Query Filter — ولا يُقبل TenantId من العميل |
| **دورة المستندات** | `Status ∈ {Draft, Posted, Reversed, Replaced}` + `ReversalOfId`/`ReplacedById` + `CorrectionReason` + `IdempotencyKey` |
| **مصادر الحقيقة** | نقد ← `CashboxEntries`؛ تكلفة سيارة ← `VehicleCostComponents`؛ التزامات ← مستندات − إسندات؛ محاسبة ← `JournalLines` (مولَّد) — لا نسخ متعارضة (07 §9.2) |
| الميزات | فصل صارم: `Features` (سيارة) ≠ `SubscriptionFeatures` (اشتراك) |
| العقود المالية | `FinancialDocuments` رأس موحد لكل المستندات المالية (شراء/تكلفة/صيانة/مصروف/بيع/صرف/دفع/تحويل…) + جداول تفصيل — بديل «جدول لكل نوع» مدروس ومرفوض (07 §6) |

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

    CASHBOXES ||--o{ CASHBOX_ENTRIES : "ledger"
    CURRENCY_LOTS ||--o{ CASHBOX_LOT_MOVEMENTS : "moves"
    CASHBOX_ENTRIES ||--o{ CASHBOX_LOT_MOVEMENTS : "consumes"

    FINANCIAL_DOCUMENTS ||--o| PURCHASE_LINES : "detail"
    FINANCIAL_DOCUMENTS ||--o| MAINTENANCE_DETAILS : "detail"
    FINANCIAL_DOCUMENTS ||--o| EXPENSE_DETAILS : "detail"
    FINANCIAL_DOCUMENTS ||--o| SALE_DETAILS : "detail"
    FINANCIAL_DOCUMENTS ||--o| EXCHANGE_DEAL_DETAILS : "detail"
    FINANCIAL_DOCUMENTS ||--o{ COST_ALLOCATIONS : "allocates"
    FINANCIAL_DOCUMENTS ||--o{ PAYMENT_APPLICATIONS : "applies"
    FINANCIAL_DOCUMENTS ||--o{ VEHICLE_COST_COMPONENTS : "creates"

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
| الخزائن والصرافة | Currencies, FxRates, Cashboxes, CashboxEntries, CurrencyLots, CashboxLotMovements, ExchangeDealDetails, ExchangeDealAllocations | §5 |
| المستندات والتكاليف | FinancialDocuments, Suppliers, PurchaseLines, PaymentApplications, CostAllocations, VehicleCostComponents | §6 |
| التشغيل المالي | MaintenanceCenters, MaintenanceCenterPhones, MaintenanceDetails, ExpenseCategories, ExpenseDetails, SaleDetails | §7 |
| المحاسبة والرقابة | ChartOfAccounts, JournalEntries, JournalLines, IdempotencyKeys, DocumentCounters | §8 |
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

**Tenants** — المعارض (مستأجرون). أعمدة إضافية عن القديم: `FunctionalCurrencyCode` (nvarchar(3) FK → Currencies، افتراضي 'LYD') + `Status` + بيانات السوق العام.
**Users** — `TenantId` (NULL = مستخدم سوق/منصة)، `Role ∈ {Owner, Staff, MarketplaceUser, PlatformAdmin}`، توكنات، تحقق.
**Permissions / UserPermissions** — مخطط صلاحيات (يشمل صلاحيات مالية: `TreasuryView/TreasuryManage`, `ExchangeCreate`, `PurchasesManage`, `CostsManage`, `AccountingView`, …).
**VerificationCodes** — OTP بريد/هاتف.

> التفاصيل كما في النسخة السابقة دون تغيير عدا أعمدة العملة والصلاحيات المالية.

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

**Cars** — بيانات المركبة والتسويق. **تغييران جوهريان:**
1. **إزالة `CostPrice` و`ShippingCost`** — التكلفة تأتي حصراً من `VehicleCostComponents` (07 §8).
2. إضافة `ListingCurrencyCode` + `SellingPrice` بعملة قابلة للتحديد (سعر الطلب — ليس حقيقة مالية).
الأعمدة التسويقية/الفنية كما كانت (Brand, Model, Year, Colors, VIN, Seats, Transmission, FuelType, Specs, Mileage, Condition, الأعلام، ListingStatus, Slug, ViewsCount…) + `IsDeleted/DeletedAt`.
**CarStatuses** — مرجع مزروع (1..4).
**CarImages / Features / CarFeatureAssignments** — كما كانت.
**Customers** — كما كانت (مع قيود الهاتف الليبي B6).

---

## 5. الوحدة 3 — الخزائن والصرافة (Treasury)

```mermaid
erDiagram
    CURRENCIES ||--o{ CASHBOXES : "denominates"
    CURRENCIES ||--o{ FX_RATES : "quoted"
    CASHBOXES ||--o{ CASHBOX_ENTRIES : "ledger"
    CASHBOXES ||--o{ CURRENCY_LOTS : "holds"
    CURRENCY_LOTS ||--o{ CASHBOX_LOT_MOVEMENTS : "in-out"
    CASHBOX_ENTRIES ||--o{ CASHBOX_LOT_MOVEMENTS : "records"
    FINANCIAL_DOCUMENTS ||--o{ CASHBOX_ENTRIES : "generates"
    FINANCIAL_DOCUMENTS ||--o{ CURRENCY_LOTS : "creates"
    FINANCIAL_DOCUMENTS ||--o| EXCHANGE_DEAL_DETAILS : "is-exchange"
    FINANCIAL_DOCUMENTS ||--o{ EXCHANGE_DEAL_ALLOCATIONS : "allocated"
    CARS ||--o{ EXCHANGE_DEAL_ALLOCATIONS : "funded-for"
```

**Currencies** (Code PK, Name, MinorUnits, IsActive) — LYD=3, USD=2, EUR=2, KRW=0, JPY=0, SAR=2, AED=2…
**FxRates** — سعر مرجعي (CurrencyCode, RateDate, Rate, Source) — للمقارنة والتقارير.
**Cashboxes** — `TenantId, Name, CurrencyCode (لا يتغير), Type ∈ {Cash, Bank}, IsActive, [CachedBalance — cache فقط]`.
**CashboxEntries** — **دفتر غير قابل للتعديل**: `CashboxId, DocumentId (FK إجباري — لا حركة بلا مستند), Direction ∈ {In, Out}, Amount (>0), CounterEntryId (ذاتي — للتحويلات), OccurredAt, SequenceNo`. رصيد تاريخ = SUM بشرط التاريخ (07 §2).
**CurrencyLots** — لوتات العملة الواردة: `CashboxId, CurrencyCode, SourceDocumentId, UnitsReceived, UnitsRemaining, BookRate (19,8), BookValueTotal`. قيمة اللوت = التكلفة الحقيقية (07 §3.3).
**CashboxLotMovements** — استهلاك/نقل اللوتات عند كل حركة: `EntryId, LotId, UnitsIn, UnitsOut, BookRate, BookValueIn, BookValueOut` — **سلسلة التتبع «من أين جاء وإلى أين ذهب»**.
**ExchangeDealDetails** (1:1 مع مستند ExchangeDeal): `PaidCashboxId, ReceivedCashboxId, EffectiveRate (19,8), ReferenceRate?, CommissionAmount, CommissionCurrencyCode, CommissionTreatment ∈ {Expense, CapitalizeIntoLot}, CommissionPaymentMethod ∈ {IncludedInPaidAmount, SeparatePayment, DeductedFromReceived}, CounterpartyName, CounterpartyContact?`.
**ExchangeDealAllocations** — تتبع التخصيص (لا أثر تكلفة): `TargetType ∈ {Car, Liability}, TargetCarId?, TargetDocumentId?, AllocatedReceivedUnits, Notes`.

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

> ملاحظة: علاقتا `ReversalOfId`/`ReplacedById` ذاتيتان على `FinancialDocuments` (العكس/البديل) — موثقتان في النص و`schema.sql`.

**FinancialDocuments** — **رأس موحد لكل مستند مالي** (عمود `DocType`):
`PurchaseInvoice=1, CostDocument=2, MaintenanceOrder=3, Expense=4, Sale=5, ExchangeDeal=6, Payment=7, Transfer=8, OpeningBalance=9, AllocationAdjustment=10, CogsAdjustment=11, ManualJournal=12, Revaluation=13`
الأعمدة: `TenantId, DocType, DocNumber (فريد لكل Tenant+Type), DocDate, Status, CurrencyCode, OriginalAmount, RecognitionRate (19,8), FunctionalAmount, SupplierId?, CustomerId?, ReversalOfId?, ReplacedById?, CorrectionReason?, IdempotencyKey? (فريد), Notes, CreatedByUserId, PostedByUserId, PostedAt, rowversion`.
**Suppliers** — موردون (سيارات/شحن/جمارك/صيانة/أخرى): `TenantId, Name, Country?, DefaultCurrencyCode, Contact*, Notes, IsActive`.
**PurchaseLines** — سطر شراء لكل سيارة: `PurchaseDocumentId, CarId, Description?, OriginalAmount, RecognitionRate, FunctionalAmount`.
**PaymentApplications** — إسناد دفعة لالتزام (أو تحصيل لبيع): `PaymentDocumentId, TargetDocumentId, AppliedOriginal, AppliedFunctional` — **السداد الجزئي والمتعدد الفواتير هنا**؛ رصيد المورد مشتق.
**CostAllocations** — توزيع مستند تكلفة على السيارات: `CostDocumentId, AllocationDocumentId (المستند الذي رحّل هذا السطر: المستند الأصلي أو Adjustment), CarId, OriginalAmount (سالب مسموح في التعديلات), FunctionalAmount, Method ∈ {Manual, Equal, ByPurchaseValue, ByCount, ByWeight, ByVolume, ByRatio}, RatioValue?, ReversalOfId?, Notes`. قيد: المجموع لكل CostDocumentId (غير المعكوس) = مبلغ المستند بالعملتين (07 §5.3).
**VehicleCostComponents** — **دفتر تكلفة السيارة (مصدر الحقيقة)**: `CarId, ComponentClass ∈ {PurchaseBase, AllocatedCost, CapitalizedMaintenance, CapitalizedCommission, CreditNote, PostSaleAdjustment, ManualAdjustment}, SourceDocumentId, CurrencyCode, OriginalAmount, RecognitionRate, FunctionalAmount, RecognizedAt, IsPostSale, ReversalOfComponentId?, IsReversed`.
`LandedCost = Σ FunctionalAmount (غير المعكوسة، ما عدا PostSaleAdjustment)`.

---

## 7. الوحدة 5 — التشغيل المالي (صيانة/مصروفات/مبيعات)

```mermaid
erDiagram
    MAINTENANCE_CENTERS ||--o{ MAINTENANCE_CENTER_PHONES : "has"
    MAINTENANCE_CENTERS ||--o{ MAINTENANCE_DETAILS : "performs"
    CARS ||--o{ MAINTENANCE_DETAILS : "serviced"
    EXPENSE_CATEGORIES ||--o{ EXPENSE_DETAILS : "classified"
    CARS ||--o| SALE_DETAILS : "sold"
    CUSTOMERS ||--o| SALE_DETAILS : "buyer"
```

**MaintenanceCenters / MaintenanceCenterPhones** — كما كانت.
**MaintenanceDetails** (1:1 مع MaintenanceOrder): `CarId, MaintenanceCenterId, IssueDescription, Treatment ∈ {Capitalize, Expense}` — الرسملة بقرار صريح؛ بعد البيع Expense إلزامي (07 §7).
**ExpenseCategories / ExpenseDetails** (1:1 مع Expense): `CategoryId, Description?` — المصروف التشغيلي (يمر بمحرك المستندات والدفع).
**SaleDetails** (1:1 مع Sale): `CarId, CogsSnapshot (19,4), GrossProfitSnapshot (19,4)` — **snapshot تاريخي لا يتحرك**؛ تكاليف ما بعد البيع تظهر بمستند `CogsAdjustment` منفصل.

---

## 8. الوحدة 6 — المحاسبة والرقابة

```mermaid
erDiagram
    FINANCIAL_DOCUMENTS ||--o{ JOURNAL_ENTRIES : "posts"
    JOURNAL_ENTRIES ||--o{ JOURNAL_LINES : "balanced"
    CHART_OF_ACCOUNTS ||--o{ JOURNAL_LINES : "account"
```

**ChartOfAccounts** — دليل مبسط لكل Tenant (يُزرع من قالب): `Code, Name, AccountType ∈ {Asset, Liability, Equity, Revenue, Expense}, NormalSide ∈ {Dr, Cr}, IsSystem, IsActive`. الأبعاد (خزينة/مورد/عميل/سيارة) على الأسطر — لا حساب لكل كيان (07 §9.1).
**JournalEntries** — قيد لكل ترحيل: `EntryNumber (فريد), EntryDate, DocumentId (FK), Description, IsReversal, ReversalOfEntryId?`.
**JournalLines** — `EntryId, LineNo, AccountId, Debit (≥0), Credit (≥0) [أحدهما صفر], CurrencyCode, OriginalAmount, Memo, CashboxId?, SupplierId?, CustomerId?, CarId?`. توازن إجباري لكل قيد عند الترحيل.
**IdempotencyKeys** — `TenantId, Key (فريد مع TenantId), Endpoint, RequestHash, DocumentId?, ResponseSnapshot?, ExpiresAt` — منع تكرار الطلبات (07 §6).
**DocumentCounters** — `(TenantId, DocType)` → `NextNumber` — ترقيم مستندات آمن متزامن.

---

## 9. قواعد العمل المُلزمة (Business Rules)

### 9.1 قواعد التكلفة
- **BR-C1:** تكلفة السيارة (`LandedCost`) = مجموع مكوّنات غير معكوسة من `{PurchaseBase, AllocatedCost, CapitalizedMaintenance, CapitalizedCommission, CreditNote}` — المصدر الوحيد `VehicleCostComponents`.
- **BR-C2:** لا يُنشأ مكوّن تكلفة إلا من ترحيل مستند مالي واحد المصدر؛ الدفعات والصرافة والتوزيعات لا تُنشئ تكلفة مستقلة.
- **BR-C3:** `COGS` عند البيع = snapshot للـ LandedCost لحظة الترحيل (لا يتأثر بعدها).
- **BR-C4:** تكلفة بعد البيع = `CogsAdjustment` (Dr COGS / Cr AP أو النقد) — لا تلمس snapshot ولا المخزون.
- **BR-C5:** الصيانة تُرأَّس فقط بـ `Treatment=Capitalize` وقبل البيع؛ وإلا مصروف تشغيلي.

### 9.2 قواعد الصرف
- **BR-X1:** ربط عملية الصرافة بسيارة/التزام = **تتبع فقط** — لا يضيف أي قيمة لتلك السيارة (منع الازدواج).
- **BR-X2:** قيمة اللوت الدفترية = المدفوع بقيمته الدفترية + عمولة مُرأَّسة (إن وُجدت).
- **BR-X3:** الاستهلاك: تخصيص صريحي عند وجوده، وإلا FIFO — والكل مسجَّل في `CashboxLotMovements`.
- **BR-X4:** التحويل بين عملتين لا يكون تحويلاً — يكون `ExchangeDeal` وحده.
- **BR-X5:** فرق العملة (محقق/غير محقق) لا يُحمَّل على تكلفة السيارة أبداً.

### 9.3 قواعد التوزيع
- **BR-A1:** توزيع صفري مسموح (`>= 0`).
- **BR-A2:** مجموع التوزيعات = مبلغ المستند بالعملتين — يُتحقق عند الترحيل؛ فروقات التقريب بأكبر باقٍ على صف ثابت الترتيب.
- **BR-A3:** تعديل التوزيع بعد الترحيل = `AllocationAdjustment` (مجموع دلالاته صفر) — **صفر حركات خزينة**.
- **BR-A4:** التكلفة المتأخرة = مستند جديد بتاريخ اعترافه — لا يعيد تسجيل التكاليف السابقة.

### 9.4 قواعد التصحيح
- **BR-R1:** المستند Posted غير قابل للتعديل/الحذف — عكس/بديل فقط، بسبب موثق.
- **BR-R2:** لا يُعكس نفس المستند/المكوّن مرتين (فحص سلسلة العكس).
- **BR-R3:** العكس والبديل في معاملة ذرية واحدة؛ إعادة إسند المدفوعات الإلزامية للبديل.
- **BR-R4:** كل حركة خزينة تنبع من مستند — لا استثناء.
- **BR-R5:** IdempotencyKey فريد — إعادة الإرسال لا تُنشئ أثراً جديداً.

### 9.5 قواعد العزل
- **BR-T1:** كل جدول مالي يحمل TenantId + فهارس مركبة؛ استعلامات مفلترة دائماً.
- **BR-T2:** تحويل/إسناد بين معرضين مستحيل (تحقق على TenantId في الطرفين).
- **BR-T3:** أرقام المستندات والخزائن واللوتات فريدة داخل Tenant فقط.

---

## 10. الفهارس والقيود المختارة

| الجدول | الفهرس/القيد | السبب |
|--------|--------------|-------|
| FinancialDocuments | UNIQUE (TenantId, DocType, DocNumber) | الترقيم + منع التكرار |
| FinancialDocuments | UNIQUE (TenantId, IdempotencyKey) WHERE NOT NULL | Idempotency |
| FinancialDocuments | INDEX (TenantId, DocType, Status, DocDate) | قوائم المستندات |
| CashboxEntries | INDEX (TenantId, CashboxId, OccurredAt, SequenceNo) | رصيد تاريخي |
| CashboxEntries | CHECK (Amount > 0) + Direction | صحة الحركة |
| CashboxLotMovements | INDEX (LotId), (EntryId) | تتبع الاستهلاك |
| CurrencyLots | INDEX (TenantId, CashboxId, CurrencyCode, UnitsRemaining) | FIFO |
| PurchaseLines | INDEX (PurchaseDocumentId), (CarId) | تكلفة السيارة/تفصيل الفاتورة |
| PaymentApplications | INDEX (PaymentDocumentId), (TargetDocumentId) | أرصدة الموردين |
| CostAllocations | INDEX (CostDocumentId), (AllocationDocumentId), (CarId) | توزيع + تعديلات |
| VehicleCostComponents | INDEX (CarId, IsReversed, ComponentClass) | LandedCost |
| JournalEntries | UNIQUE (TenantId, EntryNumber); INDEX (DocumentId) | ترحيل 1:1 |
| JournalLines | INDEX (EntryId), (AccountId), (CarId) | تقارير |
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
| ChartOfAccounts (قالب) | نقد وبنوك، مخزون المركبات، موردون، عملاء، إيرادات المبيعات، تكلفة البضاعة المباعة، مصروفات تشغيلية (بتصنيفات)، عمولات صرافة، فروقات عملة محققة/غير محققة، حقوق ملكية — رصيد افتتاحي |
| Permissions | كالسابق + صلاحيات مالية (Treasury*, Exchange*, Purchases*, Costs*, Accounting*) |
| SubscriptionPlans/Features | كما كانت (Basic/Pro/Business + الميزات) |
| ExpenseCategories | قالب أولي قابل للتعديل لكل معرض |

---

## 12. ملاحظات تنفيذية

1. `FunctionalAmount` يُخزَّن محسوباً (لا عمود محسوب) — التحقق من التطابق عند الترحيل (`|Original×Rate − Functional| ≤ tolerance`) وفق 07 §10.
2. `CachedBalance` (إن استُخدم) يُحدَّث في نفس معاملة الإدخال + إجراء إعادة بناء إداري — **ليس مصدراً للحقيقة**.
3. الأعمدة المالية في المستندات Posted محمية على مستوى EF (لا Update) + اختبارات — لا triggers.
4. Views تقارير مقترحة (غير جداول): `v_CarCost`, `v_SupplierBalances`, `v_CashboxBalances`, `v_FinancialActivity` (بديل Transactions القديم).
5. جميع علاقات FK مع `ON DELETE` محافظ (NO ACTION في المالية؛ CASCADE فقط في جداول تفصيل نقية مثل الصور/الهواتف).
