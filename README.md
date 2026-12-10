# 🚗 Motorix — Motor Link (إعادة بناء من الصفر)

منصة معارض سيارات متعددة المستأجرين (SaaS) + سوق عام موثوق — **.NET 8 + Vue 3**.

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

**الحالة:** التصميم المالي مكتمل وكل القرارات (OD-1…OD-7 + P-1/P-2) معتمدة ومُدمجة — **لا قرارات مفتوحة**. التنفيذ يبدأ بأمرك الصريح (المرحلة 0).

---

## 🏗️ التقنيات (مقترح)

- **باك:** ASP.NET Core 8 + EF Core 8 + SQL Server + JWT + FluentValidation + Swagger
- **فرونت:** Vue 3 + TypeScript + Vuetify 3 + Tailwind + Pinia + Axios (RTL + Dark Mode)
- **نشر:** فرونت على Vercel + API على مضيف .NET + SQL Server مدارة + Blob للصور

---

## 📄 الترخيص

جميع الحقوق محفوظة © 2026 — Motorix.
