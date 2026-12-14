# 04 — المعمارية والتقنيات (Architecture & Stack)

## 1. القرارات التقنية (مقترح — بانتظار الاعتماد)

| الطبقة | التقنية | السبب |
|--------|---------|-------|
| الباك اند | **ASP.NET Core 10 Web API** | **محدَّث من .NET 8** (موافق عليه 10 ديسمبر 2026): .NET 8 انتهت صلاحيته في نوفمبر 2026، و.NET 10 هو LTS حتى نوفمبر 2028 |
| البيانات | **EF Core 10 + SQL Server 2022** | عزل بـ Global Query Filters + ترحيلات + Seed |
| المصادقة | **JWT** (60 دقيقة) + **Refresh** (7 أيام، تدوير) | نفس العقد — الفرونت جاهز له |
| التحقق | **FluentValidation 11** | عقد أخطاء موحد (انظر §4) |
| التوثيق | **Swagger / Swashbuckle** | عقد حي للفرونت |
| QR | **QRCoder** | SVG/PNG |
| كلمات المرور | **BCrypt** | معيار |
| الفرونت | **Vue 3 + TypeScript + Vuetify 3 + Tailwind + Pinia + Axios** | نفس النسخة السابقة — الهوية (Navy/Gold/Cairo/RTL/Dark) محفوظة |
| الاختبارات | **xUnit + EF InMemory** (باك) + **Vitest** (فرونت) | عزل واشتراكات + مكونات |

> **ملاحظة بيئة التطوير:** الـ Sandbox الحالي لا يملك .NET SDK (Node 22 فقط) — تطوير الباك يحتاج **.NET 10 SDK** (10.0.1xx فأحدث). الفرونت يُبنى هنا مباشرة.

---

## 2. المعمارية: Modular Monolith

```text
Motorix/
├── src/
│   ├── BuildingBlocks/          # أدوار، صلاحيات، سمات تفويض، مولد رموز، خدمات عامة
│   ├── Infrastructure/
│   │   ├── Persistence/         # DbContext + تهيئات + ترحيلات + مستودع عام آمن
│   │   └── Tenancy/             # ICurrentTenantService من مطالبات JWT
│   ├── Modules/
│   │   ├── Identity/            # مصادقة، OTP، مستخدمون، صلاحيات
│   │   ├── Dealer/              # سيارات، عملاء، مشاركة، ملف/توثيق
│   │   ├── Finance/             # ⭐ محرّك مستندات، خزائن/لوتات، صرافة، مشتريات، تكاليف/توزيع، صيانة، مصروفات، مبيعات/COGS، قيود
│   │   ├── Marketplace/         # بحث، دليل، تحليلات، تقييمات، بلاغات
│   │   └── Platform/            # اشتراكات، فوترة (SubscriptionInvoices/Payments)، رقابة، لوحة
│   ├── Web/                     # Middleware، QR، Swagger/CORS، استضافة ثابتة
│   └── Tests/                   # عزل، اشتراكات، معمارية
└── frontend/                    # Vue 3 (core/features/shared)
```

- كل وحدة تسجل خدماتها عبر `AddXxxModule()` — فصل واضح وقابل للاختبار والتوسع لاحقاً.
- لا اعتماد بين الوحدات إلا عبر عقود (Interfaces) في `BuildingBlocks`.

---

## 3. عزل المستأجرين (Tenancy)

1. `TenantId` يُشتق **حصرياً** من JWT (ويُعاد التحقق منه من DB لكل طلب).
2. Global Query Filter على كل جداول المعرض: `e.TenantId == current`.
3. المستودع العام لا يجلب بالرقم المباشر خارج نطاق المستأجر (إصلاح B2).
4. `PlatformAdmin` بـ `TenantId = null` — نقاط المعرض تُرجع 404 له.
5. السوق العام يتجاوز الفلاتر (`IgnoreQueryFilters`) لكن يعرض `Published` + مستأجر نشط فقط.

---

## 4. عقد API الموحد (إصلاح ازدواج 400)

**غلاف واحد لكل الاستجابات:**
```json
{ "success": true, "message": "…", "data": { } }
```
**أخطاء موحدة:**
- أخطاء تحقق → `400` بنفس الغلاف + `errors` ميدانية (مفاتيح camelCase — إصلاح PascalCase).
- أخطاء أعمال → `400` بالغلاف + رسالة (عربي/إنجليزي حسب الوحدة).
- صلاحيات → `403` (رسالة ثابتة)؛ حدود خطة → `403` (رسالة ترقية مميزة).
- غير موجود → `404`؛ تعارض → `409`؛ تجاوز معدل → `429` (لكل IP).

---

## 5. المصادقة والتفويض

- مطالبات JWT: `sub, email, role, jti, iat, tenant_id, is_platform_admin, permission (متكرر), user_type`.
- أدوار: `Owner / Staff / MarketplaceUser / PlatformAdmin` (+ أسماء قديمة كمرادفات).
- صلاحيات: أساس 23 صلاحية (`CarsView` … `ExpensesDelete`) **+ صلاحيات مالية** (`TreasuryView/TreasuryManage`, `ExchangeCreate`, `PurchasesManage`, `CostsManage`, `AccountingView`, `CogsAdjust`, `PeriodClose`) — المصفوفة المعتمدة = **31** (ملحق 9)؛ المالك يتجاوزها كلها.
- بوابات اشتراك (`RequiresFeature`): `EXPENSES_MODULE, PUBLIC_SHARING, MAINTENANCE_REPORTS, MARKETPLACE_PUBLISH, MAX_CARS, MAX_USERS`.
- تغيير الصلاحيات يتطلب إعادة دخول (Claims داخل التوكن) — يُوثق في الواجهة.

---

## 6. الملفات والصور

- صور السيارات: **تخزين كائنات (Blob Storage)** بروابط مطلقة — لا `wwwroot/images`.
- شعار/غلاف المعرض: رفع حقيقي (إصلاح GAP-04) بدل روابط خارجية.
- مستندات التوثيق: تخزين كائنات بروابط خاصة.
- حد الرفع: 20MB للصورة؛ الصيغ المدعومة تُعلن صراحة (لا تخطي صامت — إصلاح).

---

## 7. النشر (Deployment)

| المكوّن | المضيف المقترح | ملاحظة |
|---------|----------------|--------|
| الفرونت (Vue SPA) | **Vercel** (متصل) | `VITE_API_BASE_URL` → رابط الـ API؛ منفذ 5173 للتطوير (CORS) |
| الباك (.NET 10) | **Azure App Service / Render / VPS** | Vercel لا يستضيف .NET — يحتاج مضيفاً منفصلاً |
| قاعدة البيانات | **Azure SQL / SQL Server مدارة** | ترحيلات تلقائية عند الإقلاع |
| الملفات | **Azure Blob Storage** | صور + مستندات |

- CORS: أصول صريحة (`localhost:5173` + نطاق الإنتاج) بدون `/` زائدة (إصلاح B9).
- HTTPS إجباري + Swagger متاح في كل البيئات (أو محمي في الإنتاج).

---

## 8. الأمان والأداء

- Rate Limit **لكل IP** (مشاركة عامة + بلاغات) — إصلاح B7.
- ترقيم صفحات مقيد (1–50) في كل القوائم — إصلاح B13.
- `GET /auth/me` غني (اسم/معرض/صلاحيات) — إصلاح B14.
- تعقيم استجابات السوق + فهارس بحث + تخزين مؤقت لصفحة المشاركة.
