# 02 — تصميم قاعدة البيانات (ERD)

> **القاعدة:** SQL Server — **32 جدولاً** في 4 وحدات.
> **المرجع التنفيذي:** [schema.sql](schema.sql) (DDL كامل) + كيانات EF Core في الكود.
> **المخططات أدناه بصيغة Mermaid** (تُعرض تلقائياً في GitHub).

---

## 1. مبادئ التصميم

| المبدأ | القرار |
|---------|--------|
| التسمية | جداول PascalCase جمع (مثل `Cars`)، أعمدة PascalCase مطابقة لخصائص C# (مثل `TenantId`) — تقليل الاحتكاك مع EF Core |
| المفتاح الأساسي | `Id` من نوع `bigint` (Identity) في كل جدول |
| المفتاح الأجنبي | `{Entity}Id` (مثل `CarId`, `TenantId`) |
| التدقيق | `CreatedAt` + `UpdatedAt` في كل جدول؛ `CreatedByUserId` حيث يلزم |
| الحذف الناعم | `IsDeleted` + `DeletedAt` للسيارات والمصروفات فقط (باقي الكيانات حذف فعلي أو ممنوع) |
| الأموال | `decimal(18,2)` — لا `float` أبداً؛ العملة ضمنية LYD (لا حقل عملة في كيانات المعرض) |
| التواريخ | `datetime2` بتوقيت UTC؛ العرض محلياً في الفرونت |
| العزل | كل جدول معرض يحمل `TenantId` + فهرس مركب `(TenantId, …)` + Global Query Filter |
| الحالات | Enums رقمية في DB (تُسلسل كأرقام) + ثوابت نصية للحالات التشغيلية (انظر §5) |
| الميزات | فصل تسمية صارم: `Features` (ميزات السيارة) ≠ `SubscriptionFeatures` (ميزات الاشتراك) — إصلاح ازدواج النسخة القديمة |

---

## 2. المخطط الشامل (Overview)

```mermaid
erDiagram
    TENANTS ||--o{ USERS : "owns"
    TENANTS ||--o{ CARS : "has"
    TENANTS ||--o{ CUSTOMERS : "has"
    TENANTS ||--o{ MAINTENANCE_CENTERS : "has"
    TENANTS ||--o{ EXPENSE_CATEGORIES : "has"
    TENANTS ||--o{ TRANSACTIONS : "has"
    TENANTS ||--o{ TENANT_SUBSCRIPTIONS : "has"
    TENANTS ||--o{ INVOICES : "has"
    TENANTS ||--o{ DEALER_REVIEWS : "receives"
    TENANTS ||--o{ DEALER_VERIFICATIONS : "has"

    USERS ||--o{ USER_PERMISSIONS : "granted"
    PERMISSIONS ||--o{ USER_PERMISSIONS : "granted"
    USERS ||--o{ VERIFICATION_CODES : "receives"
    USERS ||--o{ SALES : "creates"
    USERS ||--o{ DEALER_REVIEWS : "writes"

    CARS ||--o{ CAR_IMAGES : "has"
    CARS ||--o{ CAR_FEATURE_ASSIGNMENTS : "has"
    FEATURES ||--o{ CAR_FEATURE_ASSIGNMENTS : "assigned"
    CARS ||--o{ MAINTENANCES : "has"
    CARS ||--o{ PUBLIC_SHARES : "has"
    CARS ||--o{ LISTING_REPORTS : "reported"
    CARS ||--o| SALES : "sold-as"
    CAR_STATUSES ||--o{ CARS : "status"

    CUSTOMERS ||--o{ SALES : "buys"

    MAINTENANCE_CENTERS ||--o{ MAINTENANCE_CENTER_PHONES : "has"
    MAINTENANCE_CENTERS ||--o{ MAINTENANCES : "performs"
    MAINTENANCES ||--o{ MAINTENANCE_PAYMENTS : "paid-by"

    EXPENSE_CATEGORIES ||--o{ EXPENSES : "categorizes"

    PUBLIC_SHARES ||--o{ SHARE_VIEWS : "viewed"

    DEALER_VERIFICATIONS ||--o{ VERIFICATION_DOCUMENTS : "has"

    SUBSCRIPTION_PLANS ||--o{ PLAN_FEATURES : "includes"
    SUBSCRIPTION_FEATURES ||--o{ PLAN_FEATURES : "defines"
    SUBSCRIPTION_PLANS ||--o{ TENANT_SUBSCRIPTIONS : "subscribed"
    SUBSCRIPTION_PLANS ||--o{ INVOICES : "billed"

    INVOICES ||--o{ PAYMENTS : "paid-by"

    CARS ||--o{ MARKETPLACE_EVENTS : "tracked"
    TENANTS ||--o{ MARKETPLACE_EVENTS : "tracked"
```

---

## 3. الوحدة 1 — الهوية والعزل (Identity & Tenancy)

```mermaid
erDiagram
    TENANTS {
        bigint Id PK
        string Name
        string Slug UK
        bool IsActive
        int Status "Pending|Active|Suspended|Rejected"
        int VerificationStatus "NotSubmitted|Pending|Verified|Rejected|Suspended"
        string City
        string Address
        string Phone
        string Email
        string LogoUrl
        string CoverUrl
        string Description
        string WorkingHours
        string SocialLinksJson
        decimal Latitude
        decimal Longitude
        decimal AverageRating
        int ReviewCount
        datetime2 CreatedAt
        datetime2 UpdatedAt
    }
    USERS {
        bigint Id PK
        bigint TenantId FK "null=منصة/سوق"
        string Username
        string Email
        string PasswordHash
        string Role "Owner|Staff|MarketplaceUser|PlatformAdmin"
        bool IsActive
        string RefreshToken
        datetime2 RefreshTokenExpiry
        bool EmailVerified
        bool PhoneVerified
        datetime2 CreatedAt
        datetime2 UpdatedAt
    }
    PERMISSIONS {
        bigint Id PK
        string Code UK
        string Name
        string Category
    }
    USER_PERMISSIONS {
        bigint UserId PK_FK
        bigint PermissionId PK_FK
    }
    VERIFICATION_CODES {
        bigint Id PK
        bigint UserId FK
        string Target "email|phone"
        string Code "6 digits"
        int Type "0=Email,1=Phone"
        datetime2 ExpiresAt
        int Attempts
        bool IsUsed
        datetime2 CreatedAt
    }
    TENANTS ||--o{ USERS : "owns"
    USERS ||--o{ USER_PERMISSIONS : "granted"
    PERMISSIONS ||--o{ USER_PERMISSIONS : "granted"
    USERS ||--o{ VERIFICATION_CODES : "receives"
```

**ملاحظات:**
- جدول `Users` موحد للأنواع الثلاثة (معرض/سوق/منصة) مع `TenantId` nullable — يبسّط المصادقة بدل نظامين منفصلين.
- قيد تحقق: مستخدمو المعرض (`Role=Owner|Staff`) يجب أن يكون `TenantId NOT NULL`؛ الباقون `NULL`.
- `RefreshToken` واحد لكل مستخدم (تدوير عند كل تحديث — جهاز واحد نشط).

---

## 4. الوحدة 2 — إدارة المعرض (Dealer)

```mermaid
erDiagram
    CAR_STATUSES {
        bigint Id PK "seed 1..4"
        string Name "Ready|Maintenance|Shipping|Sold"
    }
    CARS {
        bigint Id PK
        bigint TenantId FK
        bigint StatusId FK
        string Brand
        string Model
        int Year
        string ExteriorColor
        string InteriorColor
        decimal CostPrice
        decimal ShippingCost
        decimal SellingPrice
        string VinNumber
        int NumberOfSeats
        string Transmission "Automatic|Manual|CVT"
        string FuelType "Petrol|Diesel|Hybrid|Electric"
        string Specs "Korean|USA|Gulf|European|Japanese"
        decimal EngineSize
        string BodyType
        string BodyCondition
        decimal Mileage
        string MileageUnit "KM|MI"
        string Condition "New|Used|Like New"
        bool HasLicense
        bool HasInsurance
        bool HasCustomsClearance
        string PaymentMethod "Cash|Installment|Both"
        int ListingStatus "0=Draft,1=Published,2=Paused,3=Sold,4=Archived"
        string Slug UK
        datetime2 PublishedAt
        int MarketplaceViewsCount
        string Notes
        bool IsDeleted
        datetime2 DeletedAt
        datetime2 CreatedAt
        datetime2 UpdatedAt
    }
    CAR_IMAGES {
        bigint Id PK
        bigint CarId FK
        string ImageUrl
        bool IsPrimary
        int SortOrder
        datetime2 CreatedAt
    }
    FEATURES {
        bigint Id PK
        bigint TenantId FK
        string Name
        string Category "Technology|Interior|Exterior"
    }
    CAR_FEATURE_ASSIGNMENTS {
        bigint CarId PK_FK
        bigint FeatureId PK_FK
    }
    CUSTOMERS {
        bigint Id PK
        bigint TenantId FK
        string Name
        string Phone
        string Notes
        datetime2 CreatedAt
        datetime2 UpdatedAt
    }
    SALES {
        bigint Id PK
        bigint TenantId FK
        bigint CarId FK_UK
        bigint CustomerId FK
        bigint CreatedByUserId FK
        decimal SoldPrice
        decimal Profit
        datetime2 SoldDate
        string Notes
        datetime2 CreatedAt
    }
    MAINTENANCE_CENTERS {
        bigint Id PK
        bigint TenantId FK
        string Name
        string Notes
        datetime2 CreatedAt
        datetime2 UpdatedAt
    }
    MAINTENANCE_CENTER_PHONES {
        bigint Id PK
        bigint CenterId FK
        string Label
        string PhoneNumber
    }
    MAINTENANCES {
        bigint Id PK
        bigint TenantId FK
        bigint CarId FK
        bigint MaintenanceCenterId FK
        string IssueDescription
        decimal RepairCost
        decimal TotalPaid
        decimal RemainingAmount
        string PaymentStatus "Unpaid|PartiallyPaid|Paid"
        datetime2 CreatedAt
        datetime2 UpdatedAt
    }
    MAINTENANCE_PAYMENTS {
        bigint Id PK
        bigint MaintenanceId FK
        decimal Amount
        datetime2 PaymentDate
        string Notes
        datetime2 CreatedAt
    }
    TRANSACTIONS {
        bigint Id PK
        bigint TenantId FK
        string Type "Income|Expense"
        decimal Amount
        string RelatedEntity "Car|Sale|Maintenance|Expense"
        bigint RelatedId
        string Description
        datetime2 Date
        datetime2 CreatedAt
    }
    EXPENSE_CATEGORIES {
        bigint Id PK
        bigint TenantId FK
        string Name
    }
    EXPENSES {
        bigint Id PK
        bigint TenantId FK
        bigint CategoryId FK
        decimal Amount
        string Description
        datetime2 Date
        bool IsDeleted
        datetime2 DeletedAt
        datetime2 CreatedAt
        datetime2 UpdatedAt
    }
    PUBLIC_SHARES {
        bigint Id PK
        bigint TenantId FK
        bigint CarId FK
        string Token UK
        string ContactAddress
        string ContactsJson
        datetime2 ExpiresAt
        bool IsActive
        int ViewsCount
        datetime2 CreatedAt
    }
    SHARE_VIEWS {
        bigint Id PK
        bigint ShareId FK
        string IpAddress
        string UserAgent
        datetime2 ViewedAt
    }
    DEALER_VERIFICATIONS {
        bigint Id PK
        bigint TenantId FK
        int Status "0..4"
        string Notes
        bigint ReviewedByUserId FK
        datetime2 ReviewedAt
        string RejectionReason
        datetime2 SubmittedAt
    }
    VERIFICATION_DOCUMENTS {
        bigint Id PK
        bigint VerificationId FK
        string DocumentType
        string FileUrl
    }
    CAR_STATUSES ||--o{ CARS : "status"
    CARS ||--o{ CAR_IMAGES : "has"
    CARS ||--o{ CAR_FEATURE_ASSIGNMENTS : "has"
    FEATURES ||--o{ CAR_FEATURE_ASSIGNMENTS : "assigned"
    CARS ||--o{ MAINTENANCES : "has"
    CARS ||--o{ PUBLIC_SHARES : "has"
    CARS ||--o| SALES : "sold-as"
    CUSTOMERS ||--o{ SALES : "buys"
    MAINTENANCE_CENTERS ||--o{ MAINTENANCE_CENTER_PHONES : "has"
    MAINTENANCE_CENTERS ||--o{ MAINTENANCES : "performs"
    MAINTENANCES ||--o{ MAINTENANCE_PAYMENTS : "paid-by"
    EXPENSE_CATEGORIES ||--o{ EXPENSES : "categorizes"
    PUBLIC_SHARES ||--o{ SHARE_VIEWS : "viewed"
    DEALER_VERIFICATIONS ||--o{ VERIFICATION_DOCUMENTS : "has"
```

**ملاحظات:**
- `Cars.Slug` فريد عالمياً (لروابط السوق)؛ `Cars.VinNumber` فريد داخل المستأجر.
- `Sales.CarId` فريد (سيارة واحدة تُباع مرة واحدة) — المبيعات غير قابلة للتعديل/الحذف.
- `Maintenances.TotalPaid/RemainingAmount/PaymentStatus` مشتقة (تُحسب من المدفوعات) وتُخزَّن للقراءة السريعة.
- `Transactions` سجل دفتر (Ledger) يُكتب من أحداث النطاق (شراء سيارة/بيع/صيانة/مصروف) — `RelatedEntity+RelatedId` متعددة الأشكال (بدون FK فيزيائي) موثقة في §6.
- `PublicShares.Token` فريد عالمياً (روابط `/public/cars/{token}`).

---

## 5. الوحدة 3 — السوق والثقة (Marketplace & Trust)

```mermaid
erDiagram
    DEALER_REVIEWS {
        bigint Id PK
        bigint TenantId FK
        bigint MarketplaceUserId FK
        int Rating "1..5"
        string Comment
        string DealerReply
        datetime2 DealerRepliedAt
        bool IsApproved
        datetime2 CreatedAt
    }
    LISTING_REPORTS {
        bigint Id PK
        bigint CarId FK
        bigint TenantId FK
        int Reason "0=Fraud,1=FakePrice,2=AlreadySold,3=IncorrectSpecs,4=Offensive"
        string Details
        string ReporterPhone
        string ReporterEmail
        int Status "0=Pending,1=Investigating,2=Resolved,3=Dismissed"
        string ResolutionNotes
        bigint ReviewedByUserId FK
        datetime2 ReviewedAt
        datetime2 CreatedAt
    }
    MARKETPLACE_EVENTS {
        bigint Id PK
        bigint TenantId FK
        bigint CarId FK "nullable"
        int EventType "0=CarView,1=DealerProfileView,2=WhatsApp,3=Phone,4=Share"
        string IpAddress
        string UserAgent
        datetime2 CreatedAt
    }
    DEALER_REVIEWS }o--|| TENANTS : "for"
    DEALER_REVIEWS }o--|| USERS : "by"
    LISTING_REPORTS }o--|| CARS : "against"
    MARKETPLACE_EVENTS }o--|| TENANTS : "for"
    MARKETPLACE_EVENTS }o--o| CARS : "about"
```

**ملاحظات:**
- قيد فريد: `(TenantId, MarketplaceUserId)` في `DealerReviews` — تقييم واحد لكل مشترٍ لكل معرض.
- `ListingReports` تُنشأ مجهولة (Anonymous) ضد سيارات `Published` فقط.
- `MarketplaceEvents` سجل أحداث خام للتحليلات (تُجمَّع في استعلامات، لا تُحسب في جداول منفصلة).

---

## 6. الوحدة 4 — المنصة والفوترة (Platform & Billing)

```mermaid
erDiagram
    SUBSCRIPTION_PLANS {
        bigint Id PK
        string Code UK "Basic|Pro|Business"
        string Name
        bool IsActive
        datetime2 CreatedAt
        datetime2 UpdatedAt
    }
    SUBSCRIPTION_FEATURES {
        bigint Id PK
        string Code UK "MAX_CARS|MAX_USERS|EXPENSES_MODULE|..."
        string Name
        int Type "0=Boolean,1=NumericLimit"
    }
    PLAN_FEATURES {
        bigint PlanId PK_FK
        bigint FeatureId PK_FK
        bool BooleanValue
        int NumericValue "-1=unlimited"
    }
    TENANT_SUBSCRIPTIONS {
        bigint Id PK
        bigint TenantId FK
        bigint PlanId FK
        bool IsActive
        datetime2 StartedAt
        datetime2 EndedAt
    }
    INVOICES {
        bigint Id PK
        string InvoiceNumber UK
        bigint TenantId FK
        bigint PlanId FK
        decimal Amount
        string Currency "LYD"
        int Status "0=Unpaid,1=Paid,2=Cancelled,3=Refunded"
        datetime2 DueDate
        datetime2 PaidAt
        string Notes
        datetime2 CreatedAt
        datetime2 UpdatedAt
    }
    PAYMENTS {
        bigint Id PK
        bigint InvoiceId FK
        int Method "0=Cash,1=BankTransfer,2=Sadad,3=Tadawul,4=TadawulPay,5=Mobimal,6=EdfaLy"
        decimal Amount
        int Status "0=Pending,1=Success,2=Failed"
        string TransactionReference
        string Notes
        bigint RecordedByUserId FK
        datetime2 CreatedAt
    }
    SUBSCRIPTION_PLANS ||--o{ PLAN_FEATURES : "includes"
    SUBSCRIPTION_FEATURES ||--o{ PLAN_FEATURES : "defines"
    SUBSCRIPTION_PLANS ||--o{ TENANT_SUBSCRIPTIONS : "subscribed"
    SUBSCRIPTION_PLANS ||--o{ INVOICES : "billed"
    INVOICES ||--o{ PAYMENTS : "paid-by"
```

**ملاحظات:**
- إزالة الأعمدة المنطقية المكررة من `SubscriptionPlans` (كانت `AllowExpensesModule` إلخ في النسخة القديمة) — كل الحدود في `PlanFeatures` فقط (مصدر واحد للحقيقة).
- قيد: اشتراك نشط واحد لكل مستأجر في أي وقت (`IsActive=true`).
- `InvoiceNumber` تسلسلي فريد (يُولَّد في الخدمة، لا Identity).

---

## 7. قاموس البيانات (Data Dictionary)

### 7.1 الهوية والعزل

| الجدول | الأعمدة الأساسية | قيود وفهارس |
|--------|------------------|--------------|
| `Tenants` | `Id, Name, Slug, IsActive, Status, VerificationStatus, City, Address, Phone, Email, LogoUrl, CoverUrl, Description, WorkingHours, SocialLinksJson, Latitude, Longitude, AverageRating, ReviewCount, CreatedAt, UpdatedAt` | `Slug` UNIQUE؛ فهرس `(IsActive, Status, City)` للسوق |
| `Users` | `Id, TenantId?, Username, Email, PasswordHash, Role, IsActive, RefreshToken, RefreshTokenExpiry, EmailVerified, PhoneVerified, CreatedAt, UpdatedAt` | فريد `(TenantId, Email)` و `(TenantId, Username)`؛ فهرس `RefreshToken` |
| `Permissions` | `Id, Code, Name, Category` | `Code` UNIQUE (Seed ثابت 23 صلاحية) |
| `UserPermissions` | `UserId, PermissionId` | PK مركب؛ FKs مع Cascade |
| `VerificationCodes` | `Id, UserId, Target, Code, Type, ExpiresAt, Attempts, IsUsed, CreatedAt` | فهرس `(Target, Code)`؛ تنظيف دوري للمنتهية |

### 7.2 المعرض

| الجدول | الأعمدة الأساسية | قيود وفهارس |
|--------|------------------|--------------|
| `CarStatuses` | `Id, Name` | Seed: 1 Ready, 2 Maintenance, 3 Shipping, 4 Sold |
| `Cars` | `Id, TenantId, StatusId, Brand, Model, Year, ExteriorColor, InteriorColor, CostPrice, ShippingCost, SellingPrice, VinNumber, NumberOfSeats, Transmission, FuelType, Specs, EngineSize, BodyType, BodyCondition, Mileage, MileageUnit, Condition, HasLicense, HasInsurance, HasCustomsClearance, PaymentMethod, ListingStatus, Slug, PublishedAt, MarketplaceViewsCount, Notes, IsDeleted, DeletedAt, CreatedAt, UpdatedAt` | `Slug` UNIQUE؛ فريد `(TenantId, VinNumber)` حيث NOT NULL؛ فهارس `(TenantId, ListingStatus, CreatedAt)`، `(TenantId, Brand, Model)`، `(ListingStatus, PublishedAt)` للسوق |
| `CarImages` | `Id, CarId, ImageUrl, IsPrimary, SortOrder, CreatedAt` | فهرس `(CarId, SortOrder)`؛ صورة رئيسية واحدة لكل سيارة (قيد منطقي) |
| `Features` | `Id, TenantId, Name, Category` | فريد `(TenantId, Name, Category)` |
| `CarFeatureAssignments` | `CarId, FeatureId` | PK مركب؛ لا حذف لميزة مستخدمة (400) |
| `Customers` | `Id, TenantId, Name, Phone, Notes, CreatedAt, UpdatedAt` | فهرس `(TenantId, Phone)` |
| `Sales` | `Id, TenantId, CarId, CustomerId, CreatedByUserId, SoldPrice, Profit, SoldDate, Notes, CreatedAt` | `CarId` UNIQUE؛ فهرس `(TenantId, SoldDate)` |
| `MaintenanceCenters` | `Id, TenantId, Name, Notes, CreatedAt, UpdatedAt` | فريد `(TenantId, Name)` |
| `MaintenanceCenterPhones` | `Id, CenterId, Label, PhoneNumber` | فهرس `CenterId` |
| `Maintenances` | `Id, TenantId, CarId, MaintenanceCenterId, IssueDescription, RepairCost, TotalPaid, RemainingAmount, PaymentStatus, CreatedAt, UpdatedAt` | فهرس `(TenantId, PaymentStatus)` للديون |
| `MaintenancePayments` | `Id, MaintenanceId, Amount, PaymentDate, Notes, CreatedAt` | فهرس `MaintenanceId` |
| `Transactions` | `Id, TenantId, Type, Amount, RelatedEntity, RelatedId, Description, Date, CreatedAt` | فهرس `(TenantId, Date)`، `(TenantId, Type)`، `(RelatedEntity, RelatedId)` |
| `ExpenseCategories` | `Id, TenantId, Name` | فريد `(TenantId, Name)` |
| `Expenses` | `Id, TenantId, CategoryId, Amount, Description, Date, IsDeleted, DeletedAt, CreatedAt, UpdatedAt` | فهرس `(TenantId, Date)` |
| `PublicShares` | `Id, TenantId, CarId, Token, ContactAddress, ContactsJson, ExpiresAt, IsActive, ViewsCount, CreatedAt` | `Token` UNIQUE؛ فهرس `CarId` |
| `ShareViews` | `Id, ShareId, IpAddress, UserAgent, ViewedAt` | فهرس `(ShareId, ViewedAt)` |
| `DealerVerifications` | `Id, TenantId, Status, Notes, ReviewedByUserId, ReviewedAt, RejectionReason, SubmittedAt` | فهرس `(Status, SubmittedAt)` لقائمة المنصة |
| `VerificationDocuments` | `Id, VerificationId, DocumentType, FileUrl` | فهرس `VerificationId` |

### 7.3 السوق والثقة

| الجدول | الأعمدة الأساسية | قيود وفهارس |
|--------|------------------|--------------|
| `DealerReviews` | `Id, TenantId, MarketplaceUserId, Rating, Comment, DealerReply, DealerRepliedAt, IsApproved, CreatedAt` | فريد `(TenantId, MarketplaceUserId)`؛ فهرس `(TenantId, CreatedAt)` |
| `ListingReports` | `Id, CarId, TenantId, Reason, Details, ReporterPhone, ReporterEmail, Status, ResolutionNotes, ReviewedByUserId, ReviewedAt, CreatedAt` | فهرس `(Status, CreatedAt)` للرقابة |
| `MarketplaceEvents` | `Id, TenantId, CarId?, EventType, IpAddress, UserAgent, CreatedAt` | فهرس `(TenantId, EventType, CreatedAt)`، `(CarId, CreatedAt)` |

### 7.4 المنصة والفوترة

| الجدول | الأعمدة الأساسية | قيود وفهارس |
|--------|------------------|--------------|
| `SubscriptionPlans` | `Id, Code, Name, IsActive, CreatedAt, UpdatedAt` | `Code` UNIQUE |
| `SubscriptionFeatures` | `Id, Code, Name, Type` | `Code` UNIQUE (Seed: `MAX_CARS, MAX_USERS, MARKETPLACE_PUBLISH, PUBLIC_SHARING, EXPENSES_MODULE, MAINTENANCE_REPORTS`) |
| `PlanFeatures` | `PlanId, FeatureId, BooleanValue, NumericValue` | PK مركب |
| `TenantSubscriptions` | `Id, TenantId, PlanId, IsActive, StartedAt, EndedAt` | فهرس `(TenantId, IsActive)`؛ قيد منطقي: اشتراك نشط واحد |
| `Invoices` | `Id, InvoiceNumber, TenantId, PlanId, Amount, Currency, Status, DueDate, PaidAt, Notes, CreatedAt, UpdatedAt` | `InvoiceNumber` UNIQUE؛ فهرس `(TenantId, Status)` |
| `Payments` | `Id, InvoiceId, Method, Amount, Status, TransactionReference, Notes, RecordedByUserId, CreatedAt` | فهرس `InvoiceId` |

---

## 8. البيانات المبدئية (Seeding)

| الكيان | القيم |
|-------|-------|
| `CarStatuses` | 1 Ready · 2 Maintenance · 3 Shipping · 4 Sold |
| `Permissions` | 23 صلاحية ثابتة (Cars/Maintenance/Customers/Sales/Transactions/Users/Dashboard/Expenses) — انظر `guide.md` §5.2 |
| `SubscriptionPlans` | Basic (25 سيارة/3 مستخدمين) · Pro (100/10 + مشاركة + ديون) · Business (غير محدود + مصروفات) |
| `SubscriptionFeatures` | `MAX_CARS, MAX_USERS, MARKETPLACE_PUBLISH, PUBLIC_SHARING, EXPENSES_MODULE, MAINTENANCE_REPORTS` |
| `PlanFeatures` | مصفوفة الخطط × الميزات حسب جدول `README.md` (الاشتراكات) |

---

## 9. ملاحظات تنفيذية

- **الترحيلات:** EF Core Code-First — `schema.sql` مرجع للمراجعة فقط، والترحيلات هي المصدر التنفيذي.
- **الحذف:** `Cars` و `Expenses` حذف ناعم؛ `Maintenances` تُمنع عند وجود مدفوعات؛ `Features` تُمنع عند الاستخدام؛ `Sales` لا تُحذف أبداً.
- **المعاملات الذرية:** إنشاء سيارة → معاملة شراء؛ بيع → تحديث سيارة + معاملة دخل؛ صيانة/دفعة/مصروف → معاملة مصروف. كلها داخل `Transaction` واحدة.
- **الفهارس:** تُراجع بعد أول بيانات حقيقية (Execution Plan) — الفهارس أعلاه نقطة بداية لا نهائية.
