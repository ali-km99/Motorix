# 09 — تقرير التغيير النهائي (Deliverable G — Final Change Report)

> مهمة: إعادة التصميم المالي وتحديث جميع ملفات الوثائق — 10 ديسمبر 2026.
> نطاق مُحترم: **وثائق وتصميم فقط** — لا كود، لا EF Core، لا Migrations، لا تشغيل SQL على قاعدة حقيقية.

---

## 1. الملفات التي عُدّلت فعلياً (في مكانها)

| الملف | التغيير |
|-------|---------|
| `docs/02-erd.md` | **إعادة كتابة كاملة**: 49 جدولاً (بدل 32 — ثم 51 بعد اعتماد OD — الملحق أدناه)، مخططات Mermaid جديدة، قاموس بيانات، قواعد عمل مالية (BR-C/X/A/R/T)، فهارس |
| `docs/schema.sql` | **إعادة كتابة كاملة**: DDL مطابق للـ ERD الجديد — أعمدة مالية `decimal(19,4)/(19,8)`، دورة مستندات، قيود CHECK وFK، Views مشتقة |
| `docs/03-implementation-phases.md` | **إعادة تنظيم**: 18 مرحلة (0–17) بدل 14 — مراحل مالية جديدة (2/4/5/6) + بوابات اختبارات محاسبية لكل مرحلة + جدول «ماذا تغيّر» |
| `docs/01-project-plan.md` | إضافة §3.3 الوحدة المالية؛ تحديث الأعمدة المالية (بيعت/صيانة/مصروفات/معاملات) |
| `docs/04-architecture-and-stack.md` | إضافة وحدة `Modules/Finance`؛ الصلاحيات المالية |
| `docs/05-fixes-vs-legacy.md` | تحديث قرار `Transactions` (محذوف → مصادر حقيقة مفصّلة)؛ GAP-06/12 (تصحيح بدورة عكس/بديل)؛ إصلاحات معمارية جديدة |
| `docs/README.md` | فهرس محدَّث + حالة المراجعة + Open Decisions |
| `README.md` (جذر) | فهرس محدَّث |

## 2. الملفات التي أُضيفت

| الملف | التسليم |
|-------|---------|
| `docs/06-design-audit.md` | **A** — تدقيق التصميم |
| `docs/07-financial-architecture.md` | **B** — القرارات المعمارية والمالية |
| `docs/08-scenario-validation.md` | **F** — 42 سيناريو بالتحقق المحاسبي |
| `docs/09-change-report.md` | **G** — هذا التقرير |

## 3. الملفات التي لم تعد مطلوبة / غير موجودة أصلاً

| الملف | الحالة |
|-------|--------|
| جدول `Transactions` (التصميم) | **محذوف من التصميم** (كان في 02/schema) — بديل: CashboxEntries + VehicleCostComponents + JournalLines |
| `guide.md` | **غير موجود في المستودع** أصلاً (كان مصدراً مرفوعاً في محادثة سابقة) — عقده المالي القديم متجاوز؛ إعادة بصياغة العقد عند مرحلة الواجهات (OD-6) |
| `README (1).md` (فرونت) | غير موجود في المستودع — لا إجراء |
| Business Rules / API Design / Test Plan / Backlog كملفات منفصلة | غير موجودة — أدوارها الآن في 02 §9 (قواعد)، 07 §12 (خريطة الترحيل = عقد)، 08 (اختبارات)، 03 (خطة/مهام) |
| ملفات V2/New/Final إضافية | **لم تُنشأ** — التحديث تم في مكانه؛ أُضيفت 4 ملفات فقط لأربعة تسليمات صريحة (A/B/F/G) |

## 4. التغييرات الأساسية في ERD

| البند | القديم | الجديد |
|-------|--------|--------|
| عدد الجداول | 32 | **49** |
| تكلفة السيارة | `Cars.CostPrice/ShippingCost` | `VehicleCostComponents` (دفتر مكوّنات) |
| المال | `Transactions` + `decimal(18,2)` عملة ضمنية | `FinancialDocuments` (13 نوعاً) + خزائن + لوتات + قيود + `decimal(19,4/8)` + `Currencies` |
| الخزائن/الصرافة | لا يوجد | `Cashboxes, CashboxEntries, CurrencyLots, ExchangeDealDetails/Allocations` (بعد OD-4: اللوتات = سجل واردات MWA) |
| المشتريات | لا يوجد | `Suppliers, PurchaseLines, PaymentApplications` |
| التكاليف المشتركة | لا يوجد | `CostAllocations` (7 طرق + صفر مسموح + AllocationAdjustment) |
| الصيانة | `Maintenances` (كلها تكلفة) | `MaintenanceDetails` (Capitalize/Expense) عبر مستندات |
| المبيعات | `Sales.Profit` محسوب | `SaleDetails` (COGS snapshot) + `CogsAdjustment` |
| الفوترة | `Invoices/Payments` | `SubscriptionInvoices/SubscriptionPayments` (منع تصادم) |
| دورة المستندات | لا يوجد | Draft/Posted/Reversed/Replaced + ReversalOfId/ReplacedById + IdempotencyKeys + DocumentCounters |
| المحاسبة | لا يوجد | `ChartOfAccounts + JournalEntries + JournalLines` (مولَّد متوازن) |
| العملة | ضمنية LYD | `Tenants.FunctionalCurrencyCode` + عملة صريحة لكل مبلغ |

## 5. أهم القرارات المتخذة (مفصلة في 07)

1. **قيمة اللوت**: إسناد صريحي عند التخصيص + FIFO تلقائياً (MWA مرفوض كأساسي — يفقد شرط التتبع).
2. **ربط الصرافة بالسيارة = تتبع فقط** — لا يضاف شيء لتكلفة السيارة (منع الازدواج).
3. **رأس مستند موحد** `FinancialDocuments` + جداول تفصيل (بدل جدول لكل نوع) — لسلامة مفاتيح الدفع/القيود/التتبع.
4. **الرصيد مشتق من الحركات** دائماً (cache اختياري ليس مصدراً).
5. **التحويل بين عملتين = صرافة** (ممنوع هيكلياً كتحويل).
6. **تعديل التوزيع بعد الترحيل** = مستند `AllocationAdjustment` بدلتا صفراء — صفر حركة نقدية.
7. **COGS snapshot تاريخي** + تكاليف ما بعد البيع بـ `CogsAdjustment` منفصل.
8. **`Transactions` محذوف** — مصادر الحقيقة معلنة صراحة (07 §9.2).
9. **الدقة**: decimal فقط، حساب في C#، أكبر باقٍ للتقريب، MinorUnits للعرض.

## 6. مقارنة الخطة القديمة بالجديدة

| | القديمة (14 مرحلة) | الجديدة (18 مرحلة) |
|--|---------------------|---------------------|
| المال | متأخر (مراحل 3–5، «Transactions») | **مبكر ومركزي** (نواة مالية في المرحلة 2 ثم صرافة/مشتريات/تكاليف) |
| الاعتماديات | خطية عامة | مالية صريحة: خزائن ← صرافة ← مشتريات ← تكاليف ← COGS/بيع |
| اختبارات القبول | DoD عامة | **بوابة محاسبية لكل مرحلة** + حزمة 42 سيناريو في 17 |
| الفرونت | 3 مراحل | 3 مراحل (فرونت المعرض أكبر — شاشات مالية) |

## 7. تأكيد التوافق

- ✅ `02-erd.md` ↔ `schema.sql`: نفس الجداول (51 آنذاك — الحالة النهائية 55 بعد OD-7) والأعمدة والقيود (أي اختلاف = خطأ يُبلَّغ).
- ✅ `01` و`03` و`04` و`05` و`README`s: تشير كلها إلى النموذج المالي نفسه (لا `Transactions`، لا `CostPrice`).
- ✅ `08` يغطي السيناريوهات الـ28 الإلزامية حرفياً + 14 إضافية، وكلها مربوطة بمراحل `03`.
- ✅ لا تعريفان مختلفان لمفهوم مالي: المصطلحات موحدة في 07 §0.

## 8. القرارات التي لا تُحسم دون موافقتك (Open Decisions — آنذاك؛ ✅ حُسمت كلها في الملحقات 1–3)

**OD-1 … OD-6** — كانت في [07 §13](07-financial-architecture.md) آنذاك. ✅ **اعتمدت كلها لاحقاً** (الملحقات 1–3).


---

# 📌 ملحق — جولة اعتماد القرارات المفتوحة (10 ديسمبر 2026)

اعتمدت الإدارة قرارات **OD-1 … OD-6** (نصّها الكامل: 07 §13). أُدمجت في التصميم والوثائق كما يلي:

## الملفات المعدَّلة في هذه الجولة

| الملف | ما تغيّر |
|-------|----------|
| `07-financial-architecture.md` | §0 مفاهيم (فرق السعر المضمن/التكلفة النقدية الفعلية)، §3.3 معاداة كاملة (MWA موحد + سجل لوتات — قرار OD-4)، §4 سعر المعاملة عند الاعتراف، §8 (صيغة + **التقرير المزدوج والجسر** + شروط OD-3 الستة)، §9 (فترات محاسبية + التزام إعادة التقييم OD-2)، §12 خريطة الترحيل، §13 (جدول القرارات المعتمدة + الأثر DB/خدمات/قواعد/اختبارات)، §14 (OD-7 مفتوح) |
| `02-erd.md` | **51 جدولاً**: `CurrencyLots` = سجل واردات (MWA)، إسقاط `CashboxLotMovements`، `Cashboxes.MwaBookRate`، `FinancialDocuments.DueDate/AccountingPeriodId`، `PaymentApplications.TargetInstallmentId`، `ExchangeDealDetails.CapitalizeJustification`، **جداول جديدة**: `AccountingPeriods`, `InstallmentSchedules`, `DocumentAttachments` — قواعد BR-X6/7/8, BR-C6, BR-P1..3, BR-R6, BR-D1..2 |
| `schema.sql` | DDL مطابق (51 جدولاً + قيود/فهارس/Views محدَّثة: `v_CarCashCost`, `v_FxExposure`, `v_CustomerBalances`) |
| `03-implementation-phases.md` | مراحل 2/4/5/9 محدَّثة + **9-ب (إعادة التقييم — مؤجلة عمداً)** + بوابات SC محدَّثة |
| `08-scenario-validation.md` | SC-30/31 معاداة (MWA/OD-1) + **سيناريوهات SC-43…49** (فرق عملة محقق، إقفال، OD-3، أقساط، الجسر، منع إقفال مزدوج، memo فرق السعر) |
| `docs/README.md` + `README.md` | حالة القرارات + الفهارس |

## الملفات المضافة

| الملف | السبب |
|-------|-------|
| `10-financial-api-contract.md` | **OD-6**: عقد API مالي مبدئي (عمليات + حالات + صلاحيات + قواعد ترحيل/عكس/منع تكرار) |

## القرارات المتبقية آنذاك (✅ حُسمت في الملحقين 2–3)

| # | القرار | التوصية |
|---|--------|---------|
| **OD-7** | نطاق إعادة التقييم: التزامات/مطلوبات أجنبية أم النقد فقط | كل الأرصدة النقدية (نقد + التزامات/مطلوبات أجنبية) وفق IAS 21 — المخزون مستثنى قطعاً |

## تأكيد التوافق بعد الدمج

- ✅ لا تضارب: التكلفة المحاسبية (سعر المعاملة) ↔ النقدية الفعلية (اللوتات/التخصيصات) يتقاطعان عبر **جسر فروقات العملة** (07 §8.3 + SC-47).
- ✅ العمولة لا تُسجَّل مرتين، وفرق السعر المضمن memo فقط (BR-X6/7 + SC-31/49).
- ✅ 02 ↔ schema: **51 جدولاً متطابقة آنذاك** (الحالة النهائية: **55** — ملحق 2).
- ✅ 03/08/10 تشير كلها للقرارات المعتمدة نفسها.
- ✅ لا كود ولا Migrations — التحديث وثائقي/تصميمي فقط.


---

# 📌 ملحق 2 — اعتماد OD-7 واكتمال القرارات (10 ديسمبر 2026)

## OD-7 المعتمد

**نطاق إعادة التقييم = جميع البنود النقدية (Monetary Items) المقومة بعملات أجنبية — أصولاً والتزامات** (وليس أرصدة الخزائن فقط): خزائن + مطلوبات عملاء + التزامات موردين غير مسددة + التزامات شحن/جمارك/مصروفات + قروض والتزامات نقدية أخرى. التصنيف وفق **IAS 21**؛ **البنود غير النقدية** (مخزون السيارات، الدفعات المقدمة مقابل سيارات/خدمات) **لا تُعاد تقييمها**. المثال الإلزامي (20,000,000 KRW غير مسدد) مثبت في التصميم واختبار SC-50. المتطلبات السبعة (تاريخ/سعر إقفال لكل عملة، أصول+التزامات، معاينة، قيود، منع تكرار، سجل نتائج كامل، عكس/إعادة إصدار) كلها في التصميم.

## الملفات المعدَّلة في هذه الجولة

| الملف | ما تغيّر |
|-------|----------|
| `07-financial-architecture.md` | نطاق إعادة التقييم الكامل + جدول نقدي/غير نقدي + المثال الإلزامي + المتطلبات السبعة؛ OD-7 منقول للقرارات المعتمدة (§13)؛ §14 كانت نقطتين تفسيريتين آنذاك (✅ أُغلقتا في ملحق 3) |
| `02-erd.md` | **55 جدولاً**: +`FxRevaluationRuns`, `FxRevaluationRates`, `FxRevaluationLines` (سجل النتائج) +`LoanDetails` (DocType=Loan=14)؛ BR-P3 موسعة + BR-P4/P5 |
| `schema.sql` | DDL مطابق (55 جدولاً — فهارس/قيود جديدة) |
| `03-implementation-phases.md` | المرحلة 9-ب بنطاق OD-7 الكامل + بوابات SC-50..53 |
| `08-scenario-validation.md` | SC-50 (المثال الإلزامي) + SC-51 (قرض) + SC-52 (دفعة مقدمة مستثناة) + SC-53 (عكس/إعادة إصدار) |
| `10-financial-api-contract.md` | عملية إعادة التقييم بنطاقها + مورد القروض |
| `docs/README.md` + `README.md` | حالة الاكتمال |

## ✅ تقرير اكتمال القرارات

| القرار | الحالة |
|--------|--------|
| OD-1 … OD-6 | ✅ معتمدة ومُدمجة (الملحق الأول) |
| OD-7 | ✅ معتمدة ومُدمجة (هذا الملحق) |
| **قرارات مفتوحة** | **لا يوجد** |

## ⏳ نقاط تفسيريتان تحتاجان إقرارك (07 §14)

| # | النقطة | الوضع الموثق |
|---|--------|--------------|
| P-1 | استثناءات IAS 23/التوحطات لفروقات إعادة التقييم | الإصدار الأول: كل الفروقات إلى P&L — الاستثناءات موثقة غير منفذة |
| P-2 | نطاق القروض | أدنى نطاق (سجل + تسديد + إعادة تقييم) — بلا جدولة فوائد |

## تأكيد التوافق النهائي

- ✅ 02 ↔ schema: **55 جدولاً** متطابقة؛ كل مخططات Mermaid سليمة.
- ✅ لا تضارب: التكلفة المحاسبية ↔ النقدية الفعلية ↔ فروقات الصرف ↔ العمولات — كل مفهوم مصدره ومكانه محدد (07 §8.3 + BR-X6/7/8).
- ✅ المثال الإلزامي (20M KRW) حاضر في 07 + 02 (BR-P3) + 08 (SC-50) + 03 (9-ب).
- ✅ وثائق كثائية — لا كود ولا Migrations.


---

# 📌 ملحق 3 — إغلاق P-1 و P-2 نهائياً (جولة الإغلاق — 10 ديسمبر 2026)

## القراران المعتمدان (سجلا في سجل القرارات — 07 §13)

**P-1 — معالجة فروقات إعادة التقييم:**
1. فروقات التسوية/إعادة تقييم البنود النقدية الأجنبية تُسجَّل **افتراضياً في أرباح/خسائر فروقات العملة**.
2. **محاسبة التحوط (IFRS 9) خارج نطاق الإصدار الأول — والنظام لا يدّعي دعمها.**
3. **رسملة فروقات الاقتراض (IAS 23) خارج المعالجة الآلية** في الإصدار الأول.
4. الحالات المعروحة بالاستثناء **لا تُرحَّل آلياً كحالات عادية** — إحالة إلى مراجعة محاسبية ومعالجة يدوية موثقة (سبب + مستند + مستخدم)؛ دعم التصميم: `LoanDetails.FxTreatment` + `FxRevaluationLines.Treatment/ExclusionReason`.
5. القيد **مُفصح عنه** في سياسة إعادة التقييم والوثائق — ولا يُوصف الترحيل بأنه يغطي جميع الاستثناءات المحاسبية.

**P-2 — نطاق القروض (النطاق الأدنى موسعاً):**
1. تسجيل القرض بنوعه: **مستلم (التزام) / ممنوح (أصل)** (+ التزام نقدي آخر).
2. الطرف/العملة/أصل المبلغ/تاريخ الاعتراف/سعر الصرف/الاستحقاق.
3. الرصيد المتبقي بالعملة الأجنبية **يُحتسب** (أصل − تسديدات مسجلة).
4. التسديدات عبر محرك الدفع والخزينة مع تحديد الجزء المخصص لخفض الأصل.
5. الرصيد المتبقي ضمن البنود النقدية الخاضعة لإعادة التقييم.
6. فروقات إعادة تقييمه وفق P-1 مع حفظ (سعر قبل/بعد، الفرق، الفترة، القيد، المستخدم، المستندات).
7. الفوائد المستحقة تُثبت **كبنود منفصلة** وتدخل نطاق إعادة التقييم حسب طبيعتها — **بلا محرك آلي**.
- **خارج النطاق:** جدولة الأقساط آلياً، احتساب الفوائد/الفائدة الفعلية، الإطفاء الآلي، إدارة التمويل المتقدمة.
- **التوضيح الملزم:** النطاق كافٍ **لإعادة تقييم أصل القرض المتبقي — وليس نظاماً متكاملاً لإدارة التمويل.**

## الملفات المعدَّلة في هذه الجولة (في مكانها)

| الملف | ما تغيّر |
|-------|----------|
| `07-financial-architecture.md` | سياسة P-1 في §9.1 + صفّا P-1/P-2 في سجل القرارات §13 + §14 = «إغلاق نهائي — لا قرارات مفتوحة» |
| `02-erd.md` | BR-P5 موسعة + BR-P6 (الاستثناء) + **§9.6 قواعد القروض BR-L1..L5** + LoanDetails (Received/Granted + FxTreatment + الرصيد المحسوب + الفوائد) + FxRevaluationLines (Treatment/ExclusionReason) |
| `schema.sql` | `LoanDetails.LoanType` (0 Received/1 Granted/2 Other) + `FxTreatment`؛ `FxRevaluationLines.Treatment/ExclusionReason` (55 جدولاً — بلا جداول جديدة) |
| `03-implementation-phases.md` | 9-ب: نطاق القروض الموسّع + سياسة الاستثناءات + بوابات SC-54..56 |
| `08-scenario-validation.md` | SC-54 (قرض ممنوح) + SC-55 (فائدة منفصلة) + SC-56 (استثناء معروف) |
| `10-financial-api-contract.md` | مورد القروض (أنواع/فوائد يدوية/خارج النطاق) + تدفق الاستثناء في إعادة التقييم |
| `docs/README.md` + `README.md` | الحالة: كل القرارات مغلقة |
| `09-change-report.md` | هذا الملحق (تسجيل القرارين) |

## ✅ نتيجة مراجعة الاتساق

- ✅ ERD ↔ schema.sql: **55 جدولاً** — لا جداول جديدة في هذه الجولة (أعمدة فقط)؛ الأسماء والأنواع متطابقة.
- ✅ لا تناقض مع أي قرار سابق (OD-1…OD-7 سليمة)؛ P-1/P-2 تكملانهما دون تغيير.
- ✅ سياسة الاستثناءات (P-1) متسقة عبر: 07 (السياسة) ↔ 02 (BR-P5/P6) ↔ schema (Treatment) ↔ 08 (SC-56) ↔ 10 (API).
- ✅ نطاق القروض (P-2) متسق عبر: 07 §13 ↔ 02 (LoanDetails + BR-L) ↔ schema ↔ 03 (9-ب) ↔ 08 (SC-51/54/55) ↔ 10 — مع توضيح «ليس نظام تمويل متكاملاً» في كل مكان.
- ✅ كل مخططات Mermaid سليمة (بلا تعديلات على المخططات في هذه الجولة).
- ✅ وثائق وتصميم فقط — لا Backend/Frontend/Migrations ولا SQL.

## 🏁 الحالة النهائية لسجل القرارات

| OD-1 | OD-2 | OD-3 | OD-4 | OD-5 | OD-6 | OD-7 | P-1 | P-2 |
|------|------|------|------|------|------|------|-----|-----|
| ✅ | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ |

**لا قرارات مفتوحة ولا نقاط متبقية.** التنفيذ البرمجي لم يبدأ — الموافقة على التصميم والوثائق فقط.


---

# 📌 ملحق 4 — تنفيذ المرحلة 0 (التأسيس) — 11 ديسمبر 2026

**النطاق:** تشغيل معتمد للمرحلة 0 (03) — الكود والـ Migration والاختبارات، لا تغيير في أي قرار تصميمي.

| البند | التفاصيل |
|-------|----------|
| هيكل الحل | Modular Monolith (01 §4): `BuildingBlocks / Infrastructure / Modules/{Identity,Dealer,Treasury,Marketplace,Platform} / Web / Tests` — **Treasury مستقلة** (قرار التنفيذ المفتوح في 03 «يُحسم في الكود») |
| نموذج EF | 55 كياناً + DbContext + InitialCreate + Snapshot — **مولَّدة آلياً من `docs/schema.sql`** عبر `tools/gen_ef_model.py`؛ اختبار `ModelParityTests` يفرض التطابق |
| الترحيل | Migration ابتدائي ينفّذ DDL المطابق حرفياً + ترحيل تلقائي عند الإقلاع + Seed (02 §11: عملات 9، حالات 4، صلاحيات موثّقة، خطط 3 + ميزات، قالب دليل حسابات 11، فترة مفتوحة، تصنيفات مصروفات) |
| الاتفاقيات | غلاف `ApiResponse` + رموز أخطاء موحدة + ترقيم مستندات (`DocumentCounters`) + تسجيل JSON + `/health` |
| الجودة | XUnit (دقة مالية، تزيين، ترقيم، اتساق نموذج↔schema، ترحيل على SQL Server) + StyleCop + `dotnet format` + CI (build/format/tests + سكربت ترحيل SQL) |
| **تصحيح في المراجع** | `docs/schema.sql`: (1) سطر 721: `NV(MAX)` ← `NVARCHAR(MAX)`؛ (2) أقواس حول الكلمات المحجوزة `[Key]` و`[LineNo]` (سطور 500/596/618/717/726) — كلاهما كشفه التنفيذ الفعلي على SQL Server |
| **نتيجة DoD** | ✅ `dotnet build/test` + ✅ ترحيل على DB فارغة (55 جدولاً + Seed + تجهيز مستأجر) + ✅ CI أخضر |
| **ملفات مفقودة (تقرير — لا اختراع)** | `guide.md` §5.2 (الصلاحيات الـ23 + شبكة الميزات + أسماء حالات السيارات «كالسابق») — القيم الحالية مبدئية موسومة، تُستكمل في المراحل 1/3 |


---

# 📌 ملحق 5 — تحديث مقبول لحزمة التقنيات: .NET 8 ← .NET 10 (10 ديسمبر 2026)

**بطلب المستخدم** (جهاز التطوير يملك SDK 9.0.313 / 10.0.204 فقط، وانتهت صلاحية .NET 8 في نوفمبر 2026):

| البند | قبل | بعد |
|-------|-----|-----|
| الباك | ASP.NET Core **8** | ASP.NET Core **10 (LTS — حتى نوفمبر 2028)** — `net10.0` |
| EF Core | 8.0.11 | **10.0.10** (SqlServer/Design/InMemory) |
| أدوات الاختبار | Test.Sdk 17.11.1 | **Test.Sdk 18.12.0** (يتضمن إصلاح CVE-2026-105544) |
| `global.json` | 8.0.100 | **10.0.100** (rollForward: latestFeature) |
| CI | SDK 8.0.x + dotnet-ef 8.0.11 | SDK **10.0.x** + dotnet-ef **10.0.10** |
| SQL Server | 2022 | **2022 (بلا تغيير)** |
| Vue 3 | 3 | **3 (بلا تغيير)** |

**السبب:** (1) انتهاء دعم .NET 8 LTS في نوفمبر 2026 — تشغيل نظام مالي على runtime خارج الدعم مخاطرة أمنية/امتثال؛ (2) أجهزة التطوير لا تملك SDK 8 إطلاقاً؛ (3) .NET 10 هو الإصدار LTS الحالي. الكود لم يتغيّر — التحويلات (TFM) والحزم فقط، والـ CI يؤكد البناء والاختبارات والترحيل كما كانت.

**تحديث لاحق (تنظيف التحذيرات):** تثبيت `System.Security.Cryptography.Pkcs` على **10.0.13** (GlobalPackageReference) لمعالجة GHSA-846f-f764-76mx (CVE-2026-84008) و GHSA-2fmv-rv2c-59x7 اللتين تصلان عبر `Microsoft.Data.SqlClient`؛ إزالة DI.Abstractions من المشاريع غير المحتاجة (Web/BuildingBlocks) لعلاج NU1510؛ تفكيك ملفات الاستثناءات (نوع واحد لكل ملف) لعلاج SA1402؛ إطفاء SA0001. النتيجة: بناء **صفر تحذيرات**.

---

# 📌 ملحق 6 — تنفيذ المرحلة 1 (الهوية والعزل) — 14 ديسمبر 2026

## نطاق المرحلة المنفَّذ
- **تسجيل معرض جديد** (`POST /api/v1/auth/register`): Tenant + Owner + توكنات + `FunctionalCurrencyCode` إلزامي (يتحقق من وجود العملة في Currencies)، ثم تجهيز المستأجر (دليل الحسابات 11 + الفترة الجارية + تصنيفات المصروفات 8).
- **مصادقة JWT:** Access **60 دقيقة** + Refresh **7 أيام** بتدوير (يُخزَّن مجزوءاً SHA-256 في `Users.RefreshToken` — كل استخدام يبطل الرمز القديم) + logout + change-password + `/auth/me`.
- **OTP:** 6 أرقام / صلاحية 10 دقائق / محاولة تحقق واحدة / قفل بعد 5 محاولات فاشلة — عبر `IMessageSender` (مرسال التطوير Console/Log؛ مزود Email/SMS الفعلي في مرحلة النشر).
- **كلمات المرور:** BCrypt (work factor 11).
- **تحديد المعدل (B7):** عام **300 طلب/دقيقة** لكل IP + مصادقة **10 طلبات/5 دقائق** لكل IP — الرد 429 بغلاف ApiResponse + ترويسة Retry-After.
- **إدارة المستخدمين + مصفوفة الصلاحيات:** CRUD كامل مع تخصيص صلاحيات من الكتالوج، حذف ناعم، حماية المالك والذات.
- **عزل صارم (01 §3.1):** `TenantId` من ادعاءات JWT **فقط** — لا يُقبل من حمولة العميل أبداً؛ Global Query Filters على 39 جدولاً (`_tenantId == null || x.TenantId == _tenantId`، وجدول Tenants `x.Id == _tenantId`).

## المصفوفة المعتمدة (30 — اعتُمدت كما هي في 14 ديسمبر 2026)
**23 أساسية:** CarsView/Create/Edit/Delete · CustomersView/Create/Edit/Delete · SalesView/Create (لا Edit/Delete — GAP-06) · MaintenanceView/Create/Edit/Delete · ExpensesView/Create/Edit/Delete · UsersView/Manage · SettingsEdit · ReportsView · SharingManage
**7 مالية:** TreasuryView · TreasuryManage · ExchangeCreate · PurchasesManage · CostsManage · AccountingView · CogsAdjust (خاص — OD-3)
**التجاوز:** Owner و PlatformAdmin يتجاوزان كل الصلاحيات تلقائياً (فحص `role` في ClaimsCurrentUser)؛ باقي الأدوار عبر صفوف UserPermissions.

## نقاط النهاية (v1)
| المسار | الوصف | الحماية |
|--------|-------|---------|
| POST `/api/v1/auth/register` | تسجيل معرض + مالك | عام + rate "auth" |
| POST `/api/v1/auth/login` | دخول (TenantSlug+Username+Password) | عام + rate "auth" |
| POST `/api/v1/auth/refresh` | تدوير التوكن | مصادقة + rate "auth" |
| POST `/api/v1/auth/logout` | إبطال الجلسة | مصادقة |
| POST `/api/v1/auth/change-password` | تغيير كلمة المرور | مصادقة |
| GET `/api/v1/auth/me` | الهوية + الصلاحيات | مصادقة |
| POST `/api/v1/auth/otp/request` · `/otp/verify` | تحقق بريد/هاتف | مصادقة + rate "auth" |
| GET/POST/PUT/DELETE `/api/v1/users` · GET `/users/permissions` | إدارة المستخدمين | UsersView/UsersManage |

الاستجابات كلها في غلاف ApiResponse الموحّد؛ الاستثناءات عبر ErrorMapper.

## قرارات التصميم (أغلقت قرارات «مفتوحة» سابقة)
1. **كلمات المرور:** BCrypt 11 (الخيار المعتمد سابقاً) ✅.
2. **تدوير Refresh:** الرمز مجزوء SHA-256 في `Users.RefreshToken` + `RefreshTokenExpiry` (عمود موجود في المخطط — لا تعديل DDL) — تدوير كامل عند كل refresh وإبطال عند تغيير كلمة المرور/الخروج ✅.
3. **OTP:** التحقق من وجود البريد/الهاتف عبر OTP فقط (01 §4) ✅.
4. **تحديد المعدل:** مدمج في ASP.NET RateLimiter (بلا Redis في v1) — القيود أعلاه ✅.
5. **تسجيل الدخول بسطر المستأجر** (`TenantSlug`) — لا استنتاج من اسم المستخدم (قيد UNIQUE (TenantId,Username)) ✅.
6. **لا TenantId في أي DTO طلب** — اختبار انعكاسي (`NoClientTenantIdTests`) يفرضه آلياً ✅.

## DoD — الدليل
| المعيار | الدليل |
|---------|--------|
| تسجيل معرض → Tenant+Owner+توكنات+العملة | `AuthServiceTests.Register_CreatesTenantOwnerAndProvisioning` |
| دخول/تجديد/تدوير/خروج/تغيير كلمة مرور | `AuthServiceTests` (7 اختبارات) |
| OTP (6/10د/محاولة واحدة/قفل 5) | `OtpServiceTests` (5 اختبارات) |
| BCrypt + JWT (60د + ادعاءات خام + SHA-256) | `PasswordHasherTests`, `TokenServiceTests`, `ClaimsContextTests` |
| إدارة المستخدمين + مصفوفة الصلاحيات (30) | `UserServiceTests`, `PermissionsCatalogTests` (تثبيت 30 + مطابقة التزيين) |
| **اختبارات العزل** (متجر InMemory مشترك + فلاتر) | `IsolationTests` (رؤية فلترية + منع كتابة عابرة + سياق مفتوح للتزيين) |
| **لا TenantId من العميل** | `NoClientTenantIdTests` (انعكاسي على كل DTO طلب) |

## الملفات الجديدة/المعدَّلة (في مكانها)
- **BuildingBlocks:** `IAppDbContext`, `ITenantProvisioner`, `Auth/ClaimsTenantContext`, `Auth/ClaimsCurrentUser`, `ICurrentUser.RequireUserId`.
- **وحدة Identity:** `PermissionCatalog` (30), `Auth/*` (JwtOptions, BCryptPasswordHasher, TokenService+TokenIssueResult, OtpService, ConsoleMessageSender, AuthService), `Users/UserService`, `Dtos/*` (11 DTO — نوع لكل ملف), `Endpoints/IdentityEndpoints` + `EndpointPermissionExtensions`, `ModuleExtensions`.
- **Infrastructure:** `TenantProvisionerService` (ITenantProvisioner), التزيين يقرأ `PermissionCatalog.All`, تسجيل IAppDbContext/ITenantProvisioner.
- **Web:** Program (JWT + RateLimiter + سياقات)، appsettings (قسم Jwt).
- **الاختبارات:** 8 ملفات جديدة + تحديث `TestDb` (متجر مشترك) + `TenantProvisionTests`/`DatabaseMigrationTests`/`GlobalSeedTests`.
- **التوليد:** `tools/gen_ef_model.py` يولد `MotorixDbContext.Filters.cs` (39 HasQueryFilter) + `IAppDbContext` + FrameworkReference للوحدات.

# 📌 ملحق 7 — تنفيذ المرحلة 2 (النواة المالية ⭐) — 14 ديسمبر 2026

> مدموجة عبر PR #9 (التراكم: `d86a4af` → `57c7c91` على قمة `main=56151f2`). CI أخضر بالكامل (بناء + صياغة + كل الاختبارات + ترحيل SQL Server الفعلي).

## نطاق المرحلة المنفَّذ
كل مهام docs/03 المرحلة 2 + بوابة الاختبارات المطلوبة:

1. **محرّك المستندات** — `DocumentEngine`: `Draft → Posted → Reversed / Replaced`؛ الترقيل يولّد الأثر المالي في **معاملة DB ذرية واحدة** (حركة + لوت + قيد) داخل فترة مفتوحة؛ مستند مرحّل غير قابل للتعديل/الحذف.
2. **خزائن** — إنشاء/تعديل (اسم/تفعيل — **العملة لا تتغير**)، رصيد افتتاحي، تحويل، قبض/صرف، رصيد مشتق `SUM(In) − SUM(Out)` بتاريخ اختياري، كاش مخزَّن للمقارنة فقط.
3. **لوتات + MWA (OD-4)** — `CurrencyLots` سجل واردات (المصدر/التاريخ/السعر)؛ **MWA موحّد لكل خزينة** = `Σ(BookCost) ÷ Σ(Units)` على لوتات المصدر غير المُعكس؛ المنصرف بقيمة MWA الدفترية؛ **الضرب في C# بـ decimal فقط (07 §10)**؛ المثال الإلزامي 20M KRW مغطّى بنظيره (100@4.50 + 50@4.60 → منصرف 60 = 272.0000).
4. **فترات (OD-2/OD-3)** — إنشاء تلقائي `yyyy-MM`، الترحيل يرفض في فترة مغلقة (BR-P1)، لا إقفال مزدوج (BR-P2).
5. **قيود مولَّدة (07 §9.1)** — `JournalBuilder` متوازن لكل ترحيل + ترقيم قيود بسلسلة مستقلة + أبعاد (CashboxId/SupplierId/CustomerId/CarId) على حساب **1000 نقد موحد** (لا حساب لكل خزينة).
6. **منع التكرار** — `IdempotencyKeys` (RequestHash + ResponseSnapshot): إعادة الإرسال = نفس النتيجة بلا أثر جديد؛ تغيّر الطلب بنفس المفتاح = 409.
7. **Views** — `v_CashboxBalances` + `v_FxExposure` مولَّدتان في `InitialCreate` (مجاميع/نِسَب فقط — القيمة تُحسب في C#).

## البنية (توحيد الوحدات — docs/04 §2)
- **`Motorix.Modules.Finance`** = 31 جدولاً (النواة المالية كلها): مستندات، خزائن/لوتات، قيود، فترات، موردون/مصروفات/تكاليف/بيع/قروض/تعويض/مرفقات/مفاتيح/عدّادات.
- **وحدة Treasury حُلّت** (docs/04 §2 لا تضع لها مساحة) و`Dealer` = 6 جداول فقط.
- `PermissionCatalog` (30) + فلتر `RequirePermission` انتقلا إلى **BuildingBlocks** (الوحدات لا تشير لبعضها — نفس نمط `ICurrencyValidator`).
- `ITenantProfile` جديد (العملة الوظيفية لكل مستأجر من `Tenants.FunctionalCurrencyCode`) — التقييم لا يُعمَّم بعملة واحدة.
- `IAppDbContext.ExecuteInTransactionAsync` + حارس EF في `MotorixDbContext.Guards.cs`.

## حماية السجلات (BR-R1 / SC-36)
| الكيان | القاعدة |
|--------|---------|
| `CashboxEntries` / `JournalEntries` / `JournalLines` / `CurrencyLots` | غير قابل للتعديل أو الحذف **إطلاقاً** (الاستثناء الوحيد: إتمام `CounterEntryId` لاقتران الحركتين في نفس المعاملة) |
| `FinancialDocuments` مرحّل | لا يُعدَّل إلا أعمدة التصحيح (`Status`, `ReversalOfId`, `ReplacedById`, `CorrectionReason`, `AccountingPeriodId`, `PostedAt/By`, `UpdatedAt`) |
| `FinancialDocuments` مسودة | تعديل/حذف كامل |

## دورة التصحيح (07 §6 — «العكس لا يحذف التاريخ»)
- **العكس:** حركات معاكسة مرئية مرتبطة (`CounterEntryId`) + قيود معكوسة `Dr↔Cr` (`IsReversal`, `ReversalOfEntryId`)؛ الأصل يبقى ظاهراً بحالة `Reversed`؛ **لا عكس مرتين** (409).
- **البديل:** صفر الأصل (عكس) **+ إعادة تطبيق كاملة** (حركات + قيود + لوتات) على مستند جديد مرتبط بـ `ReplacedById`.
- **MWA والعكس:** لوتات المستند المُعكس تُستبعد من MWA **دون حذفها** (اللوت الظاهر مع `SourceReversed`) — معطّلات بالكاش المحسوب مشتقاً دائماً.

## نقاط النهاية (docs/10 §2.1/§2.7)
| المسار | الصلاحية |
|--------|----------|
| `GET/POST/PATCH /api/v1/treasury/cashboxes[...]` | TreasuryView / TreasuryManage |
| `POST .../opening-balance`, `POST .../entries`, `POST /transfers` (**+ Idempotency-Key إلزامي**) | TreasuryManage |
| `GET .../balance`, `.../entries`, `.../lots`, `POST .../rebuild-cache` | TreasuryView / TreasuryManage |
| `GET /api/v1/finance/documents/{id}[+effects]` | AccountingView |
| `POST .../{id}/post|reverse|replace` (السبب إجباري) | TreasuryManage |
| `GET /api/v1/finance/periods`, `POST .../{key}/close` | AccountingView / TreasuryManage |

## DoD — الدليل (docs/08 §4 + بوابة المرحلة)
| المعيار | الدليل |
|---------|--------|
| SC-01 خزائن متعددة LYD/USD/KRW + العملة لا تتغير | `TreasuryCoreTests.Sc01_...` |
| SC-02 خزانتان بنفس العملة (KRW×2) | `TreasuryCoreTests.Sc02_...` |
| SC-03 رصيد افتتاحي = مستند + حركة + لوت + قيد Dr نقد/Cr ملكية | `TreasuryCoreTests.Sc03_...` (+ رفض سعر ≠ 1 للصندوق الوظيفي) |
| SC-04 قبض/صرف/تحويل مترابط + لا ربح/خسارة في التحويل | `TreasuryCoreTests.Sc04_...` |
| SC-26 الرصيد المشتق = الكاش = مجموع الحركات | `TreasuryCoreTests.Sc26_...` |
| SC-22/37 منع التكرار (إعادة إرسال + تعارض المفتاح) | `DocumentCorrectionTests.Sc37_...` |
| SC-29 تحويل بين عملتين **يرفض** بلا آثار | `TreasuryCoreTests.Sc29_...` |
| SC-36 لا تعديل/حذف للمرحّل (وكلمة السر: مسودة قابلة للحذف) | `DocumentCorrectionTests.Sc36_...` |
| SC-48 لا ترحيل في فترة مغلقة + لا إقفال مزدوج (409) | `PeriodClosingTests.Sc48_...` |
| العكس لا يحذف التاريخ (صفر صافٍ مرئي + MWA يستبعد المُعكس) | `DocumentCorrectionTests.Reverse_...` + `TreasuryCoreTests.Od4_...` |
| MWA الإلزامي (100@4.50 + 50@4.60 → 272.0000) | `TreasuryCoreTests.Od4_MwaOutflow_AndReversalExcludesLots` |
| البديل يعيد التطبيق (رصيد + لوت + MWA) | `DocumentCorrectionTests.Replace_...` |

## ⚖️ قرارات مفتوحة (Open Decisions) — غير معتمدة بعد
1. **صلاحية إغلاق الفترة.** عقد docs/10 يذكر كود `PeriodClose` لكنه **ليس ضمن المصفوفة المعتمدة (30)**. المقارنات: (أ) إضافة الكود = توسيع مصفوفة اعتُمدت صراحةً «كما هي» (مخاطرة: فتح باب التوسيع)، (ب) إسناد الإغلاق لـ `TreasuryManage` (مبسّط لكنه يوسّع صلاحية موجودة)، (ج) `AccountingView` (للقراءة فقط — غير مناسب). **التوصية المطبَّقة مؤقتاً: (ب)** مع تثبيت القرار في المصفوفة أو بإضافة الكود في اعتماد قادم. **الأثر:** من يملك TreasuryManage يمكنه إغلاق الفترات.
2. **منع السحب بالرصيد غير الكافي (Overdraft).** لا توجد قاعدة صريحة في التوثيق؛ النظام يرفض التحويل/الصرف برصيد غير كافٍ (400) كقاعدة حذِرة. المقارنات: (أ) السماح بالسالب (مرونة لكن يخفي أخطاء الإدخال)، (ب) الرفض (ضبط نقدي — المطبَّق). **التوصية: (ب)** وتثبيتها ضمن قواعد 07 §2. **الأثر:** إدخال منصرف قبل إثبات الوارد يُرفض.

## الملفات الجديدة/المعدَّلة (في مكانها)
- **BuildingBlocks:** `Constants/{CashboxType,CashboxEntryDirection}`, `Auth/PermissionCatalog` (منقلة), `Api/EndpointPermissionExtensions` (منقلة), `Abstractions/{ITenantProfile, IAppDbContext+معاملات, IDocumentNumbering+سلسلة خام}`.
- **Finance:** `Periods/`, `Journals/` (JournalBuilder + AccountCodes + JournalLineSpec), `Documents/` (DocumentEngine + DocNumbers + IdempotencyService), `Cashboxes/` (CashboxService + MwaCalculator), `Dtos/` (13 DTO — نوع لكل ملف), `Endpoints/` (Treasury + FinanceDocuments + Periods), `ModuleExtensions` (+ MapFinanceEndpoints).
- **Infrastructure:** `MotorixDbContext.Guards.cs` (حارس EF + معاملات), `TenantProfile`, ترقيم خام في `DocumentNumberingService`.
- **التوليد:** `gen_ef_model.py` — مصفوفة الوحدات (Identity 5 / Dealer 6 / Finance 31 / Marketplace 7 / Platform 6) + views في `InitialCreate` + FrameworkReference لـ BuildingBlocks.
- **الاختبارات:** `TreasuryCoreTests`, `DocumentCorrectionTests`, `PeriodClosingTests` + مساعدات (`FinanceTestServices`, `FakeTenantProfile`, `FakeCurrencyValidator`).

# 📌 ملحق 8 — تنفيذ المرحلة 3 (السيارات والعملاء) — 14 ديسمبر 2026

## نطاق المرحلة المنفَّذ
1. **دورة إعلان كاملة** — `ListingStatus`: مسودة (0) → منشور (1) → متوقف (2) / مباع (3) → مؤرشف (4 = نهائية)؛ الانتقالات المسموحة محددة بخريطة صريحة والباقي 400؛ النشر يضبط `PublishedAt` مرة واحدة.
2. **Slug فريد** لكل معرض (من العلامة/الموديل/السنة + لاحقة عند التصادم) — رابط إعلان مستقر لا يتغير بالتعديل.
3. **حذف ناعم** (`IsDeleted/DeletedAt` كما في المخطط).
4. **الصور (B12)** — إضافة/رئيسية/حذف: الصورة يجب أن تنتمي للسيارة في المسار (`image.CarId == carId`) + المستأجر عبر الفلاتر؛ رئيسية واحدة لكل سيارة.
5. **الميزات** — إنشاء/قائمة/إسناد/إلغاء إسناد للسيارة.
6. **العملاء** — CRUD؛ **B6**: الهاتف بنمط ليبي موحد `(091|092|093|094)\d{7}` في الإنشاء والتعديل؛ **B13**: القوائم مُرقَّمة و`PageSize` بين 1–50.
7. **لا حقول تكلفة (OD-4)** — حارس انعكاسي في الاختبارات يمنع ظهور أي خاصية `*Cost*`/`*Landed*` في أي كيان Dealer.

## نقاط النهاية
| المسار | الصلاحية (من المصفوفة الـ30) |
|--------|------------------------------|
| `GET /api/v1/cars`, `GET /{id}`, `GET /features/list` | CarsView |
| `POST /api/v1/cars` | CarsCreate |
| `PUT /{id}`, `POST /{id}/status`, صور (إضافة/رئيسية/حذف), ميزات (إنشاء/إسناد/إلغاء) | CarsEdit |
| `DELETE /{id}` | CarsDelete |
| `GET/POST/PUT/DELETE /api/v1/customers[...]` | CustomersView/Create/Edit/Delete |

## DoD — الدليل
| المعيار | الدليل |
|---------|--------|
| دورة إعلان كاملة (مسودة→مؤرشف) | `CarLifecycleTests.FullListingLifecycle_DraftToArchived` |
| انتقالات غير مشروعة مرفوضة + مؤرشف نهائية | `CarLifecycleTests.InvalidTransitions_Rejected` + نهاية الدورة |
| Slug فريد عند التصادم | `CarLifecycleTests.Slug_UniquePerTenant_OnCollision` |
| حذف ناعم يخفي الإعلان | `CarLifecycleTests.SoftDelete_HidesFromGetAndList` |
| **سيارة بلا أي حقل تكلفة** | `CarNoCostFieldTests` (حارس انعكاسي — OD-4) |
| صور تحترم ملكية السيارة (B12) | `CarImagesTests.SetPrimary_AndDelete_RequireImageBelongsToCar` |
| رئيسية واحدة لكل سيارة | `CarImagesTests.OnlyOnePrimaryImage_PerCar` |
| VIN فريد لكل معرض + فريد عبر المستأجرين | `VinValidationTests` (3 اختبارات) |
| هاتف ليبي (B6) + ترقيم (B13) | `CustomerValidationTests` (3 اختبارات) |

## ⚠️ مرجع مفقود (لم يُخترع — بل فرضية موثقة)
- **تعريف B1 التفصيلي** (قواعد VIN) موجود في «قواعد العمل» (Business Rules) وهي **ملف مفقود** من حزمة الإسناد. المطبَّق: VIN اختياري؛ عند إدخاله = **17 حرفاً (ISO 3779) + فريد لكل معرض** (تجاهل حالة الأحرف). إن اتضح أن B1 يقصد قواعد مختلفة (أحرف ممنوعة I/O/Q مثلاً) فالتعديل محدود في `CarService.ValidateListingFields` + اختبارات `VinValidationTests`.

## ملاحظة معمارية
مصفوفة الصلاحيات الـ30 لا تتضمن صلاحية «الميزات»؛ أُسندت عمليات الميزات إلى `CarsEdit` (بيانات السيارة) وليست صلاحية جديدة — مع التسجيل هنا لأي اعتماد قادم (قاعدة B4 الأصلية تقول «صلاحيات أو مالك فقط»).
