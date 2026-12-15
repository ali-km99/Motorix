/** أنواع DTOs — مطابقة لسجلات الباك (camelCase عند التسلسل). */
export type { PagedResult } from './envelope';

// ===== المصادقة (Identity) =====
export interface TokenResponse {
  accessToken: string;
  refreshToken: string;
  refreshTokenExpiry: string;
}

export interface MeResponse {
  userId: number;
  username: string;
  email: string;
  role: string;
  tenantId: number | null;
  tenantName: string | null;
  functionalCurrencyCode: string | null;
  permissions: string[];
}

// ===== السيارات (Dealer) =====
export interface CarDto {
  id: number;
  statusId: number;
  brand: string;
  model: string;
  year: number;
  exteriorColor: string | null;
  interiorColor: string | null;
  sellingPrice: number | null;
  listingCurrencyCode: string | null;
  vinNumber: string | null;
  numberOfSeats: number | null;
  transmission: string | null;
  fuelType: string | null;
  specs: string | null;
  engineSize: number | null;
  bodyType: string | null;
  bodyCondition: string | null;
  mileage: number | null;
  mileageUnit: string | null;
  condition: string | null;
  hasLicense: boolean;
  hasInsurance: boolean;
  hasCustomsClearance: boolean;
  paymentMethod: string | null;
  listingStatus: number;
  slug: string;
  publishedAt: string | null;
}

export interface CarImageDto {
  id: number;
  carId: number;
  imageUrl: string;
  isPrimary: boolean;
  sortOrder: number;
}

export interface CreateCarRequest {
  brand: string;
  model: string;
  year: number;
  statusId: number;
  exteriorColor?: string | null;
  interiorColor?: string | null;
  sellingPrice?: number | null;
  listingCurrencyCode?: string | null;
  vinNumber?: string | null;
  numberOfSeats?: number | null;
  transmission?: string | null;
  fuelType?: string | null;
  specs?: string | null;
  engineSize?: number | null;
  bodyType?: string | null;
  bodyCondition?: string | null;
  mileage?: number | null;
  mileageUnit?: string | null;
  condition?: string | null;
  hasLicense: boolean;
  hasInsurance: boolean;
  hasCustomsClearance: boolean;
  paymentMethod?: string | null;
}

export interface CarStatusItem {
  id: number;
  name: string;
}

export interface CustomerDto {
  id: number;
  name: string;
  phone: string;
  notes: string | null;
}

// ===== المستندات المالية (Finance) =====
export interface DocumentDto {
  id: number;
  docType: number;
  docNumber: string;
  docDate: string;
  status: number;
  currencyCode: string;
  originalAmount: number;
  recognitionRate: number;
  functionalAmount: number;
  accountingPeriodId: number | null;
  reversalOfId: number | null;
  replacedById: number | null;
  correctionReason: string | null;
}

// الخزائن
export interface CashboxDto {
  id: number;
  name: string;
  currencyCode: string;
  type: number;
  isActive: boolean;
  cachedBalance: number;
  mwaBookRate: number;
}

export interface CashboxEntryDto {
  id: number;
  cashboxId: number;
  documentId: number;
  direction: number;
  amount: number;
  counterEntryId: number | null;
  sequenceNo: number;
  occurredAt: string;
  notes: string | null;
}

export interface BalanceDto {
  cashboxId: number;
  currencyCode: string;
  balance: number;
  cachedBalance: number;
  asOf: string | null;
}

export interface LotDto {
  id: number;
  cashboxId: number;
  sourceDocumentId: number;
  lotDate: string;
  unitsReceived: number;
  effectiveRate: number;
  bookCostFunctional: number;
  sourceReversed: boolean;
  notes: string | null;
}

// الصرافة
export interface ExchangeDealDto {
  documentId: number;
  docNumber: string;
  docDate: string;
  status: number;
  paidCashboxId: number;
  receivedCashboxId: number;
  paidAmount: number;
  receivedAmount: number;
  effectiveRate: number;
  referenceRate: number | null;
  counterpartyName: string | null;
  counterpartyContact: string | null;
  notes: string | null;
}

// المشتريات
export interface SupplierDto {
  id: number;
  name: string;
  country: string | null;
  defaultCurrencyCode: string | null;
  contactPerson: string | null;
  phone: string | null;
  email: string | null;
  notes: string | null;
  isActive: boolean;
}

export interface SupplierBalanceDto {
  supplierId: number;
  currencyCode: string | null;
  outstandingFunctional: number;
}

export interface CustomerBalanceDto {
  customerId: number;
  outstandingFunctional: number;
}

export interface PurchaseLineDto {
  id: number;
  carId: number;
  description: string | null;
  originalAmount: number;
  recognitionRate: number;
  functionalAmount: number;
}

export interface PurchaseInvoiceDto {
  documentId: number;
  docNumber: string;
  docDate: string;
  dueDate: string | null;
  status: number;
  supplierId: number;
  currencyCode: string;
  originalAmount: number;
  recognitionRate: number;
  functionalAmount: number;
  notes: string | null;
  paidFunctional: number;
  outstandingFunctional: number;
  lines: PurchaseLineDto[];
}

export interface PaymentApplicationDto {
  id: number;
  targetDocumentId: number;
  targetInstallmentId: number | null;
  appliedOriginal: number;
  appliedFunctional: number;
  notes: string | null;
}

export interface PaymentDto {
  documentId: number;
  docNumber: string;
  docDate: string;
  status: number;
  supplierId: number;
  cashboxId: number;
  currencyCode: string;
  originalAmount: number;
  functionalAmount: number;
  notes: string | null;
  applications: PaymentApplicationDto[];
}

export interface InstallmentDto {
  id: number;
  targetDocumentId: number;
  dueDate: string;
  originalAmount: number;
  functionalAmount: number;
  paidFunctional: number;
  notes: string | null;
}

// التكاليف
export interface CostAllocationDto {
  id: number;
  carId: number;
  amount: number;
  weight: number | null;
  ratio: number | null;
  notes: string | null;
}

export interface CostDocumentDto {
  documentId: number;
  docNumber: string;
  docDate: string;
  status: number;
  costType: number;
  treatment: number;
  supplierId: number | null;
  cashboxId: number | null;
  currencyCode: string;
  originalAmount: number;
  recognitionRate: number;
  functionalAmount: number;
  notes: string | null;
  outstandingFunctional: number;
  allocations: CostAllocationDto[];
}

export interface CostComponentDto {
  id: number;
  componentType: string;
  functionalAmount: number;
  sourceDocumentId: number | null;
}

export interface CarCostReportDto {
  carId: number;
  landedCost: number;
  actualCashCost: number;
  fxBridge: number;
  allocatedCashCost: number;
  mwaConsumedCost: number;
  unpaidFunctional: number;
  components: CostComponentDto[];
}

// الصيانة والمصروفات
export interface MaintenanceCenterDto {
  id: number;
  name: string;
  phone: string | null;
  address: string | null;
  notes: string | null;
  phones?: MaintenanceCenterPhone[];
}

export interface MaintenanceCenterPhone {
  id: number;
  phone: string;
  label: string | null;
}

export interface MaintenanceOrderDto {
  documentId: number;
  docNumber: string;
  docDate: string;
  status: number;
  carId: number;
  centerId: number;
  issueDescription: string;
  treatment: number;
  currencyCode: string;
  originalAmount: number;
  recognitionRate: number;
  functionalAmount: number;
  outstandingFunctional: number;
  paymentState: string;
  notes: string | null;
}

export interface ExpenseCategoryDto {
  id: number;
  name: string;
}

export interface ExpenseDto {
  documentId: number;
  docNumber: string;
  docDate: string;
  status: number;
  categoryId: number;
  categoryName: string;
  description: string | null;
  supplierId: number | null;
  cashboxId: number | null;
  currencyCode: string;
  originalAmount: number;
  recognitionRate: number;
  functionalAmount: number;
  notes: string | null;
  outstandingFunctional: number;
}

// المبيعات
export interface SaleInstallmentDto {
  id: number;
  dueDate: string;
  originalAmount: number;
  functionalAmount: number;
  paidFunctional: number;
  notes: string | null;
}

export interface SaleDto {
  documentId: number;
  docNumber: string;
  docDate: string;
  status: number;
  carId: number;
  customerId: number;
  cashboxId: number | null;
  currencyCode: string;
  originalAmount: number;
  recognitionRate: number | null;
  functionalAmount: number;
  cogsSnapshot: number;
  grossProfitSnapshot: number;
  outstandingFunctional: number;
  paymentState: string;
  notes: string | null;
  installments: SaleInstallmentDto[];
}

export interface CollectionDto {
  documentId: number;
  docNumber: string;
  docDate: string;
  status: number;
  customerId: number;
  cashboxId: number;
  currencyCode: string;
  originalAmount: number;
  functionalAmount: number;
  notes: string | null;
  applications: PaymentApplicationDto[];
}

// التقارير
export interface ProfitLineDto {
  documentId: number;
  docNumber: string;
  docDate: string;
  carId: number;
  revenue: number;
  cogsSnapshot: number;
  grossProfitSnapshot: number;
  postSaleAdjustments: number;
  adjustedProfit: number;
}

export interface ProfitReportDto {
  from: string;
  to: string;
  revenue: number;
  cogsSnapshots: number;
  grossProfit: number;
  postSaleAdjustments: number;
  adjustedProfit: number;
  realizedFx: number;
  operatingExpenses: number;
  netProfit: number;
  sales: ProfitLineDto[];
}

export interface FxReportDto {
  from: string;
  to: string;
  realizedFx: number;
  unrealizedFx: number;
}

export interface PeriodDto {
  id: number;
  periodKey: string;
  status: number;
  openedAt: string;
  closedAt: string | null;
}

// ===== طلبات الإنشاء (Requests) =====
export interface CreateCashboxRequest {
  name: string;
  currencyCode: string;
  type: number;
}

export interface CashEntryRequest {
  direction: number;
  amount: number;
  rate?: number | null;
  counterAccountId: number;
  occurredAt?: string | null;
  notes?: string | null;
}

export interface TransferRequest {
  fromCashboxId: number;
  toCashboxId: number;
  amount: number;
  occurredAt?: string | null;
  notes?: string | null;
}

export interface OpeningBalanceRequest {
  cashboxId: number;
  amount: number;
  rate: number;
  occurredAt?: string | null;
  notes?: string | null;
}

export interface AccountItem {
  id: number;
  code: string;
  name: string;
  accountType: number;
  normalSide: number;
}

export interface CommissionSpec {
  amount: number;
  currencyCode?: string | null;
  paymentMethod: number;
  treatment: number;
  justification?: string | null;
}

export interface ExchangeAllocationSpec {
  carId?: number | null;
  targetDocumentId?: number | null;
  targetType: number;
  units: number;
  notes?: string | null;
}

export interface CreateExchangeDealRequest {
  paidCashboxId: number;
  receivedCashboxId: number;
  paidAmount: number;
  receivedAmount: number;
  referenceRate?: number | null;
  commission?: CommissionSpec | null;
  allocations?: ExchangeAllocationSpec[] | null;
  counterpartyName?: string | null;
  counterpartyContact?: string | null;
  notes?: string | null;
  occurredAt?: string | null;
}

export interface PurchaseLineSpec {
  carId: number;
  description?: string | null;
  originalAmount: number;
  recognitionRate?: number | null;
}

export interface CreatePurchaseInvoiceRequest {
  supplierId: number;
  currencyCode: string;
  docDate?: string | null;
  dueDate?: string | null;
  recognitionRate?: number | null;
  notes?: string | null;
  lines: PurchaseLineSpec[];
}

export interface ReplacePurchaseInvoiceRequest {
  reason: string;
  supplierId: number;
  currencyCode: string;
  docDate?: string | null;
  dueDate?: string | null;
  recognitionRate?: number | null;
  notes?: string | null;
  lines: PurchaseLineSpec[];
}

export interface CostAllocationSpec {
  carId: number;
  amount?: number | null;
  weight?: number | null;
  ratio?: number | null;
  notes?: string | null;
}

export interface UpdateCostAllocationsRequest {
  method: number;
  allocations: CostAllocationSpec[];
}

export interface CreateCostDocumentRequest {
  costType: number;
  treatment: number;
  supplierId?: number | null;
  cashboxId?: number | null;
  currencyCode: string;
  originalAmount: number;
  docDate?: string | null;
  dueDate?: string | null;
  recognitionRate?: number | null;
  notes?: string | null;
}

export interface CreateMaintenanceOrderRequest {
  carId: number;
  centerId: number;
  issueDescription: string;
  treatment: number;
  currencyCode: string;
  originalAmount: number;
  docDate?: string | null;
  dueDate?: string | null;
  recognitionRate?: number | null;
  notes?: string | null;
}

export interface CreateExpenseRequest {
  categoryId: number;
  description?: string | null;
  supplierId?: number | null;
  cashboxId?: number | null;
  currencyCode: string;
  originalAmount: number;
  docDate?: string | null;
  dueDate?: string | null;
  recognitionRate?: number | null;
  notes?: string | null;
}

export interface SaleInstallmentSpec {
  dueDate: string;
  originalAmount: number;
  notes?: string | null;
}

export interface CreateSaleRequest {
  carId: number;
  customerId: number;
  cashboxId?: number | null;
  currencyCode: string;
  originalAmount: number;
  docDate?: string | null;
  dueDate?: string | null;
  recognitionRate?: number | null;
  installments?: SaleInstallmentSpec[] | null;
  notes?: string | null;
}

export interface PaymentApplicationSpec {
  targetDocumentId: number;
  targetInstallmentId?: number | null;
  appliedOriginal: number;
  appliedFunctional: number;
  notes?: string | null;
}

export interface CreatePaymentRequest {
  supplierId: number;
  cashboxId: number;
  amount: number;
  applications?: PaymentApplicationSpec[] | null;
  occurredAt?: string | null;
  notes?: string | null;
}

export interface CreateCollectionRequest {
  customerId: number;
  cashboxId: number;
  amount: number;
  applications?: PaymentApplicationSpec[] | null;
  occurredAt?: string | null;
  notes?: string | null;
}

export interface CreateInstallmentsRequest {
  targetDocumentId: number;
  installments: SaleInstallmentSpec[];
}

export interface CreateSupplierRequest {
  name: string;
  country?: string | null;
  defaultCurrencyCode?: string | null;
  contactPerson?: string | null;
  phone?: string | null;
  email?: string | null;
  notes?: string | null;
}

export interface CreateCogsAdjustmentRequest {
  saleDocumentId: number;
  reason: string;
  attachmentUrl?: string | null;
  currencyCode: string;
  originalAmount: number;
  recognitionRate?: number | null;
  notes?: string | null;
}

// ===== السوق (Marketplace) — عقود عامة معقّمة =====
export interface PublicCarItem {
  slug: string;
  brand: string;
  model: string;
  year: number;
  exteriorColor: string | null;
  sellingPrice: number | null;
  listingCurrencyCode: string | null;
  transmission: string | null;
  fuelType: string | null;
  bodyType: string | null;
  mileage: number | null;
  mileageUnit: string | null;
  condition: string | null;
  hasLicense: boolean;
  hasInsurance: boolean;
  hasCustomsClearance: boolean;
  paymentMethod: string | null;
  imageUrl: string | null;
  publishedAt: string | null;
  viewsCount: number;
  tenantId: number;
  showroomName: string | null;
  showroomSlug: string | null;
  showroomVerified: boolean;
  showroomCity: string | null;
}

export interface PublicCarDetails {
  car: PublicCarItem;
  interiorColor: string | null;
  numberOfSeats: number | null;
  specs: string | null;
  engineSize: number | null;
  bodyCondition: string | null;
  images: string[];
  showroomPhone: string | null;
  showroomEmail: string | null;
  showroomLogoUrl: string | null;
  showroomCoverUrl: string | null;
  showroomWorkingHours: string | null;
  showroomAddress: string | null;
}

export interface PublicShowroomItem {
  tenantId: number;
  slug: string;
  name: string;
  city: string | null;
  logoUrl: string | null;
  averageRating: number;
  reviewCount: number;
  verified: boolean;
}

export interface PublicShowroomDetails {
  showroom: PublicShowroomItem;
  coverUrl: string | null;
  description: string | null;
  phone: string | null;
  email: string | null;
  address: string | null;
  workingHours: string | null;
  socialLinksJson: string | null;
  latitude: number | null;
  longitude: number | null;
}

export interface ReviewDto {
  id: number;
  rating: number;
  comment: string | null;
  dealerReply: string | null;
  dealerRepliedAt: string | null;
  createdAt: string;
}

export interface ShareDto {
  id: number;
  carId: number;
  token: string;
  path: string;
  contactAddress: string | null;
  expiresAt: string | null;
  isActive: boolean;
  viewsCount: number;
  createdAt: string;
}

export interface SharePageDto {
  sharePath: string;
  contactAddress: string | null;
  car: PublicCarDetails;
}

export interface ContactSubmission {
  name: string;
  phone: string;
  message: string;
  submittedAt: string;
}

export interface ReportDto {
  id: number;
  carId: number;
  tenantId: number;
  reason: number;
  details: string | null;
  reporterPhone: string | null;
  reporterEmail: string | null;
  status: number;
  resolutionNotes: string | null;
}

export interface VerificationDocumentDto {
  id: number;
  documentType: string;
  fileUrl: string;
}

export interface VerificationRequestDto {
  id: number;
  tenantId: number;
  status: number;
  notes: string | null;
  rejectionReason: string | null;
  submittedAt: string;
  reviewedAt: string | null;
  documents: VerificationDocumentDto[];
}

export interface MarketplaceStatsDto {
  views: number;
  contacts: number;
  whatsappClicks: number;
  shareViews: number;
  reviewsCount: number;
  averageRating: number;
  reportsTotal: number;
  reportsOpen: number;
}

// ===== طلبات السوق =====
export interface CreateReviewRequest {
  rating: number;
  comment?: string | null;
}

export interface ReplyReviewRequest {
  reply: string;
}

export interface CreateShareRequest {
  contactAddress?: string | null;
  expiresAt?: string | null;
}

export interface TrackEventRequest {
  eventType: number;
}

export interface SubmitReportRequest {
  reason: number;
  details?: string | null;
  reporterPhone?: string | null;
  reporterEmail?: string | null;
}

export interface ContactSubmissionRequest {
  name: string;
  phone: string;
  message: string;
}

export interface VerificationDocumentSpec {
  documentType: string;
  fileUrl: string;
}

export interface SubmitVerificationRequest {
  notes?: string | null;
  documents: VerificationDocumentSpec[];
}

// ===== المنصة (Platform) — إدارة النظام =====
export interface PlanDto {
  id: number;
  code: string;
  name: string;
  isActive: boolean;
}

export interface FeatureDto {
  id: number;
  code: string;
  name: string;
  type: number;
}

export interface PlanFeatureValueDto {
  featureCode: string;
  type: number;
  booleanValue: boolean;
  numericValue: number;
}

export interface SubscriptionDto {
  id: number;
  tenantId: number;
  planId: number;
  planCode: string;
  planName: string;
  isActive: boolean;
  startedAt: string;
  endedAt: string | null;
}

export interface InvoiceDto {
  id: number;
  invoiceNumber: string;
  tenantId: number;
  planId: number;
  amount: number;
  currency: string;
  status: number;
  dueDate: string;
  paidAt: string | null;
  notes: string | null;
  createdAt: string;
}

export interface PlatformPaymentDto {
  id: number;
  invoiceId: number;
  method: number;
  amount: number;
  status: number;
  transactionReference: string | null;
  notes: string | null;
  recordedByUserId: number | null;
  createdAt: string;
}

export interface PlanCountDto {
  planCode: string;
  planName: string;
  count: number;
}

export interface MarketplaceStatsSnapshot {
  shareLinks: number;
  shareViews: number;
  eventsViews: number;
  eventsContacts: number;
  eventsWhatsapp: number;
  reviewsCount: number;
  reviewsAverage: number;
  reportsTotal: number;
  reportsOpen: number;
  verificationsPending: number;
}

export interface PlatformDashboardDto {
  showroomsTotal: number;
  showroomsActive: number;
  showroomsSuspended: number;
  showroomsClosed: number;
  showroomsVerified: number;
  verificationsPending: number;
  activeSubscriptions: number;
  subscriptionsByPlan: PlanCountDto[];
  revenueTotal: number;
  invoicesUnpaidCount: number;
  invoicesUnpaidAmount: number;
  reportsTotal: number;
  reportsOpen: number;
  publishedCars: number;
  market: MarketplaceStatsSnapshot;
}

export interface ShowroomAdminItem {
  tenantId: number;
  name: string;
  slug: string;
  city: string | null;
  status: number;
  isActive: boolean;
  verificationStatus: number;
  phone: string | null;
  email: string | null;
  averageRating: number;
  reviewCount: number;
  createdAt: string;
}

export interface SetShowroomStatusRequest {
  status: number;
  isActive: boolean;
}

export interface CreatePlanRequest {
  code: string;
  name: string;
}

export interface CreateFeatureRequest {
  code: string;
  name: string;
  type: number;
}

export interface CreateInvoiceRequest {
  tenantId: number;
  planId: number;
  amount: number;
  currency: string;
  dueDate: string;
  notes?: string | null;
}

export interface RecordPaymentRequest {
  method: number;
  amount: number;
  transactionReference?: string | null;
  notes?: string | null;
}
