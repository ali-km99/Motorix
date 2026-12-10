# 10 — عقد API المالي المبدئي (Deliverable OD-6 — Initial Financial API Contract)

> **الحالة:** عقد مبدئي ضمن التصميم — العمليات والحالات والصلاحيات وقواعد الترحيل/العكس/منع التكرار.
> **قيد ملزم:** تفصيل Endpoints وDTOs يُستكمل **قبل بدء تنفيذ الباك اند** (لا يُعتبر هذا الملف كافياً للتنفيذ).
> المرافق: [07-financial-architecture.md](07-financial-architecture.md) (القرارات) + [02-erd.md](02-erd.md) (الجداول) + [04](04-architecture-and-stack.md) (الغلاف الموحد والأخطاء).

---

## 1. القواعد العامة لكل العمليات المالية

| القاعدة | التفصيل |
|---------|---------|
| الغلاف | `{ success, message, data }` + أخطاء موحدة (400 تحقق/أعمال، 403 صلاحية/خطة، 404، 409 تعارض حالة، 429) — مفاتيح camelCase |
| المصادقة | JWT + صلاحية دقيقة لكل عملية (أدناه)؛ `TenantId` من التوكن فقط |
| **منع التكرار** | رأس `Idempotency-Key` **إلزامي** على كل طلب يولّد أثراً مالياً (POST ترحيل/إنشاء مستند/حركة)؛ إعادة الإرسال = نفس الاستجابة بلا أثر جديد |
| دورة المستند | `Draft → Posted → Reversed / (Reversed + Replacement)`؛ **لا PUT/DELETE على Posted** |
| التصحيح | `POST /documents/{id}/reverse` (سبب إجباري) + `POST /documents/{id}/replace` (بديل) — معاملة ذرية واحدة |
| الترقيل | `POST /documents/{id}/post` — يولّد الحركات/المكوّنات/القيود في فترة مفتوحة؛ مرتين = 409 |
| التوافق | كل حقل مالٍ: `amount + currencyCode`؛ `recognitionRate` = سعر المعاملة عند الاعتراف؛ `functionalAmount` يُعاد دائماً للعرض |
| الترقيم | `docNumber` تلقائي لكل Tenant+DocType؛ يُعرض ولا يُدخل |

---

## 2. الموارد والعمليات

### 2.1 الخزائن والحركة (Treasury) — صلاحية `TreasuryView/TreasuryManage`

| العملية | Endpoint المبدئي | الحالة/القواعد |
|---------|------------------|----------------|
| إنشاء/تعديل/تعطيل خزينة | `POST/PATCH /treasury/cashboxes` | العملة ثابتة بعد الإنشاء؛ أسماء متعددة بنفس العملة مسموحة |
| إدخال/إخراج (قبض/صرف) | `POST /treasury/cashboxes/{id}/entries` | ينشئ مستند + حركة؛ `Amount > 0` + `Direction` |
| رصيد افتتاحي | `POST /treasury/opening-balances` | مستند `OpeningBalance` + لوت لكل عملة |
| تحويل بين خزائنتين | `POST /treasury/transfers` | نفس العملة فقط (بين عملتين = 400 → استخدم صرافة)؛ حركتان مرتبطتان |
| كشف حساب الخزينة | `GET /treasury/cashboxes/{id}/entries?from&to` | رصيد حالي/بتاريخ — مشتق |
| سجل اللوتات + MWA | `GET /treasury/cashboxes/{id}/lots` | المصدر/التاريخ/السعر لكل دفقة + `mwaBookRate` |

### 2.2 الصرافة (Exchange) — صلاحية `ExchangeCreate`

| العملية | Endpoint المبدئي | الحالة/القواعد |
|---------|------------------|----------------|
| إنشاء/ترحيل/عكس صرافة | `POST /finance/exchange-deals` (+`/post`, `/reverse`) | خزينة مدفوعة ≠ مستلمة؛ `effectiveRate` محسوب؛ `referenceRate` اختياري (memo) |
| العمولة | ضمن العقد | `commissionTreatment = expense` (افتراضي) أو `capitalizeToVehicles` **يتطلب** `capitalizeJustification` + تخصيص سيارة/سيارات (400 بغيرها) |
| تخصيص للسيارات/الالتزامات | `POST /finance/exchange-deals/{id}/allocations` | **تتبع اقتصادي فقط** — لا يغير أي مكوّن تكلفة (409 إن حاول النظام إنشاء تكلفة) |

### 2.3 المشتريات والموردون (Purchases) — صلاحية `PurchasesManage`

| العملية | Endpoint المبدئي | الحالة/القواعد |
|---------|------------------|----------------|
| مورد CRUD | `/finance/suppliers` | بيانات مرجعية |
| فاتورة شراء (مسودة) | `POST /finance/purchase-invoices` | أسطر (سيارة/سطر) + `dueDate` + `recognitionRate` (سعر المعاملة — قابل للتجاوز الموثق) |
| ترحيل/عكس/بديل | `/post`, `/reverse`, `/replace` | الترحيل يولّد مكوّنات `PurchaseBase` + التزام المورد |
| دفعة مورد | `POST /finance/payments` | نوع `payment` + `direction=out`؛ إسناد: `applications[]` (مستند أو **قسط** `targetInstallmentId`) — مجموع الإسناد ≤ المستحق (400) |
| أقساط | `POST /finance/installments` (على مستند) | `dueDate` + مبلغ لكل قسط (OD-5) |
| كشف مورد/عميل | `GET /finance/suppliers/{id}/balance`, `/finance/customers/{id}/balance` | مشتق: التزامات − إسندات |

### 2.4 التكاليف والتوزيع (Costs) — صلاحية `CostsManage`

| العملية | Endpoint المبدئي | الحالة/القواعد |
|---------|------------------|----------------|
| مستند تكلفة | `POST /finance/cost-documents` | نوع (شحن/جمارك/…) + `treatment` (رأأسمالي/تشغيلي) + عملة + سعر معاملة |
| توزيع على السيارات | `PUT /finance/cost-documents/{id}/allocations` (قبل الترحيل) | 7 طرق؛ صفر مسموح؛ المجموع = المستند بالعملتين (400 بخلافه — أكبر باقٍ للتقريب) |
| ترحيل | `/post` | يولّد `AllocatedCost` مكوّنات + التزام/نقد |
| تعديل توزيع بعد الترحيل | `POST /finance/allocation-adjustments` | مستند `AllocationAdjustment` بدلتا ± (المجموع صفر) — **صفر حركات خزينة** (أي محاولة حركة = 409) |
| تقرير تكلفة سيارة | `GET /finance/cars/{id}/cost` | **رقمان**: `landedCost` (محاسبي) + `actualCashCost` (نقدي فعلي) + `fxBridge` (OD-4) |

### 2.5 الصيانة والمصروفات — صلاحيات `CostsManage`/`ExpensesManage`

| العملية | Endpoint المبدئي | القواعد |
|---------|------------------|---------|
| أمر صيانة | `POST /finance/maintenance-orders` | `treatment = expense` (افتراضي) أو `capitalize` (قبل البيع فقط — 400 بعد البيع) |
| دفعة صيانة | `POST /finance/payments` (إسناد لأمر الصيانة) | **لا تُنشئ تكلفة** |
| مصروف تشغيلي | `POST /finance/expenses` | تصنيف + مبلغ/عملة — لا يدخل LandedCost |

### 2.5-ب القروض والالتزامات النقدية (نطاق أدنى — OD-7) — صلاحية `PurchasesManage`/`TreasuryManage`

| العملية | Endpoint المبدئي | القواعد |
|---------|------------------|---------|
| تسجيل قرض/التزام نقدي | `POST /finance/loans` | مستند `Loan` (طرف + مبلغ + عملة + استحقاق) — بلا جدولة فوائد (خارج النطاق — P-2) |
| تسديد | `POST /finance/payments` (إسناد للقرض) | عبر محرك الدفع الموحّد |
| الرصيد المفتوح | `GET /finance/loans/{id}/balance` | **بند نقدي يُعاد تقييمه** ضمن عملية الإقفال |

### 2.6 المبيعات وCOGS والأقساط — صلاحية `SalesManage` + `CogsAdjust` للتعديلات

| العملية | Endpoint المبدئي | القواعد |
|---------|------------------|---------|
| بيع | `POST /finance/sales` | snapshot `cogs` + `grossProfit` عند الترحيل — لا يتحرك بعده |
| تحصيل | `POST /finance/payments` (direction=in + إسناد للبيع/القسط) | رصيد العميل مشتق |
| تكلفة بعد البيع | `POST /finance/cogs-adjustments` | **ستة شروط إلزامية (OD-3)**: سبب + مرفق (multipart أو رابط) + صلاحية `CogsAdjust` + فترة مفتوحة + لا تعديل snapshot + Audit Trail |
| تقارير | `GET /finance/reports/profit`, `/reports/cash-cost`, `/reports/fx` | الربح المحاسبي + «ربح معدَّل» + التقرير المزدوج |

### 2.7 المحاسبة والفترات — صلاحية `AccountingView` (+ إدارية للإقفال)

| العملية | Endpoint المبدئي | القواعد |
|---------|------------------|---------|
| قيود | `GET /finance/journals?documentId` | للقراءة فقط — لا إنشاء/تعديل يدوي إلا `manualJournal` بصلاحية |
| فترات | `GET/POST /finance/periods`, `POST /finance/periods/{key}/close` | لا إقفال مزدوج (409)؛ الإقفال يمنع الترحيل في الفترة (409) |
| إعادة التقييم | `POST /finance/revaluation/preview` ثم `/post`، `/reverse`, `/replace` | **النطاق (OD-7): كل البنود النقدية (أصول والتزامات)** — خزائن + AR + AP (شراء/شحن/جمارك/مصروفات) + قروض؛ **المخزون والدفعات المقدمة مستثناة** (IAS 21). المدخلات: تاريخ الإقفال + سعر إقفال لكل عملة؛ المخرجات: معاينة الفروقات ← قيود متوازنة + **سجل نتائج كامل** (`revaluation-runs/{id}/lines`)؛ منع تكرار الفترة (409)؛ تصحيح = reverse + replace وفق قواعد الفترات |

---

## 3. مصفوفة الصلاحيات (مالية)

| الصلاحية | العمليات |
|----------|----------|
| `TreasuryView` / `TreasuryManage` | كشوف الخزائن / إدخال-إخراج-تحويل-رصيد افتتاحي |
| `ExchangeCreate` | عمليات الصرافة + التخصيصات |
| `PurchasesManage` | موردون + فواتير شراء + دفعات + أقساط |
| `CostsManage` | مستندات التكلفة + التوزيع + التعديلات + الصيانة |
| `ExpensesManage` | المصروفات التشغيلية |
| `SalesManage` | بيع + تحصيل |
| `CogsAdjust` | تعديلات ما بعد البيع فقط (OD-3) |
| `AccountingView` | القيود + التقارير المالية |
| `PeriodClose` | إقفال الفترات + إعادة التقييم (OD-2) |

> مالك المعرض يتجاوزها كلها؛ `Staff` بالحصص الممنوحة فقط.

---

## 4. أخطاء مالية محددة (ضمن الغلاف الموحد)

| الحالة | HTTP | مثال |
|--------|------|------|
| محاولة تعديل/حذف مستند مرحّل | 409 | عكس/بديل فقط |
| ترحيل مكرر / عكس مكرر | 409 | BR-R2 |
| مجموع توزيع ≠ مبلغ المستند | 400 | BR-A2 |
| تحويل بين عملتين | 400 | BR-X4 |
| إسناد دفعة > المستحق | 400 | BR-D1 |
| ترحيل في فترة مغلقة / إقفال مزدوج | 409 | BR-P1/P2 |
| ترأيس عمولة بلا تخصيص/تبرير | 400 | OD-1 |
| تعديل بعد بيع بشروط ناقصة | 403/400 | OD-3 |
| إعادة إرسال بلا `Idempotency-Key` | 400 | القاعدة العامة |
