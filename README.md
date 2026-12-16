# 🚗 Motorix — Motor Link (إعادة بناء من الصفر)

منصة معارض سيارات متعددة المستأجرين (SaaS) + سوق عام موثوق — **.NET 10 (LTS) + Vue 3**.

> إعادة بناء نظيفة لنفس النظام السابق، بمعمارية Modular Monolith وتصميم ERD احترافي.
> النسخة السابقة تراكمت عليها مشاكل (B1–B15) — هذه النسخة تعالجها من الجذور.

---

## 📚 حزمة التخطيط (اقرأها أولاً)

| الملف | الوصف |
|-------|-------|
| [docs/01-project-plan.md](docs/01-project-plan.md) | خطة المشروع: الرؤية والنطاق (بما فيه الوحدة المالية) |
| [docs/02-erd.md](docs/02-erd.md) | ERD احترافي: **55 جدولاً** — مخططات Mermaid + قاموس البيانات + قواعد العمل المالية |
| [docs/03-implementation-phases.md](docs/03-implementation-phases.md) | خطة التنفيذ: **18 مرحلة (0–17)** ببوابات اختبارات محاسبية |
| [docs/04-architecture-and-stack.md](docs/04-architecture-and-stack.md) | المعمارية والتقنيات والنشر (Modular Monolith + وحدة Finance) |
| [docs/05-fixes-vs-legacy.md](docs/05-fixes-vs-legacy.md) | إصلاحات النسخة القديمة (B1–B15 + GAPs) |
| [docs/06-design-audit.md](docs/06-design-audit.md) | تدقيق التصميم السابق (Deliverable A) |
| [docs/07-financial-architecture.md](docs/07-financial-architecture.md) | القرارات المالية: خزائن، صرافة، تقييم اللوتات، توزيع، تصحيح، محاسبة (Deliverable B) |
| [docs/08-scenario-validation.md](docs/08-scenario-validation.md) | سيناريوهات التحقق المحاسبي 1–56 + سلسلة القبول الكاملة (Deliverable F) |
| [docs/09-change-report.md](docs/09-change-report.md) | تقرير التغيير النهائي (Deliverable G) |
| [docs/10-financial-api-contract.md](docs/10-financial-api-contract.md) | عقد API مالي مبدئي (OD-6) |
| [docs/schema.sql](docs/schema.sql) | DDL مرجعي كامل (SQL Server — 55 جدولاً) |

**الحالة:** التصميم مكتمل والقرارات كلها معتمدة (OD-1…OD-7 + P-1/P-2) — **المراحل 0–16 منفَّذة** (الهوية والعزل + الوحدة المالية كاملة + السوق والثقة + الاشتراكات ولوحة المنصة + فرونت Vue كامل RTL/Dark)، والمراحل 0–2 كلها: حلول .NET 10 Modular Monolith، نموذج EF Core 10 (55 جدولاً من `docs/schema.sql` عبر توليد آلي)، Migration ابتدائي + Seed (02 §11)، اتفاقيات (غلاف API + أخطاء موحدة + ترقيم + تسجيل)، اختبارات XUnit + تحقق اتساق التصميم↔الكود، وCI أخضر ✅ (build + format + unit tests + سكربت ترحيل SQL + ترحيل كامل على SQL Server 2022 فارغ: 55 جدولاً + Seed) + فحوصات الفرونت (Type check + Build + Vitest).

---

## 🏗️ التقنيات

- **باك:** ASP.NET Core 10 + EF Core 10 + SQL Server + JWT + FluentValidation
- **فرونت:** Vue 3 + TypeScript + Vuetify 3 + Tailwind + Pinia + Axios (RTL + Dark Mode)
- **نشر:** فرونت على Vercel + API على مضيف .NET (Docker) + SQL Server مدارة + Blob للصور

---

## 🖥️ تشغيل محلي (Quick Start)

**المتطلبات:** [.NET SDK 10](https://dotnet.microsoft.com/download) · [Node.js 22+](https://nodejs.org) · [Docker](https://docker.com) · Git

```bash
# 1) قاعدة البيانات — SQL Server 2022 في حاوية (المنفذ 1433)
docker compose up -d

# 2) الباك — http://localhost:5080
#    الترحيل والتهيئة تلقائية عند الإقلاع (AutoMigrate + Seed: العملات/دليل الحسابات/حالات السيارات)
dotnet run --project src/Web/Motorix.Web

# 3) الفرونت — http://localhost:5173 (في نافذة ثانية)
cd frontend
npm install
npm run dev
```

الفرونت يحوّل `/api` تلقائياً إلى `http://localhost:5080` (غيّره بمتغير `VITE_API_PROXY` إن لزم).

**أول تسجيل دخول — أنشئ معرضاً ومالكه أولاً:**

```bash
curl -X POST http://localhost:5080/api/v1/auth/register \
  -H "Content-Type: application/json" \
  -d '{"tenantName":"معرضي","tenantSlug":"my-showroom","functionalCurrencyCode":"LYD",
       "ownerUsername":"owner","ownerEmail":"owner@example.com","password":"Passw0rd!23"}'
```

ثم سجّل الدخول من الواجهة: **السلاج** `my-showroom` + اسم المستخدم `owner` + كلمة المرور.

**ملاحظات:**
- كلمة السر الافتراضية لـ SQL موجودة في [`docker-compose.yml`](docker-compose.yml) وتتطابق مع سلسلة الاتصال في `src/Web/Motorix.Web/appsettings.json` — للإنتاج: غيّرها حتماً (وكذلك `Jwt:SecretKey`).
- بدون Docker: ثبّت SQL Server محلياً وعدّل `ConnectionStrings:Motorix`.
- اختبارات الباك: `dotnet test` · اختبارات الفرونت: `cd frontend && npm test`.

---

## 📄 الترخيص

جميع الحقوق محفوظة © 2026 — Motorix.


---

## 🚀 التشغيل المحلي (المرحلة 0)

```bash
# 0) المتطلبات: .NET SDK 10.x (يقبل global.json 10.0.1xx فأحدث — جهازك: 10.0.204 ✓)
# 1) قاعدة البيانات
docker compose up -d          # SQL Server 2022 على :1433

# 2) الـ API (يُرحِّل المخطط ويُزرع البيانات تلقائياً عند الإقلاع)
dotnet run --project src/Web/Motorix.Web     # http://localhost:5080

# 3) البناء والاختبارات (الأوامر الصحيحة)
dotnet build
dotnet test tests/Motorix.Tests/Motorix.Tests.csproj --filter "Category!=Integration"

# التحقق من الترحيل على DB فارغة (يحتاج SQL Server):
MOTORIX_TEST_SQLSERVER="Server=localhost,1433;User Id=sa;Password=Your_strong_password123;TrustServerCertificate=True;Encrypt=False" \
  dotnet test tests/Motorix.Tests/Motorix.Tests.csproj --filter "Category=Integration"
```

**توليد نموذج EF:** أي تعديل على `docs/schema.sql` يُولَّد بعده الكود عبر `python3 tools/gen_ef_model.py` (كيانات + DbContext + Migration + Snapshot) — الاختبار `ModelParityTests` يفرض التطابق (55 جدولاً).

> ملاحظة: قوائم «كالسابق» (guide.md §5.2 — **ملف مفقود**) للصلاحيات الـ23 وشبكة الميزات وحالات السيارات تُستكمل في المراحل 1/3؛ الحالية مبدئية موسومة في الكود.
