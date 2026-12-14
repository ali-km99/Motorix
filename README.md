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
| [docs/08-scenario-validation.md](docs/08-scenario-validation.md) | 42 سيناريو مالياً بالتحقق المحاسبي (Deliverable F) |
| [docs/09-change-report.md](docs/09-change-report.md) | تقرير التغيير النهائي (Deliverable G) |
| [docs/10-financial-api-contract.md](docs/10-financial-api-contract.md) | عقد API مالي مبدئي (OD-6) |
| [docs/schema.sql](docs/schema.sql) | DDL مرجعي كامل (SQL Server — 55 جدولاً) |

**الحالة:** التصميم مكتمل والقرارات كلها معتمدة (OD-1…OD-7 + P-1/P-2) — **المرحلة 0 (التأسيس) والمرحلة 1 (الهوية والعزل) منفّذتان**: الهوية JWT (Access 60د + Refresh 7أيام بتدوير) + OTP + BCrypt + مصفوفة صلاحيات معتمدة (30) + عزل صارم (TenantId من JWT فقط + Global Query Filters على 39 جدولاً) + تحديد معدل (B7)؛ وسابقاً المرحلة 0: حلول .NET 10 Modular Monolith، نموذج EF Core 10 (55 جدولاً من `docs/schema.sql` عبر توليد آلي)، Migration ابتدائي + Seed (02 §11)، اتفاقيات (غلاف API + أخطاء موحدة + ترقيم + تسجيل)، اختبارات XUnit + تحقق اتساق التصميم↔الكود، وCI أخضر ✅ (build + format + unit tests + سكربت ترحيل SQL + ترحيل كامل على SQL Server 2022 فارغ: 55 جدولاً + Seed).

---

## 🏗️ التقنيات (مقترح)

- **باك:** ASP.NET Core 8 + EF Core 8 + SQL Server + JWT + FluentValidation + Swagger
- **فرونت:** Vue 3 + TypeScript + Vuetify 3 + Tailwind + Pinia + Axios (RTL + Dark Mode)
- **نشر:** فرونت على Vercel + API على مضيف .NET + SQL Server مدارة + Blob للصور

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
