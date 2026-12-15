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
