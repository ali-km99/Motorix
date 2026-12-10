-- ============================================================================
-- Motorix — Schema Reference (SQL Server)
-- مرجع مرئي فقط — التنفيذ الفعلي عبر EF Core Migrations.
-- 31 جدولاً في 4 وحدات: Identity / Dealer / Marketplace / Platform
-- ============================================================================

-- ── الوحدة 1: الهوية والعزل ───────────────────────────────────────────────

CREATE TABLE Tenants (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    Name NVARCHAR(200) NOT NULL,
    Slug NVARCHAR(200) NOT NULL,
    IsActive BIT NOT NULL DEFAULT 1,
    Status INT NOT NULL DEFAULT 1,            -- 0 Pending, 1 Active, 2 Suspended, 3 Rejected
    VerificationStatus INT NOT NULL DEFAULT 0, -- 0 NotSubmitted, 1 Pending, 2 Verified, 3 Rejected, 4 Suspended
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
    UpdatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME()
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
    Target NVARCHAR(256) NOT NULL,              -- email | phone
    Code NVARCHAR(10) NOT NULL,                 -- 6 digits
    Type INT NOT NULL,                          -- 0 Email, 1 Phone
    ExpiresAt DATETIME2 NOT NULL,
    Attempts INT NOT NULL DEFAULT 0,
    IsUsed BIT NOT NULL DEFAULT 0,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_VC_Users FOREIGN KEY (UserId) REFERENCES Users(Id) ON DELETE CASCADE
);
CREATE INDEX IX_VC_TargetCode ON VerificationCodes (Target, Code);

-- ── الوحدة 2: إدارة المعرض ────────────────────────────────────────────────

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
    CostPrice DECIMAL(18,2) NOT NULL,
    ShippingCost DECIMAL(18,2) NOT NULL DEFAULT 0,
    SellingPrice DECIMAL(18,2) NOT NULL,
    VinNumber NVARCHAR(100) NULL,
    NumberOfSeats INT NULL,
    Transmission NVARCHAR(50) NULL,             -- Automatic | Manual | CVT
    FuelType NVARCHAR(50) NULL,                 -- Petrol | Diesel | Hybrid | Electric
    Specs NVARCHAR(50) NULL,                    -- Korean | USA | Gulf | European | Japanese
    EngineSize DECIMAL(10,2) NULL,
    BodyType NVARCHAR(100) NULL,
    BodyCondition NVARCHAR(100) NULL,
    Mileage DECIMAL(12,2) NULL,
    MileageUnit NVARCHAR(10) NULL,              -- KM | MI
    Condition NVARCHAR(50) NULL,                -- New | Used | Like New
    HasLicense BIT NOT NULL DEFAULT 0,
    HasInsurance BIT NOT NULL DEFAULT 0,
    HasCustomsClearance BIT NOT NULL DEFAULT 0,
    PaymentMethod NVARCHAR(50) NULL,            -- Cash | Installment | Both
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
    CONSTRAINT FK_Cars_Statuses FOREIGN KEY (StatusId) REFERENCES CarStatuses(Id)
);
CREATE UNIQUE INDEX IX_Cars_Slug ON Cars (Slug);
CREATE UNIQUE INDEX IX_Cars_TenantVin ON Cars (TenantId, VinNumber) WHERE VinNumber IS NOT NULL AND IsDeleted = 0;
CREATE INDEX IX_Cars_TenantListing ON Cars (TenantId, ListingStatus, CreatedAt DESC);
CREATE INDEX IX_Cars_Marketplace ON Cars (ListingStatus, PublishedAt DESC) WHERE IsDeleted = 0;
CREATE INDEX IX_Cars_BrandModel ON Cars (TenantId, Brand, Model);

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
    Category NVARCHAR(50) NOT NULL,             -- Technology | Interior | Exterior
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

CREATE TABLE Sales (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    TenantId BIGINT NOT NULL,
    CarId BIGINT NOT NULL,
    CustomerId BIGINT NOT NULL,
    CreatedByUserId BIGINT NOT NULL,
    SoldPrice DECIMAL(18,2) NOT NULL,
    Profit DECIMAL(18,2) NOT NULL,
    SoldDate DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    Notes NVARCHAR(MAX) NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_Sales_Tenants FOREIGN KEY (TenantId) REFERENCES Tenants(Id),
    CONSTRAINT FK_Sales_Cars FOREIGN KEY (CarId) REFERENCES Cars(Id),
    CONSTRAINT FK_Sales_Customers FOREIGN KEY (CustomerId) REFERENCES Customers(Id),
    CONSTRAINT FK_Sales_Users FOREIGN KEY (CreatedByUserId) REFERENCES Users(Id)
);
CREATE UNIQUE INDEX IX_Sales_Car ON Sales (CarId);
CREATE INDEX IX_Sales_TenantDate ON Sales (TenantId, SoldDate DESC);

CREATE TABLE MaintenanceCenters (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    TenantId BIGINT NOT NULL,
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

CREATE TABLE Maintenances (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    TenantId BIGINT NOT NULL,
    CarId BIGINT NOT NULL,
    MaintenanceCenterId BIGINT NOT NULL,
    IssueDescription NVARCHAR(MAX) NOT NULL,
    RepairCost DECIMAL(18,2) NOT NULL,
    TotalPaid DECIMAL(18,2) NOT NULL DEFAULT 0,
    RemainingAmount DECIMAL(18,2) NOT NULL DEFAULT 0,
    PaymentStatus NVARCHAR(50) NOT NULL DEFAULT 'Unpaid',  -- Unpaid | PartiallyPaid | Paid
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    UpdatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_Maint_Tenants FOREIGN KEY (TenantId) REFERENCES Tenants(Id),
    CONSTRAINT FK_Maint_Cars FOREIGN KEY (CarId) REFERENCES Cars(Id),
    CONSTRAINT FK_Maint_Centers FOREIGN KEY (MaintenanceCenterId) REFERENCES MaintenanceCenters(Id)
);
CREATE INDEX IX_Maint_TenantStatus ON Maintenances (TenantId, PaymentStatus);

CREATE TABLE MaintenancePayments (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    MaintenanceId BIGINT NOT NULL,
    Amount DECIMAL(18,2) NOT NULL,
    PaymentDate DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    Notes NVARCHAR(MAX) NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_MP_Maint FOREIGN KEY (MaintenanceId) REFERENCES Maintenances(Id) ON DELETE CASCADE
);
CREATE INDEX IX_MP_Maint ON MaintenancePayments (MaintenanceId);

CREATE TABLE Transactions (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    TenantId BIGINT NOT NULL,
    Type NVARCHAR(20) NOT NULL,                 -- Income | Expense
    Amount DECIMAL(18,2) NOT NULL,
    RelatedEntity NVARCHAR(50) NOT NULL,        -- Car | Sale | Maintenance | Expense
    RelatedId BIGINT NOT NULL,
    Description NVARCHAR(500) NULL,
    Date DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_Tx_Tenants FOREIGN KEY (TenantId) REFERENCES Tenants(Id)
);
CREATE INDEX IX_Tx_TenantDate ON Transactions (TenantId, Date DESC);
CREATE INDEX IX_Tx_TenantType ON Transactions (TenantId, Type);
CREATE INDEX IX_Tx_Related ON Transactions (RelatedEntity, RelatedId);

CREATE TABLE ExpenseCategories (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    TenantId BIGINT NOT NULL,
    Name NVARCHAR(200) NOT NULL,
    CONSTRAINT FK_EC_Tenants FOREIGN KEY (TenantId) REFERENCES Tenants(Id)
);
CREATE UNIQUE INDEX IX_EC_TenantName ON ExpenseCategories (TenantId, Name);

CREATE TABLE Expenses (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    TenantId BIGINT NOT NULL,
    CategoryId BIGINT NOT NULL,
    Amount DECIMAL(18,2) NOT NULL,
    Description NVARCHAR(MAX) NULL,
    Date DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    IsDeleted BIT NOT NULL DEFAULT 0,
    DeletedAt DATETIME2 NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    UpdatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_Exp_Tenants FOREIGN KEY (TenantId) REFERENCES Tenants(Id),
    CONSTRAINT FK_Exp_Categories FOREIGN KEY (CategoryId) REFERENCES ExpenseCategories(Id)
);
CREATE INDEX IX_Exp_TenantDate ON Expenses (TenantId, Date DESC);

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
    Status INT NOT NULL DEFAULT 1,              -- 0 NotSubmitted, 1 Pending, 2 Verified, 3 Rejected, 4 Suspended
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

-- ── الوحدة 3: السوق والثقة ────────────────────────────────────────────────

CREATE TABLE DealerReviews (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    TenantId BIGINT NOT NULL,
    MarketplaceUserId BIGINT NOT NULL,
    Rating INT NOT NULL,                        -- 1..5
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
    Reason INT NOT NULL,                        -- 0 Fraud, 1 FakePrice, 2 AlreadySold, 3 IncorrectSpecs, 4 OffensiveContent
    Details NVARCHAR(2000) NULL,
    ReporterPhone NVARCHAR(50) NULL,
    ReporterEmail NVARCHAR(256) NULL,
    Status INT NOT NULL DEFAULT 0,              -- 0 Pending, 1 Investigating, 2 Resolved, 3 Dismissed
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
    EventType INT NOT NULL,                     -- 0 CarView, 1 DealerProfileView, 2 WhatsAppClick, 3 PhoneClick, 4 ShareClick
    IpAddress NVARCHAR(50) NULL,
    UserAgent NVARCHAR(500) NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_ME_Tenants FOREIGN KEY (TenantId) REFERENCES Tenants(Id),
    CONSTRAINT FK_ME_Cars FOREIGN KEY (CarId) REFERENCES Cars(Id)
);
CREATE INDEX IX_ME_TenantType ON MarketplaceEvents (TenantId, EventType, CreatedAt DESC);
CREATE INDEX IX_ME_Car ON MarketplaceEvents (CarId, CreatedAt DESC);

-- ── الوحدة 4: المنصة والفوترة ─────────────────────────────────────────────

CREATE TABLE SubscriptionPlans (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    Code NVARCHAR(50) NOT NULL,                 -- Basic | Pro | Business
    Name NVARCHAR(200) NOT NULL,
    IsActive BIT NOT NULL DEFAULT 1,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    UpdatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME()
);
CREATE UNIQUE INDEX IX_SP_Code ON SubscriptionPlans (Code);

CREATE TABLE SubscriptionFeatures (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    Code NVARCHAR(100) NOT NULL,                -- MAX_CARS | MAX_USERS | MARKETPLACE_PUBLISH | PUBLIC_SHARING | EXPENSES_MODULE | MAINTENANCE_REPORTS
    Name NVARCHAR(200) NOT NULL,
    Type INT NOT NULL                           -- 0 Boolean, 1 NumericLimit
);
CREATE UNIQUE INDEX IX_SF_Code ON SubscriptionFeatures (Code);

CREATE TABLE PlanFeatures (
    PlanId BIGINT NOT NULL,
    FeatureId BIGINT NOT NULL,
    BooleanValue BIT NOT NULL DEFAULT 0,
    NumericValue INT NOT NULL DEFAULT 0,        -- -1 = unlimited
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

CREATE TABLE Invoices (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    InvoiceNumber NVARCHAR(50) NOT NULL,
    TenantId BIGINT NOT NULL,
    PlanId BIGINT NOT NULL,
    Amount DECIMAL(18,2) NOT NULL,
    Currency NVARCHAR(10) NOT NULL DEFAULT 'LYD',
    Status INT NOT NULL DEFAULT 0,              -- 0 Unpaid, 1 Paid, 2 Cancelled, 3 Refunded
    DueDate DATETIME2 NOT NULL,
    PaidAt DATETIME2 NULL,
    Notes NVARCHAR(MAX) NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    UpdatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_Inv_Tenants FOREIGN KEY (TenantId) REFERENCES Tenants(Id),
    CONSTRAINT FK_Inv_Plans FOREIGN KEY (PlanId) REFERENCES SubscriptionPlans(Id)
);
CREATE UNIQUE INDEX IX_Inv_Number ON Invoices (InvoiceNumber);
CREATE INDEX IX_Inv_TenantStatus ON Invoices (TenantId, Status);

CREATE TABLE Payments (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    InvoiceId BIGINT NOT NULL,
    Method INT NOT NULL,                        -- 0 Cash, 1 BankTransfer, 2 Sadad, 3 Tadawul, 4 TadawulPay, 5 Mobimal, 6 EdfaLy
    Amount DECIMAL(18,2) NOT NULL,
    Status INT NOT NULL DEFAULT 1,              -- 0 Pending, 1 Success, 2 Failed
    TransactionReference NVARCHAR(200) NULL,
    Notes NVARCHAR(MAX) NULL,
    RecordedByUserId BIGINT NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_Pay_Invoices FOREIGN KEY (InvoiceId) REFERENCES Invoices(Id) ON DELETE CASCADE,
    CONSTRAINT FK_Pay_Users FOREIGN KEY (RecordedByUserId) REFERENCES Users(Id)
);
CREATE INDEX IX_Pay_Invoice ON Payments (InvoiceId);
