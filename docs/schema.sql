-- ============================================================================
-- Motorix — Schema Reference (SQL Server)  [التصميم المالي الجديد]
-- مرجع مرئي فقط — التنفيذ الفعلي عبر EF Core Migrations.
-- 55 جدولاً: Identity / Dealer / Treasury / Documents / Operations / Accounting
--            / Marketplace / Billing  — يعكس القرارات المعتمدة OD-1..OD-6
-- التقييم: MWA موحد للنقد الأجنبي (CurrencyLots = سجل واردات)؛ سعر المعاملة عند الاعتراف للسيارات
-- الدوال المالية: decimal(19,4) مبالغ، decimal(19,8) أسعار، decimal(9,6) نسب
-- مطابق لـ docs/02-erd.md — أي اختلاف = خطأ يُبلَّغ.
-- ============================================================================

-- ── الهوية والعزل ─────────────────────────────────────────────────────────

CREATE TABLE Currencies (
    Code NVARCHAR(3) NOT NULL PRIMARY KEY,      -- ISO 4217: LYD, USD, KRW...
    Name NVARCHAR(100) NOT NULL,
    MinorUnits TINYINT NOT NULL DEFAULT 2,      -- LYD=3, USD=2, KRW=0
    IsActive BIT NOT NULL DEFAULT 1
);

CREATE TABLE Tenants (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    Name NVARCHAR(200) NOT NULL,
    Slug NVARCHAR(200) NOT NULL,
    FunctionalCurrencyCode NVARCHAR(3) NOT NULL DEFAULT 'LYD',
    IsActive BIT NOT NULL DEFAULT 1,
    Status INT NOT NULL DEFAULT 1,              -- 0 Pending, 1 Active, 2 Suspended, 3 Rejected
    VerificationStatus INT NOT NULL DEFAULT 0,  -- 0 NotSubmitted, 1 Pending, 2 Verified, 3 Rejected, 4 Suspended
    City NVARCHAR(100) NULL,
    Address NVARCHAR(500) NULL,
    Phone NVARCHAR(50) NULL,
    Email NVARCHAR(256) NULL,
    LogoUrl NVARCHAR(1000) NULL,
    CoverUrl NVARCHAR(1000) NULL,
    Description NVARCHAR(MAX) NULL,
    WorkingHours NVARCHAR(500) NULL,
    SocialLinksJson NVARCHAR(MAX) NULL,
    Latitude DECIMAL(9,6) NULL,
    Longitude DECIMAL(9,6) NULL,
    AverageRating DECIMAL(3,2) NOT NULL DEFAULT 0,
    ReviewCount INT NOT NULL DEFAULT 0,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    UpdatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_Tenants_Currency FOREIGN KEY (FunctionalCurrencyCode) REFERENCES Currencies(Code)
);
CREATE UNIQUE INDEX IX_Tenants_Slug ON Tenants (Slug);
CREATE INDEX IX_Tenants_Marketplace ON Tenants (IsActive, Status, City);

CREATE TABLE Users (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    TenantId BIGINT NULL,                       -- NULL = منصة/سوق
    Username NVARCHAR(100) NOT NULL,
    Email NVARCHAR(256) NOT NULL,
    PasswordHash NVARCHAR(500) NOT NULL,
    Role NVARCHAR(50) NOT NULL,                 -- Owner | Staff | MarketplaceUser | PlatformAdmin
    IsActive BIT NOT NULL DEFAULT 1,
    RefreshToken NVARCHAR(500) NULL,
    RefreshTokenExpiry DATETIME2 NULL,
    EmailVerified BIT NOT NULL DEFAULT 0,
    PhoneVerified BIT NOT NULL DEFAULT 0,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    UpdatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_Users_Tenants FOREIGN KEY (TenantId) REFERENCES Tenants(Id)
);
CREATE UNIQUE INDEX IX_Users_TenantEmail ON Users (TenantId, Email) WHERE TenantId IS NOT NULL;
CREATE UNIQUE INDEX IX_Users_TenantUsername ON Users (TenantId, Username) WHERE TenantId IS NOT NULL;
CREATE INDEX IX_Users_RefreshToken ON Users (RefreshToken);

CREATE TABLE Permissions (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    Code NVARCHAR(100) NOT NULL,
    Name NVARCHAR(200) NOT NULL,
    Category NVARCHAR(100) NOT NULL
);
CREATE UNIQUE INDEX IX_Permissions_Code ON Permissions (Code);

CREATE TABLE UserPermissions (
    UserId BIGINT NOT NULL,
    PermissionId BIGINT NOT NULL,
    CONSTRAINT PK_UserPermissions PRIMARY KEY (UserId, PermissionId),
    CONSTRAINT FK_UP_Users FOREIGN KEY (UserId) REFERENCES Users(Id) ON DELETE CASCADE,
    CONSTRAINT FK_UP_Permissions FOREIGN KEY (PermissionId) REFERENCES Permissions(Id) ON DELETE CASCADE
);

CREATE TABLE VerificationCodes (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    UserId BIGINT NOT NULL,
    Target NVARCHAR(256) NOT NULL,
    Code NVARCHAR(10) NOT NULL,
    Type INT NOT NULL,                          -- 0 Email, 1 Phone
    ExpiresAt DATETIME2 NOT NULL,
    Attempts INT NOT NULL DEFAULT 0,
    IsUsed BIT NOT NULL DEFAULT 0,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_VC_Users FOREIGN KEY (UserId) REFERENCES Users(Id) ON DELETE CASCADE
);
CREATE INDEX IX_VC_TargetCode ON VerificationCodes (Target, Code);

-- ── بيانات المعرض: السيارات والعملاء ─────────────────────────────────────

CREATE TABLE CarStatuses (
    Id BIGINT NOT NULL PRIMARY KEY,             -- Seed 1..4
    Name NVARCHAR(50) NOT NULL
);

CREATE TABLE Cars (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    TenantId BIGINT NOT NULL,
    StatusId BIGINT NOT NULL,
    Brand NVARCHAR(100) NOT NULL,
    Model NVARCHAR(100) NOT NULL,
    Year INT NOT NULL,
    ExteriorColor NVARCHAR(100) NOT NULL,
    InteriorColor NVARCHAR(100) NULL,
    -- التكلفة لم تعد هنا: CostPrice/ShippingCost محذوفان — المصدر VehicleCostComponents
    SellingPrice DECIMAL(19,4) NULL,            -- سعر الطلب التسويقي (ليس حقيقة مالية)
    ListingCurrencyCode NVARCHAR(3) NULL,
    VinNumber NVARCHAR(100) NULL,
    NumberOfSeats INT NULL,
    Transmission NVARCHAR(50) NULL,
    FuelType NVARCHAR(50) NULL,
    Specs NVARCHAR(50) NULL,
    EngineSize DECIMAL(10,2) NULL,
    BodyType NVARCHAR(100) NULL,
    BodyCondition NVARCHAR(100) NULL,
    Mileage DECIMAL(12,2) NULL,
    MileageUnit NVARCHAR(10) NULL,
    Condition NVARCHAR(50) NULL,
    HasLicense BIT NOT NULL DEFAULT 0,
    HasInsurance BIT NOT NULL DEFAULT 0,
    HasCustomsClearance BIT NOT NULL DEFAULT 0,
    PaymentMethod NVARCHAR(50) NULL,
    ListingStatus INT NOT NULL DEFAULT 0,       -- 0 Draft, 1 Published, 2 Paused, 3 Sold, 4 Archived
    Slug NVARCHAR(300) NOT NULL,
    PublishedAt DATETIME2 NULL,
    MarketplaceViewsCount INT NOT NULL DEFAULT 0,
    Notes NVARCHAR(MAX) NULL,
    IsDeleted BIT NOT NULL DEFAULT 0,
    DeletedAt DATETIME2 NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    UpdatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_Cars_Tenants FOREIGN KEY (TenantId) REFERENCES Tenants(Id),
    CONSTRAINT FK_Cars_Statuses FOREIGN KEY (StatusId) REFERENCES CarStatuses(Id),
    CONSTRAINT FK_Cars_Currency FOREIGN KEY (ListingCurrencyCode) REFERENCES Currencies(Code)
);
CREATE UNIQUE INDEX IX_Cars_Slug ON Cars (Slug);
CREATE UNIQUE INDEX IX_Cars_TenantVin ON Cars (TenantId, VinNumber) WHERE VinNumber IS NOT NULL AND IsDeleted = 0;
CREATE INDEX IX_Cars_TenantListing ON Cars (TenantId, ListingStatus, CreatedAt DESC);
CREATE INDEX IX_Cars_Marketplace ON Cars (ListingStatus, PublishedAt DESC) WHERE IsDeleted = 0;

CREATE TABLE CarImages (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    CarId BIGINT NOT NULL,
    ImageUrl NVARCHAR(1000) NOT NULL,
    IsPrimary BIT NOT NULL DEFAULT 0,
    SortOrder INT NOT NULL DEFAULT 0,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_CI_Cars FOREIGN KEY (CarId) REFERENCES Cars(Id) ON DELETE CASCADE
);
CREATE INDEX IX_CI_CarSort ON CarImages (CarId, SortOrder);

CREATE TABLE Features (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    TenantId BIGINT NOT NULL,
    Name NVARCHAR(200) NOT NULL,
    Category NVARCHAR(50) NOT NULL,
    CONSTRAINT FK_Features_Tenants FOREIGN KEY (TenantId) REFERENCES Tenants(Id)
);
CREATE UNIQUE INDEX IX_Features_TenantNameCat ON Features (TenantId, Name, Category);

CREATE TABLE CarFeatureAssignments (
    CarId BIGINT NOT NULL,
    FeatureId BIGINT NOT NULL,
    CONSTRAINT PK_CFA PRIMARY KEY (CarId, FeatureId),
    CONSTRAINT FK_CFA_Cars FOREIGN KEY (CarId) REFERENCES Cars(Id) ON DELETE CASCADE,
    CONSTRAINT FK_CFA_Features FOREIGN KEY (FeatureId) REFERENCES Features(Id)
);

CREATE TABLE Customers (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    TenantId BIGINT NOT NULL,
    Name NVARCHAR(200) NOT NULL,
    Phone NVARCHAR(50) NOT NULL,
    Notes NVARCHAR(MAX) NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    UpdatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_Customers_Tenants FOREIGN KEY (TenantId) REFERENCES Tenants(Id)
);
CREATE INDEX IX_Customers_TenantPhone ON Customers (TenantId, Phone);

-- ── الخزائن والصرافة (Treasury) ───────────────────────────────────────────

CREATE TABLE FxRates (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    CurrencyCode NVARCHAR(3) NOT NULL,
    RateDate DATE NOT NULL,
    Rate DECIMAL(19,8) NOT NULL,                -- وحدات العملة الوظيفية لكل 1 وحدة
    Source NVARCHAR(50) NOT NULL DEFAULT 'Manual',
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_FxRates_Currency FOREIGN KEY (CurrencyCode) REFERENCES Currencies(Code)
);
CREATE UNIQUE INDEX IX_FxRates_CcyDate ON FxRates (CurrencyCode, RateDate);

CREATE TABLE Cashboxes (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    TenantId BIGINT NOT NULL,
    Name NVARCHAR(100) NOT NULL,
    CurrencyCode NVARCHAR(3) NOT NULL,          -- ثابت لا يتغير
    Type INT NOT NULL DEFAULT 0,                -- 0 Cash, 1 Bank
    IsActive BIT NOT NULL DEFAULT 1,
    CachedBalance DECIMAL(19,4) NOT NULL DEFAULT 0, -- cache فقط؛ الحقيقة = مجموع الحركات
    MwaBookRate DECIMAL(19,8) NOT NULL DEFAULT 0,   -- cache فقط؛ الحقيقة = SUM(Lots.BookCost)/SUM(Lots.Units)
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    UpdatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_Cashboxes_Tenants FOREIGN KEY (TenantId) REFERENCES Tenants(Id),
    CONSTRAINT FK_Cashboxes_Currency FOREIGN KEY (CurrencyCode) REFERENCES Currencies(Code)
);
CREATE INDEX IX_Cashboxes_Tenant ON Cashboxes (TenantId, CurrencyCode, IsActive);

CREATE TABLE CurrencyLots (
    -- سجل واردات العملة (OD-4): المصدر/التاريخ/السعر لكل دفقة — أساس MWA والتقرير النقدي الفعلي
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    TenantId BIGINT NOT NULL,
    CashboxId BIGINT NOT NULL,
    CurrencyCode NVARCHAR(3) NOT NULL,
    SourceDocumentId BIGINT NOT NULL,           -- FK → FinancialDocuments
    LotDate DATETIME2 NOT NULL,
    UnitsReceived DECIMAL(19,4) NOT NULL,
    EffectiveRate DECIMAL(19,8) NOT NULL,       -- السعر الفعلي للدفقة (وحدة وظيفية لكل وحدة)
    BookCostFunctional DECIMAL(19,4) NOT NULL,  -- ما دُفع فعلاً (لا عمولة تُضاف — OD-1)
    Notes NVARCHAR(500) NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_Lots_Tenants FOREIGN KEY (TenantId) REFERENCES Tenants(Id),
    CONSTRAINT FK_Lots_Cashboxes FOREIGN KEY (CashboxId) REFERENCES Cashboxes(Id),
    CONSTRAINT FK_Lots_Currency FOREIGN KEY (CurrencyCode) REFERENCES Currencies(Code),
    CONSTRAINT CK_Lots_Units CHECK (UnitsReceived > 0)
);
CREATE INDEX IX_Lots_Mwa ON CurrencyLots (TenantId, CashboxId, LotDate);

CREATE TABLE CashboxEntries (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    TenantId BIGINT NOT NULL,
    CashboxId BIGINT NOT NULL,
    DocumentId BIGINT NOT NULL,                 -- FK → FinancialDocuments — لا حركة بلا مستند
    Direction INT NOT NULL,                     -- 0 Out, 1 In
    Amount DECIMAL(19,4) NOT NULL,              -- موجب دائماً
    CounterEntryId BIGINT NULL,                 -- الحركة المقابلة للتحويل
    SequenceNo BIGINT NOT NULL,                 -- تسلسل ثابت لكل خزينة
    OccurredAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    Notes NVARCHAR(500) NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_CE_Tenants FOREIGN KEY (TenantId) REFERENCES Tenants(Id),
    CONSTRAINT FK_CE_Cashboxes FOREIGN KEY (CashboxId) REFERENCES Cashboxes(Id),
    CONSTRAINT CK_CE_Amount CHECK (Amount > 0),
    CONSTRAINT CK_CE_Direction CHECK (Direction IN (0, 1))
);
CREATE INDEX IX_CE_Balance ON CashboxEntries (TenantId, CashboxId, OccurredAt, SequenceNo);
CREATE INDEX IX_CE_Document ON CashboxEntries (DocumentId);

-- (استُبعد CashboxLotMovements بعد اعتماد MWA — الاستهلاك بقيمة MWA لا يحتاج تتبع لوتات؛
--  سجل اللوتات CurrencyLots يكفي للتتبع والتقارير — OD-4)

-- ── المستندات المالية والمشتريات والتكاليف ────────────────────────────────

CREATE TABLE Suppliers (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    TenantId BIGINT NOT NULL,
    Name NVARCHAR(200) NOT NULL,
    Country NVARCHAR(100) NULL,
    DefaultCurrencyCode NVARCHAR(3) NULL,
    ContactPerson NVARCHAR(200) NULL,
    Phone NVARCHAR(50) NULL,
    Email NVARCHAR(256) NULL,
    Notes NVARCHAR(MAX) NULL,
    IsActive BIT NOT NULL DEFAULT 1,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    UpdatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_Sup_Tenants FOREIGN KEY (TenantId) REFERENCES Tenants(Id),
    CONSTRAINT FK_Sup_Currency FOREIGN KEY (DefaultCurrencyCode) REFERENCES Currencies(Code)
);
CREATE INDEX IX_Sup_TenantName ON Suppliers (TenantId, Name);

CREATE TABLE FinancialDocuments (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    TenantId BIGINT NOT NULL,
    DocType INT NOT NULL,
        -- 1 PurchaseInvoice, 2 CostDocument, 3 MaintenanceOrder, 4 Expense,
        -- 5 Sale, 6 ExchangeDeal, 7 Payment, 8 Transfer, 9 OpeningBalance,
        -- 10 AllocationAdjustment, 11 CogsAdjustment, 12 ManualJournal, 13 Revaluation,
        -- 14 Loan (قروض/التزامات نقدية أخرى — نطاق أدنى OD-7)
    DocNumber NVARCHAR(50) NOT NULL,
    DocDate DATETIME2 NOT NULL,
    DueDate DATETIME2 NULL,                     -- أساس بيانات Aging (OD-5)
    Status INT NOT NULL DEFAULT 0,              -- 0 Draft, 1 Posted, 2 Reversed, 3 Replaced
    CurrencyCode NVARCHAR(3) NOT NULL,
    OriginalAmount DECIMAL(19,4) NOT NULL,
    RecognitionRate DECIMAL(19,8) NOT NULL DEFAULT 1, -- وحدات وظيفية لكل 1 وحدة من العملة
    FunctionalAmount DECIMAL(19,4) NOT NULL,
    SupplierId BIGINT NULL,
    CustomerId BIGINT NULL,
    AccountingPeriodId BIGINT NULL,             -- الفترة المحاسبية (تُثبت عند الترحيل) — OD-2/OD-3
    ReversalOfId BIGINT NULL,                   -- ذاتي: مستند العكس
    ReplacedById BIGINT NULL,                   -- ذاتي: المستند البديل
    CorrectionReason NVARCHAR(1000) NULL,
    IdempotencyKey NVARCHAR(100) NULL,
    Notes NVARCHAR(MAX) NULL,
    CreatedByUserId BIGINT NOT NULL,
    PostedByUserId BIGINT NULL,
    PostedAt DATETIME2 NULL,
    RowVersion ROWVERSION NOT NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    UpdatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_FD_Tenants FOREIGN KEY (TenantId) REFERENCES Tenants(Id),
    CONSTRAINT FK_FD_Currency FOREIGN KEY (CurrencyCode) REFERENCES Currencies(Code),
    CONSTRAINT FK_FD_Suppliers FOREIGN KEY (SupplierId) REFERENCES Suppliers(Id),
    CONSTRAINT FK_FD_Reversal FOREIGN KEY (ReversalOfId) REFERENCES FinancialDocuments(Id),
    CONSTRAINT FK_FD_Replaced FOREIGN KEY (ReplacedById) REFERENCES FinancialDocuments(Id),
    CONSTRAINT CK_FD_Status CHECK (Status IN (0, 1, 2, 3)),
    CONSTRAINT CK_FD_Amount CHECK (OriginalAmount >= 0 AND FunctionalAmount >= 0)
);
CREATE UNIQUE INDEX IX_FD_Number ON FinancialDocuments (TenantId, DocType, DocNumber);
CREATE UNIQUE INDEX IX_FD_Idempotency ON FinancialDocuments (TenantId, IdempotencyKey) WHERE IdempotencyKey IS NOT NULL;
CREATE INDEX IX_FD_Listing ON FinancialDocuments (TenantId, DocType, Status, DocDate DESC);
CREATE INDEX IX_FD_Supplier ON FinancialDocuments (SupplierId, Status);
CREATE INDEX IX_FD_Customer ON FinancialDocuments (CustomerId, Status);

CREATE TABLE PurchaseLines (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    TenantId BIGINT NOT NULL,
    PurchaseDocumentId BIGINT NOT NULL,
    CarId BIGINT NOT NULL,
    Description NVARCHAR(500) NULL,
    OriginalAmount DECIMAL(19,4) NOT NULL,
    RecognitionRate DECIMAL(19,8) NOT NULL,
    FunctionalAmount DECIMAL(19,4) NOT NULL,
    CONSTRAINT FK_PL_Tenants FOREIGN KEY (TenantId) REFERENCES Tenants(Id),
    CONSTRAINT FK_PL_Doc FOREIGN KEY (PurchaseDocumentId) REFERENCES FinancialDocuments(Id),
    CONSTRAINT FK_PL_Cars FOREIGN KEY (CarId) REFERENCES Cars(Id),
    CONSTRAINT CK_PL_Amount CHECK (OriginalAmount >= 0 AND FunctionalAmount >= 0)
);
CREATE INDEX IX_PL_Doc ON PurchaseLines (PurchaseDocumentId);
CREATE INDEX IX_PL_Car ON PurchaseLines (CarId);

CREATE TABLE PaymentApplications (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    TenantId BIGINT NOT NULL,
    PaymentDocumentId BIGINT NOT NULL,          -- مستند Payment (DocType 7)
    TargetDocumentId BIGINT NOT NULL,           -- مستند التزام أو بيع
    TargetInstallmentId BIGINT NULL,            -- إسناد لقسط بعينه (OD-5) — FK لاحقاً
    AppliedOriginal DECIMAL(19,4) NOT NULL,
    AppliedFunctional DECIMAL(19,4) NOT NULL,
    Notes NVARCHAR(500) NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_PA_Tenants FOREIGN KEY (TenantId) REFERENCES Tenants(Id),
    CONSTRAINT FK_PA_Payment FOREIGN KEY (PaymentDocumentId) REFERENCES FinancialDocuments(Id),
    CONSTRAINT FK_PA_Target FOREIGN KEY (TargetDocumentId) REFERENCES FinancialDocuments(Id),
    CONSTRAINT CK_PA_Amount CHECK (AppliedOriginal > 0 AND AppliedFunctional > 0)
);
CREATE INDEX IX_PA_Payment ON PaymentApplications (PaymentDocumentId);
CREATE INDEX IX_PA_Target ON PaymentApplications (TargetDocumentId);

CREATE TABLE CostAllocations (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    TenantId BIGINT NOT NULL,
    CostDocumentId BIGINT NOT NULL,             -- مستند التكلفة (الفاتورة)
    AllocationDocumentId BIGINT NOT NULL,       -- ما رحّل هذا السطر (الأصلي أو Adjustment)
    CarId BIGINT NOT NULL,
    OriginalAmount DECIMAL(19,4) NOT NULL,      -- سالب في سطور التعديل
    FunctionalAmount DECIMAL(19,4) NOT NULL,
    Method INT NOT NULL DEFAULT 0,              -- 0 Manual, 1 Equal, 2 ByPurchaseValue, 3 ByCount, 4 ByWeight, 5 ByVolume, 6 ByRatio
    RatioValue DECIMAL(9,6) NULL,
    ReversalOfId BIGINT NULL,
    Notes NVARCHAR(500) NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_CA_Tenants FOREIGN KEY (TenantId) REFERENCES Tenants(Id),
    CONSTRAINT FK_CA_CostDoc FOREIGN KEY (CostDocumentId) REFERENCES FinancialDocuments(Id),
    CONSTRAINT FK_CA_AllocDoc FOREIGN KEY (AllocationDocumentId) REFERENCES FinancialDocuments(Id),
    CONSTRAINT FK_CA_Cars FOREIGN KEY (CarId) REFERENCES Cars(Id),
    CONSTRAINT FK_CA_Reversal FOREIGN KEY (ReversalOfId) REFERENCES CostAllocations(Id)
);
CREATE INDEX IX_CA_CostDoc ON CostAllocations (CostDocumentId);
CREATE INDEX IX_CA_AllocDoc ON CostAllocations (AllocationDocumentId);
CREATE INDEX IX_CA_Car ON CostAllocations (CarId);

CREATE TABLE CostDocumentDetails (
    CostDocumentId BIGINT NOT NULL PRIMARY KEY, -- FK → FinancialDocuments (DocType 2)
    TenantId BIGINT NOT NULL,
    CostType INT NOT NULL,                      -- 0 Shipping, 1 Customs, 2 Clearance, 3 InternalTransport,
                                                -- 4 PortFees, 5 Inspection, 6 Insurance, 7 PurchaseCommission, 8 Other
    Treatment INT NOT NULL DEFAULT 0,           -- 0 Expense, 1 Capitalize (07 §5.1 — رأسمالي/تشغيلي)
    CashboxId BIGINT NULL,                      -- الخزينة عند الدفع الفوري (NULL = آجل)
    CONSTRAINT FK_CDD_Doc FOREIGN KEY (CostDocumentId) REFERENCES FinancialDocuments(Id),
    CONSTRAINT FK_CDD_Tenants FOREIGN KEY (TenantId) REFERENCES Tenants(Id)
);

CREATE TABLE VehicleCostComponents (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    TenantId BIGINT NOT NULL,
    CarId BIGINT NOT NULL,
    ComponentClass INT NOT NULL,
        -- 0 PurchaseBase, 1 AllocatedCost, 2 CapitalizedMaintenance,
        -- 3 CapitalizedCommission, 4 CreditNote, 5 PostSaleAdjustment, 6 ManualAdjustment
    SourceDocumentId BIGINT NOT NULL,
    CurrencyCode NVARCHAR(3) NOT NULL,
    OriginalAmount DECIMAL(19,4) NOT NULL,
    RecognitionRate DECIMAL(19,8) NOT NULL,
    FunctionalAmount DECIMAL(19,4) NOT NULL,    -- سالب للإشعارات/العكس
    RecognizedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    IsPostSale BIT NOT NULL DEFAULT 0,
    IsReversed BIT NOT NULL DEFAULT 0,
    ReversalOfComponentId BIGINT NULL,
    CONSTRAINT FK_VC_Tenants FOREIGN KEY (TenantId) REFERENCES Tenants(Id),
    CONSTRAINT FK_VC_Cars FOREIGN KEY (CarId) REFERENCES Cars(Id),
    CONSTRAINT FK_VC_Doc FOREIGN KEY (SourceDocumentId) REFERENCES FinancialDocuments(Id),
    CONSTRAINT FK_VC_Currency FOREIGN KEY (CurrencyCode) REFERENCES Currencies(Code),
    CONSTRAINT FK_VC_Reversal FOREIGN KEY (ReversalOfComponentId) REFERENCES VehicleCostComponents(Id)
);
CREATE INDEX IX_VC_CarCost ON VehicleCostComponents (CarId, IsReversed, ComponentClass);
CREATE INDEX IX_VC_Doc ON VehicleCostComponents (SourceDocumentId);

CREATE TABLE LoanDetails (
    -- قروض/التزامات نقدية (النطاق الأدنى الموسّع P-2): مستلم (التزام) / ممنوح (أصل)
    -- الرصيد المتبقي يُحتسب من الأصل والتسديدات المسجلة — بند نقدي يُعاد تقييمه
    -- كافٍ لإعادة تقييم أصل القرض المتبقي — وليس نظام تمويل متكاملاً
    LoanDocumentId BIGINT NOT NULL PRIMARY KEY, -- FK → FinancialDocuments (DocType 14)
    TenantId BIGINT NOT NULL,
    CounterpartyName NVARCHAR(200) NOT NULL,
    CounterpartyContact NVARCHAR(200) NULL,
    LoanType INT NOT NULL DEFAULT 0,            -- 0 Received (التزام), 1 Granted (أصل), 2 OtherMonetaryObligation
    StartDate DATETIME2 NOT NULL,
    MaturityDate DATETIME2 NULL,
    FxTreatment INT NOT NULL DEFAULT 0,         -- 0 AutoPnL, 1 ManualReview (استثناء معروف — P-1: لا ترحيل آلي)
    Notes NVARCHAR(MAX) NULL,
    CONSTRAINT FK_LD_Doc FOREIGN KEY (LoanDocumentId) REFERENCES FinancialDocuments(Id),
    CONSTRAINT FK_LD_Tenants FOREIGN KEY (TenantId) REFERENCES Tenants(Id)
);
CREATE INDEX IX_LD_Tenant ON LoanDetails (TenantId, LoanType);

-- ── التشغيل المالي: صيانة / مصروفات / مبيعات ──────────────────────────────

CREATE TABLE MaintenanceCenters (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    TenantId BIGINT NOT NULL,
    SupplierId BIGINT NOT NULL,                  -- ركيزة الالتزام (مورد المركز — 07: «كل من له التزام»)
    Name NVARCHAR(200) NOT NULL,
    Notes NVARCHAR(MAX) NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    UpdatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_MC_Tenants FOREIGN KEY (TenantId) REFERENCES Tenants(Id)
);
CREATE UNIQUE INDEX IX_MC_TenantName ON MaintenanceCenters (TenantId, Name);

CREATE TABLE MaintenanceCenterPhones (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    CenterId BIGINT NOT NULL,
    Label NVARCHAR(100) NULL,
    PhoneNumber NVARCHAR(50) NOT NULL,
    CONSTRAINT FK_MCP_Centers FOREIGN KEY (CenterId) REFERENCES MaintenanceCenters(Id) ON DELETE CASCADE
);
CREATE INDEX IX_MCP_Center ON MaintenanceCenterPhones (CenterId);

CREATE TABLE MaintenanceDetails (
    MaintenanceDocumentId BIGINT NOT NULL PRIMARY KEY, -- FK → FinancialDocuments (DocType 3)
    TenantId BIGINT NOT NULL,
    CarId BIGINT NOT NULL,
    MaintenanceCenterId BIGINT NOT NULL,
    IssueDescription NVARCHAR(MAX) NOT NULL,
    Treatment INT NOT NULL DEFAULT 0,           -- 0 Expense, 1 Capitalize (بعد البيع: 0 إلزامي)
    CONSTRAINT FK_MD_Doc FOREIGN KEY (MaintenanceDocumentId) REFERENCES FinancialDocuments(Id),
    CONSTRAINT FK_MD_Tenants FOREIGN KEY (TenantId) REFERENCES Tenants(Id),
    CONSTRAINT FK_MD_Cars FOREIGN KEY (CarId) REFERENCES Cars(Id),
    CONSTRAINT FK_MD_Centers FOREIGN KEY (MaintenanceCenterId) REFERENCES MaintenanceCenters(Id)
);
CREATE INDEX IX_MD_Car ON MaintenanceDetails (CarId);
CREATE INDEX IX_MD_Center ON MaintenanceDetails (MaintenanceCenterId);

CREATE TABLE ExpenseCategories (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    TenantId BIGINT NOT NULL,
    Name NVARCHAR(200) NOT NULL,
    CONSTRAINT FK_EC_Tenants FOREIGN KEY (TenantId) REFERENCES Tenants(Id)
);
CREATE UNIQUE INDEX IX_EC_TenantName ON ExpenseCategories (TenantId, Name);

CREATE TABLE ExpenseDetails (
    ExpenseDocumentId BIGINT NOT NULL PRIMARY KEY, -- FK → FinancialDocuments (DocType 4)
    TenantId BIGINT NOT NULL,
    CategoryId BIGINT NOT NULL,
    Description NVARCHAR(MAX) NULL,
    CashboxId BIGINT NULL,                       -- الدفع الفوري (NULL = آجل على مورد)
    CONSTRAINT FK_ED_Doc FOREIGN KEY (ExpenseDocumentId) REFERENCES FinancialDocuments(Id),
    CONSTRAINT FK_ED_Tenants FOREIGN KEY (TenantId) REFERENCES Tenants(Id),
    CONSTRAINT FK_ED_Categories FOREIGN KEY (CategoryId) REFERENCES ExpenseCategories(Id)
);
CREATE INDEX IX_ED_Category ON ExpenseDetails (CategoryId);

CREATE TABLE SaleDetails (
    SaleDocumentId BIGINT NOT NULL PRIMARY KEY, -- FK → FinancialDocuments (DocType 5)
    TenantId BIGINT NOT NULL,
    CarId BIGINT NOT NULL,
    CogsSnapshot DECIMAL(19,4) NOT NULL,        -- تاريخي — لا يتحرك بعد الترحيل
    GrossProfitSnapshot DECIMAL(19,4) NOT NULL,
    CONSTRAINT FK_SD_Doc FOREIGN KEY (SaleDocumentId) REFERENCES FinancialDocuments(Id),
    CONSTRAINT FK_SD_Tenants FOREIGN KEY (TenantId) REFERENCES Tenants(Id),
    CONSTRAINT FK_SD_Cars FOREIGN KEY (CarId) REFERENCES Cars(Id)
);
CREATE UNIQUE INDEX IX_SD_Car ON SaleDetails (CarId);

CREATE TABLE InstallmentSchedules (
    -- أقساط (OD-5): تواريخ الاستحقاق والدفعات المُسنَدة — أساس Aging مستقبلاً
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    TenantId BIGINT NOT NULL,
    TargetDocumentId BIGINT NOT NULL,           -- بيع أو شراء
    [LineNo] INT NOT NULL,
    DueDate DATETIME2 NOT NULL,
    OriginalAmount DECIMAL(19,4) NOT NULL,
    FunctionalAmount DECIMAL(19,4) NOT NULL,
    Notes NVARCHAR(500) NULL,
    CONSTRAINT FK_IS_Tenants FOREIGN KEY (TenantId) REFERENCES Tenants(Id),
    CONSTRAINT FK_IS_Doc FOREIGN KEY (TargetDocumentId) REFERENCES FinancialDocuments(Id),
    CONSTRAINT CK_IS_Amount CHECK (OriginalAmount > 0 AND FunctionalAmount > 0)
);
CREATE INDEX IX_IS_Target ON InstallmentSchedules (TargetDocumentId, DueDate);

-- إسناد الدفعات للأقساط (OD-5)
ALTER TABLE PaymentApplications ADD CONSTRAINT FK_PA_Installment
    FOREIGN KEY (TargetInstallmentId) REFERENCES InstallmentSchedules(Id);

CREATE TABLE ExchangeDealDetails (
    DealDocumentId BIGINT NOT NULL PRIMARY KEY, -- FK → FinancialDocuments (DocType 6)
    TenantId BIGINT NOT NULL,
    PaidCashboxId BIGINT NOT NULL,
    ReceivedCashboxId BIGINT NOT NULL,
    EffectiveRate DECIMAL(19,8) NOT NULL,       -- المدفوع ÷ المستلم
    ReferenceRate DECIMAL(19,8) NULL,
    CommissionAmount DECIMAL(19,4) NOT NULL DEFAULT 0,
    CommissionCurrencyCode NVARCHAR(3) NULL,
    CommissionTreatment INT NOT NULL DEFAULT 0, -- 0 Expense (افتراضي), 1 CapitalizeToVehicles (استثناء — OD-1)
    CapitalizeJustification NVARCHAR(1000) NULL, -- إلزامي عند الترأيس (OD-1)
    CommissionPaymentMethod INT NOT NULL DEFAULT 0, -- 0 IncludedInPaidAmount, 1 SeparatePayment, 2 DeductedFromReceived
    CounterpartyName NVARCHAR(200) NULL,
    CounterpartyContact NVARCHAR(200) NULL,
    CONSTRAINT FK_EDD_Doc FOREIGN KEY (DealDocumentId) REFERENCES FinancialDocuments(Id),
    CONSTRAINT FK_EDD_Tenants FOREIGN KEY (TenantId) REFERENCES Tenants(Id),
    CONSTRAINT FK_EDD_PaidBox FOREIGN KEY (PaidCashboxId) REFERENCES Cashboxes(Id),
    CONSTRAINT FK_EDD_RecvBox FOREIGN KEY (ReceivedCashboxId) REFERENCES Cashboxes(Id),
    CONSTRAINT FK_EDD_CommCcy FOREIGN KEY (CommissionCurrencyCode) REFERENCES Currencies(Code),
    CONSTRAINT CK_EDD_Boxes CHECK (PaidCashboxId <> ReceivedCashboxId)
);
CREATE INDEX IX_EDD_Paid ON ExchangeDealDetails (PaidCashboxId);
CREATE INDEX IX_EDD_Recv ON ExchangeDealDetails (ReceivedCashboxId);

CREATE TABLE ExchangeDealAllocations (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    TenantId BIGINT NOT NULL,
    DealDocumentId BIGINT NOT NULL,
    TargetType INT NOT NULL,                    -- 0 Car, 1 Liability
    TargetCarId BIGINT NULL,
    TargetDocumentId BIGINT NULL,
    AllocatedReceivedUnits DECIMAL(19,4) NOT NULL,
    Notes NVARCHAR(500) NULL,
    CONSTRAINT FK_EDA_Tenants FOREIGN KEY (TenantId) REFERENCES Tenants(Id),
    CONSTRAINT FK_EDA_Deal FOREIGN KEY (DealDocumentId) REFERENCES FinancialDocuments(Id),
    CONSTRAINT FK_EDA_Cars FOREIGN KEY (TargetCarId) REFERENCES Cars(Id),
    CONSTRAINT FK_EDA_TargetDoc FOREIGN KEY (TargetDocumentId) REFERENCES FinancialDocuments(Id),
    CONSTRAINT CK_EDA_Target CHECK (
        (TargetType = 0 AND TargetCarId IS NOT NULL) OR (TargetType = 1 AND TargetDocumentId IS NOT NULL)
    ),
    CONSTRAINT CK_EDA_Amount CHECK (AllocatedReceivedUnits > 0)
);
CREATE INDEX IX_EDA_Deal ON ExchangeDealAllocations (DealDocumentId);
CREATE INDEX IX_EDA_Car ON ExchangeDealAllocations (TargetCarId);

-- ── المحاسبة والرقابة ─────────────────────────────────────────────────────

CREATE TABLE ChartOfAccounts (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    TenantId BIGINT NOT NULL,
    Code NVARCHAR(20) NOT NULL,
    Name NVARCHAR(200) NOT NULL,
    AccountType INT NOT NULL,                   -- 0 Asset, 1 Liability, 2 Equity, 3 Revenue, 4 Expense
    NormalSide INT NOT NULL,                    -- 0 Dr, 1 Cr
    IsSystem BIT NOT NULL DEFAULT 0,
    IsActive BIT NOT NULL DEFAULT 1,
    CONSTRAINT FK_COA_Tenants FOREIGN KEY (TenantId) REFERENCES Tenants(Id)
);
CREATE UNIQUE INDEX IX_COA_TenantCode ON ChartOfAccounts (TenantId, Code);

CREATE TABLE JournalEntries (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    TenantId BIGINT NOT NULL,
    EntryNumber BIGINT NOT NULL,
    EntryDate DATETIME2 NOT NULL,
    DocumentId BIGINT NOT NULL,
    Description NVARCHAR(500) NOT NULL,
    IsReversal BIT NOT NULL DEFAULT 0,
    ReversalOfEntryId BIGINT NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_JE_Tenants FOREIGN KEY (TenantId) REFERENCES Tenants(Id),
    CONSTRAINT FK_JE_Doc FOREIGN KEY (DocumentId) REFERENCES FinancialDocuments(Id),
    CONSTRAINT FK_JE_Reversal FOREIGN KEY (ReversalOfEntryId) REFERENCES JournalEntries(Id)
);
CREATE UNIQUE INDEX IX_JE_Number ON JournalEntries (TenantId, EntryNumber);
CREATE INDEX IX_JE_Doc ON JournalEntries (DocumentId);

CREATE TABLE JournalLines (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    TenantId BIGINT NOT NULL,
    EntryId BIGINT NOT NULL,
    [LineNo] INT NOT NULL,
    AccountId BIGINT NOT NULL,
    Debit DECIMAL(19,4) NOT NULL DEFAULT 0,
    Credit DECIMAL(19,4) NOT NULL DEFAULT 0,
    CurrencyCode NVARCHAR(3) NOT NULL,
    OriginalAmount DECIMAL(19,4) NOT NULL DEFAULT 0,
    Memo NVARCHAR(500) NULL,
    CashboxId BIGINT NULL,                      -- أبعاد تحليلية
    SupplierId BIGINT NULL,
    CustomerId BIGINT NULL,
    CarId BIGINT NULL,
    CONSTRAINT FK_JL_Tenants FOREIGN KEY (TenantId) REFERENCES Tenants(Id),
    CONSTRAINT FK_JL_Entry FOREIGN KEY (EntryId) REFERENCES JournalEntries(Id) ON DELETE CASCADE,
    CONSTRAINT FK_JL_Account FOREIGN KEY (AccountId) REFERENCES ChartOfAccounts(Id),
    CONSTRAINT FK_JL_Currency FOREIGN KEY (CurrencyCode) REFERENCES Currencies(Code),
    CONSTRAINT FK_JL_Cashboxes FOREIGN KEY (CashboxId) REFERENCES Cashboxes(Id),
    CONSTRAINT FK_JL_Suppliers FOREIGN KEY (SupplierId) REFERENCES Suppliers(Id),
    CONSTRAINT FK_JL_Cars FOREIGN KEY (CarId) REFERENCES Cars(Id),
    CONSTRAINT CK_JL_Side CHECK (
        (Debit >= 0 AND Credit >= 0) AND NOT (Debit > 0 AND Credit > 0)
    )
);
CREATE INDEX IX_JL_Entry ON JournalLines (EntryId, [LineNo]);
CREATE INDEX IX_JL_Account ON JournalLines (TenantId, AccountId);
CREATE INDEX IX_JL_Car ON JournalLines (CarId);

CREATE TABLE AccountingPeriods (
    -- فترات محاسبية (OD-2/OD-3): الترحيل في فترة مفتوحة + لا إقفال مزدوج
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    TenantId BIGINT NOT NULL,
    PeriodKey NVARCHAR(7) NOT NULL,             -- مثل '2026-12'
    StartDate DATE NOT NULL,
    EndDate DATE NOT NULL,
    Status INT NOT NULL DEFAULT 0,              -- 0 Open, 1 Closed
    ClosedAt DATETIME2 NULL,
    ClosedByUserId BIGINT NULL,
    RevaluationDocumentId BIGINT NULL,          -- قيد إعادة التقييم عند الإقفال (OD-2)
    CONSTRAINT FK_AP_Tenants FOREIGN KEY (TenantId) REFERENCES Tenants(Id),
    CONSTRAINT FK_AP_Reval FOREIGN KEY (RevaluationDocumentId) REFERENCES FinancialDocuments(Id),
    CONSTRAINT CK_AP_Status CHECK (Status IN (0, 1))
);
CREATE UNIQUE INDEX IX_AP_Period ON AccountingPeriods (TenantId, PeriodKey);

ALTER TABLE FinancialDocuments ADD CONSTRAINT FK_FD_Period
    FOREIGN KEY (AccountingPeriodId) REFERENCES AccountingPeriods(Id);

CREATE TABLE DocumentAttachments (
    -- مستند مؤيد (OD-3): إرفاق إلزامي لتعديلات ما بعد البيع
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    TenantId BIGINT NOT NULL,
    DocumentId BIGINT NOT NULL,
    FileUrl NVARCHAR(1000) NOT NULL,
    Description NVARCHAR(500) NULL,
    UploadedByUserId BIGINT NOT NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_DA_Tenants FOREIGN KEY (TenantId) REFERENCES Tenants(Id),
    CONSTRAINT FK_DA_Doc FOREIGN KEY (DocumentId) REFERENCES FinancialDocuments(Id)
);
CREATE INDEX IX_DA_Doc ON DocumentAttachments (DocumentId);

CREATE TABLE FxRevaluationRuns (
    -- عملية إعادة تقييم (OD-2/OD-7): معاينة ← ترحيل ← عكس/إعادة إصدار — منع تكرار الفترة
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    TenantId BIGINT NOT NULL,
    AccountingPeriodId BIGINT NOT NULL,
    ClosingDate DATE NOT NULL,
    Status INT NOT NULL DEFAULT 0,              -- 0 Preview, 1 Posted, 2 Reversed
    DocumentId BIGINT NULL,                     -- قيد Revaluation المرتبط (DocType 13)
    ReversalOfRunId BIGINT NULL,
    ReplacedByRunId BIGINT NULL,
    Notes NVARCHAR(1000) NULL,
    CreatedByUserId BIGINT NOT NULL,
    PostedAt DATETIME2 NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_FR_Tenants FOREIGN KEY (TenantId) REFERENCES Tenants(Id),
    CONSTRAINT FK_FR_Period FOREIGN KEY (AccountingPeriodId) REFERENCES AccountingPeriods(Id),
    CONSTRAINT FK_FR_Doc FOREIGN KEY (DocumentId) REFERENCES FinancialDocuments(Id),
    CONSTRAINT FK_FR_Reversal FOREIGN KEY (ReversalOfRunId) REFERENCES FxRevaluationRuns(Id),
    CONSTRAINT FK_FR_Replaced FOREIGN KEY (ReplacedByRunId) REFERENCES FxRevaluationRuns(Id),
    CONSTRAINT CK_FR_Status CHECK (Status IN (0, 1, 2))
);
CREATE UNIQUE INDEX IX_FR_PeriodPosted ON FxRevaluationRuns (AccountingPeriodId) WHERE Status = 1;
CREATE INDEX IX_FR_Tenant ON FxRevaluationRuns (TenantId, ClosingDate);

CREATE TABLE FxRevaluationRates (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    RunId BIGINT NOT NULL,
    CurrencyCode NVARCHAR(3) NOT NULL,
    ClosingRate DECIMAL(19,8) NOT NULL,
    CONSTRAINT FK_FRR_Run FOREIGN KEY (RunId) REFERENCES FxRevaluationRuns(Id) ON DELETE CASCADE,
    CONSTRAINT FK_FRR_Currency FOREIGN KEY (CurrencyCode) REFERENCES Currencies(Code)
);
CREATE UNIQUE INDEX IX_FRR_RunCcy ON FxRevaluationRates (RunId, CurrencyCode);

CREATE TABLE FxRevaluationLines (
    -- سجل نتائج إعادة التقييم الكامل (OD-7): سطر لكل بند نقدي مؤهل
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    RunId BIGINT NOT NULL,
    TenantId BIGINT NOT NULL,
    ItemType INT NOT NULL,                      -- 0 Cashbox, 1 Receivable, 2 Payable, 3 Loan, 4 Other
    ItemReferenceId BIGINT NOT NULL,            -- CashboxId أو FinancialDocuments.Id
    CurrencyCode NVARCHAR(3) NOT NULL,
    ForeignUnits DECIMAL(19,4) NOT NULL,
    BookRate DECIMAL(19,8) NOT NULL,
    BookValueFunctional DECIMAL(19,4) NOT NULL,
    ClosingRate DECIMAL(19,8) NOT NULL,
    RevaluedValueFunctional DECIMAL(19,4) NOT NULL,
    DifferenceFunctional DECIMAL(19,4) NOT NULL, -- ± — إلى فروقات العملة (P&L) عند AutoPnL
    Treatment INT NOT NULL DEFAULT 0,           -- 0 AutoPnL (قيد), 1 ExcludedManualReview (memo فقط — P-1)
    ExclusionReason NVARCHAR(500) NULL,
    Memo NVARCHAR(500) NULL,
    CONSTRAINT FK_FRL_Run FOREIGN KEY (RunId) REFERENCES FxRevaluationRuns(Id) ON DELETE CASCADE,
    CONSTRAINT FK_FRL_Tenants FOREIGN KEY (TenantId) REFERENCES Tenants(Id),
    CONSTRAINT FK_FRL_Currency FOREIGN KEY (CurrencyCode) REFERENCES Currencies(Code)
);
CREATE INDEX IX_FRL_Run ON FxRevaluationLines (RunId);
CREATE INDEX IX_FRL_Item ON FxRevaluationLines (ItemType, ItemReferenceId);

CREATE TABLE IdempotencyKeys (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    TenantId BIGINT NOT NULL,
    [Key] NVARCHAR(100) NOT NULL,
    Endpoint NVARCHAR(200) NOT NULL,
    RequestHash NVARCHAR(128) NOT NULL,
    DocumentId BIGINT NULL,
    ResponseSnapshot NVARCHAR(MAX) NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    ExpiresAt DATETIME2 NOT NULL,
    CONSTRAINT FK_IK_Tenants FOREIGN KEY (TenantId) REFERENCES Tenants(Id)
);
CREATE UNIQUE INDEX IX_IK_Key ON IdempotencyKeys (TenantId, [Key]);

CREATE TABLE DocumentCounters (
    TenantId BIGINT NOT NULL,
    DocType INT NOT NULL,
    NextNumber BIGINT NOT NULL DEFAULT 1,
    CONSTRAINT PK_DocumentCounters PRIMARY KEY (TenantId, DocType),
    CONSTRAINT FK_DC_Tenants FOREIGN KEY (TenantId) REFERENCES Tenants(Id)
);

-- ── السوق والثقة ──────────────────────────────────────────────────────────
-- (كالنسخة السابقة دون تغيير)

CREATE TABLE PublicShares (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    TenantId BIGINT NOT NULL,
    CarId BIGINT NOT NULL,
    Token NVARCHAR(100) NOT NULL,
    ContactAddress NVARCHAR(500) NULL,
    ContactsJson NVARCHAR(MAX) NULL,
    ExpiresAt DATETIME2 NULL,
    IsActive BIT NOT NULL DEFAULT 1,
    ViewsCount INT NOT NULL DEFAULT 0,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_PS_Tenants FOREIGN KEY (TenantId) REFERENCES Tenants(Id),
    CONSTRAINT FK_PS_Cars FOREIGN KEY (CarId) REFERENCES Cars(Id) ON DELETE CASCADE
);
CREATE UNIQUE INDEX IX_PS_Token ON PublicShares (Token);
CREATE INDEX IX_PS_Car ON PublicShares (CarId);

CREATE TABLE ShareViews (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ShareId BIGINT NOT NULL,
    IpAddress NVARCHAR(50) NULL,
    UserAgent NVARCHAR(500) NULL,
    ViewedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_SV_Shares FOREIGN KEY (ShareId) REFERENCES PublicShares(Id) ON DELETE CASCADE
);
CREATE INDEX IX_SV_ShareDate ON ShareViews (ShareId, ViewedAt DESC);

CREATE TABLE DealerVerifications (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    TenantId BIGINT NOT NULL,
    Status INT NOT NULL DEFAULT 1,
    Notes NVARCHAR(MAX) NULL,
    ReviewedByUserId BIGINT NULL,
    ReviewedAt DATETIME2 NULL,
    RejectionReason NVARCHAR(MAX) NULL,
    SubmittedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_DV_Tenants FOREIGN KEY (TenantId) REFERENCES Tenants(Id),
    CONSTRAINT FK_DV_Users FOREIGN KEY (ReviewedByUserId) REFERENCES Users(Id)
);
CREATE INDEX IX_DV_Status ON DealerVerifications (Status, SubmittedAt DESC);

CREATE TABLE VerificationDocuments (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    VerificationId BIGINT NOT NULL,
    DocumentType NVARCHAR(200) NOT NULL,
    FileUrl NVARCHAR(1000) NOT NULL,
    CONSTRAINT FK_VDoc_Verifications FOREIGN KEY (VerificationId) REFERENCES DealerVerifications(Id) ON DELETE CASCADE
);
CREATE INDEX IX_VDoc_Verification ON VerificationDocuments (VerificationId);

CREATE TABLE DealerReviews (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    TenantId BIGINT NOT NULL,
    MarketplaceUserId BIGINT NOT NULL,
    Rating INT NOT NULL,
    Comment NVARCHAR(2000) NULL,
    DealerReply NVARCHAR(2000) NULL,
    DealerRepliedAt DATETIME2 NULL,
    IsApproved BIT NOT NULL DEFAULT 1,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_DR_Tenants FOREIGN KEY (TenantId) REFERENCES Tenants(Id),
    CONSTRAINT FK_DR_Users FOREIGN KEY (MarketplaceUserId) REFERENCES Users(Id)
);
CREATE UNIQUE INDEX IX_DR_TenantBuyer ON DealerReviews (TenantId, MarketplaceUserId);
CREATE INDEX IX_DR_TenantDate ON DealerReviews (TenantId, CreatedAt DESC);

CREATE TABLE ListingReports (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    CarId BIGINT NOT NULL,
    TenantId BIGINT NOT NULL,
    Reason INT NOT NULL,
    Details NVARCHAR(2000) NULL,
    ReporterPhone NVARCHAR(50) NULL,
    ReporterEmail NVARCHAR(256) NULL,
    Status INT NOT NULL DEFAULT 0,
    ResolutionNotes NVARCHAR(MAX) NULL,
    ReviewedByUserId BIGINT NULL,
    ReviewedAt DATETIME2 NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_LR_Cars FOREIGN KEY (CarId) REFERENCES Cars(Id),
    CONSTRAINT FK_LR_Tenants FOREIGN KEY (TenantId) REFERENCES Tenants(Id),
    CONSTRAINT FK_LR_Users FOREIGN KEY (ReviewedByUserId) REFERENCES Users(Id)
);
CREATE INDEX IX_LR_Status ON ListingReports (Status, CreatedAt DESC);

CREATE TABLE MarketplaceEvents (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    TenantId BIGINT NOT NULL,
    CarId BIGINT NULL,
    EventType INT NOT NULL,
    IpAddress NVARCHAR(50) NULL,
    UserAgent NVARCHAR(500) NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_ME_Tenants FOREIGN KEY (TenantId) REFERENCES Tenants(Id),
    CONSTRAINT FK_ME_Cars FOREIGN KEY (CarId) REFERENCES Cars(Id)
);
CREATE INDEX IX_ME_TenantType ON MarketplaceEvents (TenantId, EventType, CreatedAt DESC);
CREATE INDEX IX_ME_Car ON MarketplaceEvents (CarId, CreatedAt DESC);

-- ── المنصة والفوترة ────────────────────────────────────────────────────────
-- (كالسابق مع إعادة تسمية Invoices/Payments → SubscriptionInvoices/SubscriptionPayments
--  لمنع التصادم مع مستندات الدفع المالية الجديدة)

CREATE TABLE SubscriptionPlans (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    Code NVARCHAR(50) NOT NULL,
    Name NVARCHAR(200) NOT NULL,
    IsActive BIT NOT NULL DEFAULT 1,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    UpdatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME()
);
CREATE UNIQUE INDEX IX_SP_Code ON SubscriptionPlans (Code);

CREATE TABLE SubscriptionFeatures (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    Code NVARCHAR(100) NOT NULL,
    Name NVARCHAR(200) NOT NULL,
    Type INT NOT NULL                           -- 0 Boolean, 1 NumericLimit
);
CREATE UNIQUE INDEX IX_SF_Code ON SubscriptionFeatures (Code);

CREATE TABLE PlanFeatures (
    PlanId BIGINT NOT NULL,
    FeatureId BIGINT NOT NULL,
    BooleanValue BIT NOT NULL DEFAULT 0,
    NumericValue INT NOT NULL DEFAULT 0,        -- -1 = غير محدود
    CONSTRAINT PK_PlanFeatures PRIMARY KEY (PlanId, FeatureId),
    CONSTRAINT FK_PF_Plans FOREIGN KEY (PlanId) REFERENCES SubscriptionPlans(Id) ON DELETE CASCADE,
    CONSTRAINT FK_PF_Features FOREIGN KEY (FeatureId) REFERENCES SubscriptionFeatures(Id) ON DELETE CASCADE
);

CREATE TABLE TenantSubscriptions (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    TenantId BIGINT NOT NULL,
    PlanId BIGINT NOT NULL,
    IsActive BIT NOT NULL DEFAULT 1,
    StartedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    EndedAt DATETIME2 NULL,
    CONSTRAINT FK_TS_Tenants FOREIGN KEY (TenantId) REFERENCES Tenants(Id),
    CONSTRAINT FK_TS_Plans FOREIGN KEY (PlanId) REFERENCES SubscriptionPlans(Id)
);
CREATE INDEX IX_TS_TenantActive ON TenantSubscriptions (TenantId, IsActive);

CREATE TABLE SubscriptionInvoices (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    InvoiceNumber NVARCHAR(50) NOT NULL,
    TenantId BIGINT NOT NULL,
    PlanId BIGINT NOT NULL,
    Amount DECIMAL(19,4) NOT NULL,
    Currency NVARCHAR(10) NOT NULL DEFAULT 'LYD',
    Status INT NOT NULL DEFAULT 0,              -- 0 Unpaid, 1 Paid, 2 Cancelled, 3 Refunded
    DueDate DATETIME2 NOT NULL,
    PaidAt DATETIME2 NULL,
    Notes NVARCHAR(MAX) NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    UpdatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_SInv_Tenants FOREIGN KEY (TenantId) REFERENCES Tenants(Id),
    CONSTRAINT FK_SInv_Plans FOREIGN KEY (PlanId) REFERENCES SubscriptionPlans(Id)
);
CREATE UNIQUE INDEX IX_SInv_Number ON SubscriptionInvoices (TenantId, InvoiceNumber);
CREATE INDEX IX_SInv_TenantStatus ON SubscriptionInvoices (TenantId, Status);

CREATE TABLE SubscriptionPayments (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    InvoiceId BIGINT NOT NULL,
    Method INT NOT NULL,                        -- 0 Cash, 1 BankTransfer, 2 Sadad, 3 Tadawul, 4 TadawulPay, 5 Mobimal, 6 EdfaLy
    Amount DECIMAL(19,4) NOT NULL,
    Status INT NOT NULL DEFAULT 1,              -- 0 Pending, 1 Success, 2 Failed
    TransactionReference NVARCHAR(200) NULL,
    Notes NVARCHAR(MAX) NULL,
    RecordedByUserId BIGINT NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_SPay_Invoices FOREIGN KEY (InvoiceId) REFERENCES SubscriptionInvoices(Id) ON DELETE CASCADE,
    CONSTRAINT FK_SPay_Users FOREIGN KEY (RecordedByUserId) REFERENCES Users(Id)
);
CREATE INDEX IX_SPay_Invoice ON SubscriptionPayments (InvoiceId);

-- ============================================================================
-- Views تقارير مشتقة (ليست جداول — مصادر الحقيقة تبقى الجداول أعلاه)
-- ============================================================================

-- CREATE VIEW v_CarCost AS
--   SELECT CarId, SUM(CASE WHEN IsReversed = 0 AND IsPostSale = 0 AND ComponentClass IN (0,1,2,3,4)
--                          THEN FunctionalAmount ELSE 0 END) AS LandedCost,
--                SUM(CASE WHEN IsReversed = 0 AND ComponentClass = 5
--                         THEN FunctionalAmount ELSE 0 END) AS PostSaleAdjustments
--   FROM VehicleCostComponents GROUP BY CarId;

-- CREATE VIEW v_CarCashCost AS   -- التكلفة النقدية الفعلية (OD-4): من CurrencyLots + ExchangeDealAllocations
--   ... (تقرير التخصيصات بأسعار الدفعات الفعلية + MWA عند عدم التخصيص)

-- CREATE VIEW v_FxExposure AS    -- الأرصدة الأجنبية (نقد + التزامات/مطلوبات) بقيمها الدفترية — نطاق إعادة التقييم (OD-2)

-- CREATE VIEW v_CustomerBalances AS
--   SELECT CustomerId,
--          SUM(CASE WHEN DocType = 5 AND Status = 1 THEN FunctionalAmount ELSE 0 END) AS TotalSales,
--          SUM(CASE WHEN DocType = 7 AND Status = 1 THEN FunctionalAmount ELSE 0 END) AS TotalPaid
--   FROM FinancialDocuments WHERE CustomerId IS NOT NULL GROUP BY CustomerId;

-- CREATE VIEW v_CashboxBalances AS
--   SELECT CashboxId, SUM(CASE WHEN Direction = 1 THEN Amount ELSE -Amount END) AS Balance
--   FROM CashboxEntries GROUP BY CashboxId;

-- CREATE VIEW v_SupplierBalances AS
--   SELECT SupplierId,
--          SUM(CASE WHEN DocType IN (1,2,3,4) AND Status = 1 THEN FunctionalAmount ELSE 0 END) AS TotalLiability,
--          SUM(CASE WHEN DocType = 7 AND Status = 1 THEN FunctionalAmount ELSE 0 END) AS TotalPaid
--   FROM FinancialDocuments WHERE SupplierId IS NOT NULL GROUP BY SupplierId;
