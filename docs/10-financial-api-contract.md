# 10 — عقد API المالي (المرحلة 14 — أُعيدت صياغته وفق OD-6)

> **الحالة:** عقد **مطابق للمنفَّذ** — أُعيدت صياغته في المرحلة 14 (فرونت المعرض) كما نصّت DoD المرحلة: «يُعاد بصياغة API المالي في هذه المرحلة — OD-6».
> الغلاف والأخطاء موحدان (docs/04 §4 فعلياً — انظر أدناه)؛ التفاصيل الدقيقة للـ endpoints/DTOs **مكتملة** هنا ومصدرها الحقيقة `src/Modules/Motorix.Modules.Finance`.
> المرافق: [07-financial-architecture.md](07-financial-architecture.md) (القرارات) + [02-erd.md](02-erd.md) (الجداول) + [04](04-architecture-and-stack.md).

---

## 0. الغلاف الفعلي لل responses (مُصحَّح — يطابق `ApiResponse<T>`)

```json
{
  "success": true,
  "data": { },
  "error": { "code": "…", "message": "…", "details": { "field": ["…"] } },
  "traceId": "…"
}
```

- النجاح: `success=true` + `data`؛ الفشل: `success=false` + `error { code, message, details? }`.
- الأخطاء: 400 تحقق/أعمال، 403 صلاحية/خطة (رسالة ترقية مميزة للخطة)، 404، 409 تعارض حالة، 429.
- **`Idempotency-Key`** (رأس) إلزامي على كل طلب مالي يولّد أثراً؛ الفرونت يولّده UUID لكل طلب.
- الترقيم (قوائم): `page >= 1` و`pageSize` بين 1 و50 (B13)؛ الاستجابة `PagedResult { items, page, pageSize, totalCount }`.
- دورة المستند: `Draft(0) → Posted(1) → Reversed(2) / Replaced(3)`؛ لا PUT/DELETE على Posted — تصحيح بـ reverse/replace فقط (سبب إجباري).

## 0-ب. قوائم المستندات — `GET /api/v1/finance/documents` (جديدة — المرحلة 14)

الاستعلام الموحد لكل الأنواع (DocType 1–14) لشاشات الفرونت:

| المعامل | الوصف |
|---------|-------|
| `docType` | نوع المستند (1 شراء، 2 تكلفة، 3 صيانة، 4 مصروف، 5 بيع، 6 صرافة، 7 دفعة، 8 تحويل، 9 رصيد افتتاحي، 10 تعديل توزيع، 11 تعديل COGS، 12 قيد يدوي، 13 إعادة تقييم، 14 قرض) |
| `status` | 0 مسودة / 1 مرحّل / 2 معكوس / 3 مستبدل |
| `from` / `to` | نطاق تاريخ المستند (`to` حصري) |
| `search` | رقم المستند أو الملاحظات |
| `party` | `supplier` (دفعات الموردين) / `customer` (تحصيلات العملاء) — كلاهما DocType=7 |
| `page` / `pageSize` | ترقيم مقيد 1–50 |

**الصلاحية المطلوبة حسب النوع** (مطابقة لصياغة قراءات GET-by-id — المصفوفة 31 بلا توسيع):

| docType | الصلاحية |
|---------|----------|
| Expense (4) | `ExpensesView` |
| Sale (5) | `SalesView` |
| Transfer (8) / OpeningBalance (9) | `TreasuryView` |
| كل الأنواع الأخرى + بدون فلتر | `AccountingView` |

## 1. القواعد العامة لكل العمليات المالية

| القاعدة | التفصيل |
|---------|---------|
| المصادقة | JWT + صلاحية دقيقة لكل عملية؛ `TenantId` من التوكن فقط |
| منع التكرار | رأس `Idempotency-Key`؛ إعادة الإرسال = نفس الاستجابة بلا أثر جديد |
| التصحيح | `POST .../reverse` (سبب إجباري) + `POST .../replace` (بديل) — عملية ذرية واحدة |
| الترقيل | `POST .../post` — يولّد الحركات/المكوّنات/القيود في فترة مفتوحة؛ مرتين = 409 |
| التوافق | كل حقل مالٍ: `amount + currencyCode`؛ `recognitionRate` = سعر المعاملة عند الاعتراف؛ `functionalAmount` يُعاد دائماً للعرض |
| الترقيم | `docNumber` تلقائي لكل Tenant+DocType (`INV-…`/`PAY-…`/…)؛ يُعرض ولا يُدخل |

## 2. المسارات المنفَّذة فعلياً (المصدر: `src/Modules/*/Endpoints`)

### 2.1 الخزائن — `/api/v1/treasury` — `TreasuryView/TreasuryManage`
- `GET /cashboxes` · `POST /cashboxes` (اسم + عملة ثابتة + نوع 0 نقد/1 بنك) · `PATCH /cashboxes/{id}`.
- `GET /cashboxes/{id}/balance` (مشتق) · `GET /cashboxes/{id}/entries?from&to` · `GET /cashboxes/{id}/lots` (سجل اللوتات + MWA).
- `POST /cashboxes/{id}/entries` (`direction` 0 قبض/1 صرف + `counterAccountId` = حساب من شجرة الحسابات + `rate`) — الصرف برصيد غير كافٍ = **400 INSUFFICIENT_BALANCE** (داخل المعاملة ومقفل ضد التزامن).
- `POST /cashboxes/{id}/opening-balance` (`cashboxId, amount, rate`) · `POST /cashboxes/{id}/rebuild-cache`.
- `POST /transfers` (`fromCashboxId, toCashboxId, amount`) — نفس العملة فقط (بين عملتين = 400 → صرافة).

### 2.2 الصرافة — `/api/v1/finance/exchange-deals` — `ExchangeCreate` (الإنشاء) / `AccountingView` (القراءة)
- `POST` (خزينة مدفوعة ≠ مستلمة؛ `effectiveRate` محسوب؛ `referenceRate` memo اختياري؛ `commission { amount, currencyCode?, paymentMethod 0–6, treatment 0 مصروف/1 رأسمال، justification? }` — الترأيس يتطلب التبرير وتخصيص السيارات (OD-1)).
- `GET /{id}` · `POST /{id}/reverse` · `POST /{id}/allocations` (تتبع اقتصادي فقط).

### 2.3 المشتريات — `/api/v1/finance` — `PurchasesManage` (العمليات) / `AccountingView` (القراءة)
- `GET/POST /suppliers` · `PATCH /suppliers/{id}` · `GET /suppliers/{id}/balance` · `GET /customers/{id}/balance`.
- `POST /purchase-invoices` (أسطر `lines[{carId, description?, originalAmount, recognitionRate?}]` + `dueDate?`) · `GET /purchase-invoices/{id}` (بـ `paidFunctional/OutstandingFunctional`).
- `POST /purchase-invoices/{id}/post|reverse|replace`.
- `POST /payments` (دفعة مورد: `supplierId, cashboxId, amount` + `applications[{targetDocumentId, targetInstallmentId?, appliedOriginal, appliedFunctional}]` — مجموع الإسناد ≤ المستحق) · `GET /payments/{id}` · `POST /payments/{id}/reverse`.
- `POST /installments` (`targetDocumentId` + أقساط) · `GET /installments?targetDocumentId`.

### 2.4 التكاليف — `/api/v1/finance` — `CostsManage` (العمليات) / `AccountingView` (القراءة)
- `POST /cost-documents` (`costType` 0 شحن/1 جمارك/2 رسوم/3 أخرى + `treatment` 0 رأسمالي/1 تشغيلي + عملة/مبلغ + `supplierId?`/`cashboxId?`).
- `PUT /cost-documents/{id}/allocations` (`method` 0 يدوي..6 نسبة يدوية + `allocations[{carId, amount?, weight?, ratio?}]` — **المجموع = المستند** (BR-A2) قبل الترحيل).
- `POST /cost-documents/{id}/post|reverse` · `POST /allocation-adjustments` (دلتا ± بلا حركات خزينة).
- `GET /cars/{id}/cost` → `CarCostReportDto` (**رقمان**: `landedCost` + `actualCashCost` + `fxBridge` + المكوّنات — OD-4).

### 2.5 الصيانة والمصروفات — `CostsManage` للصيانة و`ExpensesCreate/Edit/View` للمصروفات
- `GET/POST /maintenance-centers` · `GET /maintenance-centers/{id}`.
- `POST /maintenance-orders` (`treatment` — الراسمالي قبل البيع فقط 400 بعده) · `GET /maintenance-orders/{id}` · `POST /maintenance-orders/{id}/post|reverse`.
- `GET/POST /expense-categories` · `POST /expenses` · `GET /expenses/{id}` · `POST /expenses/{id}/post|reverse`.

### 2.6 المبيعات — `SalesCreate` (العمليات) / `SalesView` (القراءة) + `CogsAdjust`
- `POST /sales` (`carId, customerId, cashboxId?, currencyCode, originalAmount` + `installments?`) — **snapshot** `cogsSnapshot/grossProfitSnapshot` عند الترحيل لا يتحرك بعده.
- `GET /sales/{id}` · `POST /sales/{id}/post|reverse`.
- `POST /collections` (تحصيل عميل + `applications` إسناد على بيع/قسط) · `GET /collections/{id}` · `POST /collections/{id}/reverse`.
- `POST /cogs-adjustments` — **الشروط الستة (OD-3)**: سبب + مرفق (`attachmentUrl`) + صلاحية `CogsAdjust` + فترة مفتوحة + لا تعديل snapshot + Audit Trail · `GET /cogs-adjustments/{id}`.

### 2.7 التقارير والفترات — `AccountingView` + `PeriodClose` للإقفال
- `GET /reports/profit?from&to` → `ProfitReportDto` (إيراد/COGS/ربح إجمالي/تعديلات ما بعد البيع/ربح معدَّل/فروقات محققة/مصروفات/صافي + تفاصيل المبيعات).
- `GET /reports/cash-cost?carId` (التقرير المزدوج) · `GET /reports/fx?from&to` (محقق/غير محقق).
- `GET /api/v1/finance/periods` · `POST /api/v1/finance/periods/{key}/close` — الإقفال يتطلب **`PeriodClose` حصراً** (قرار 1/ملحق 9)؛ لا إقفال مزدوج (409).
- `GET /api/v1/finance/documents/{id}` (الوثيقة) + `/effects` (حركات الخزائن + القيود — قراءة محاسبية).

### 2.8 مرجعيات للشاشات (قراءة)
- `GET /api/v1/finance/accounts` (`AccountingView`) — شجرة الحسابات النشطة (`id, code, name`) للحساب المقابل في الحركات.
- `GET /api/v1/cars/statuses` (`CarsView`) — حالات السيارات المرجعية.

## 3. مصفوفة الصلاحيات (المالية — ضمن 31)

| الصلاحية | العمليات |
|----------|----------|
| `TreasuryView` / `TreasuryManage` | كشوف الخزائن / إدخال-إخراج-تحويل-رصيد افتتاحي |
| `ExchangeCreate` | إنشاء الصرافة + التخصيصات |
| `PurchasesManage` | موردون + فواتير شراء + دفعات + أقساط (عمليات) |
| `CostsManage` | مستندات التكلفة + التوزيع + التعديلات + الصيانة |
| `ExpensesCreate/Edit/Delete/View` | المصروفات التشغيلية |
| `SalesCreate` / `SalesView` | بيع + تحصيل / قراءة المبيعات |
| `CogsAdjust` | تعديلات ما بعد البيع فقط (OD-3) |
| `AccountingView` | القيود + التقارير + قراءات المستندات المالية |
| `PeriodClose` | إقفال الفترات |

> مالك المعرض يتجاوزها كلها؛ `Staff` بالحصص الممنوحة فقط. **ملاحظة توثيقية:** قراءات المستندات المالية (`GET purchase-invoices/{id}` إلخ) منفَّذة بـ `AccountingView` (ليس بصلاحيات الكتابة) — وهذا ما يعكسه العقد هنا.

## 4. أخطاء مالية محددة (ضمن الغلاف الموحد)

| الحالة | HTTP | الكود/الملاحظة |
|--------|------|----------------|
| محاولة تعديل/حذف مستند مرحّل | 409 | عكس/بديل فقط |
| ترحيل مكرر / عكس مكرر | 409 | BR-R2 |
| مجموع توزيع ≠ مبلغ المستند | 400 | BR-A2 |
| تحويل بين عملتين | 400 | BR-X4 → صرافة |
| إسناد دفعة > المستحق | 400 | BR-D1 |
| ترحيل في فترة مغلقة / إقفال مزدوج | 409 | BR-P1/P2 |
| صرف/تحويل برصيد غير كافٍ | 400 | `INSUFFICIENT_BALANCE` (آمن ضد التزامن) |
| ترأيس عمولة بلا تخصيص/تبرير | 400 | OD-1 |
| تعديل بعد بيع بشروط ناقصة | 403/400 | OD-3 |
| إعادة إرسال بلا `Idempotency-Key` | 400 | القاعدة العامة |
| جسم طلب غير صالح (JSON تالف/ربط فشل) | 400 | `VALIDATION_ERROR` — وليس 500 |
| pageSize خارج 1–50 | 400 | B13 |

## 5. فجوات معروفة (تُسد في مراحل لاحقة)
- لا `GET` لقائمة صور السيارة (الإضافة/الحذف فقط) — الفرونت يعرض المضاف في الجلسة.
- الأقساط لا تُحذف فردياً؛ والتعديل وفق دورة المستند.
- عمليات الصرافة لا تملك `post` منفصلة (تُرحَّل ضمن الإنشاء) — كما هو منفَّذ.
