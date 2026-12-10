# 🚗 Motorix — Motor Link (إعادة بناء من الصفر)

منصة معارض سيارات متعددة المستأجرين (SaaS) + سوق عام موثوق — **.NET 8 + Vue 3**.

> إعادة بناء نظيفة لنفس النظام السابق، بمعمارية Modular Monolith وتصميم ERD احترافي.
> النسخة السابقة تراكمت عليها مشاكل (B1–B15) — هذه النسخة تعالجها من الجذور.

---

## 📚 حزمة التخطيط (اقرأها أولاً)

| الملف | الوصف |
|-------|-------|
| [docs/01-project-plan.md](docs/01-project-plan.md) | خطة المشروع: الرؤية والنطاق والمتطلبات |
| [docs/02-erd.md](docs/02-erd.md) | ERD احترافي: مخططات Mermaid + قاموس البيانات (32 جدولاً) |
| [docs/03-implementation-phases.md](docs/03-implementation-phases.md) | خطة التنفيذ على 14 مرحلة (0–13) |
| [docs/04-architecture-and-stack.md](docs/04-architecture-and-stack.md) | المعمارية والتقنيات والنشر |
| [docs/05-fixes-vs-legacy.md](docs/05-fixes-vs-legacy.md) | إصلاحات النسخة القديمة (B1–B15 + GAPs) |
| [docs/schema.sql](docs/schema.sql) | DDL مرجعي (SQL Server) |

**الحالة:** مسودة للاعتماد — لم يبدأ الكود بعد. بعد الاعتماد نبدأ المرحلة 0 (التأسيس).

---

## 🏗️ التقنيات (مقترح)

- **باك:** ASP.NET Core 8 + EF Core 8 + SQL Server + JWT + FluentValidation + Swagger
- **فرونت:** Vue 3 + TypeScript + Vuetify 3 + Tailwind + Pinia + Axios (RTL + Dark Mode)
- **نشر:** فرونت على Vercel + API على مضيف .NET + SQL Server مدارة + Blob للصور

---

## 📄 الترخيص

جميع الحقوق محفوظة © 2026 — Motorix.
