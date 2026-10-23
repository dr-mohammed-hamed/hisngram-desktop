---
name: multi-agent-reviewers
description: Multi-pass adversarial code review, automated bug-hunting, surgical fixing, and constitution auditing loop powered by specialized subagents with full parent permissions, mandatory Roslyn-MCP, AST-Grep, and Graphify tool enforcement. Use when user says "multi-agent-reviewers", "multi agent review", "راجع الكود عبر الوكلاء", "فحص متعدد الوكلاء", or after completing a feature to ensure 0 critical/major issues and constitution compliance before commit.
---

# Multi-Agent Reviewers (نظام المراجعة والتدقيق متعدد الوكلاء الهرمي لسطح المكتب)

## 📌 نظرة عامة والمعمارية

تقوم هذه المهارة بتحويل الوكيل الرئيسي إلى **قائد ومدير عام (Leader Agent)** يدير دورة مراجعة مغلقة وشجرة هرمية من الوكلاء الفرعيين المزودين بـ **كامل صلاحيات الوكيل الأم** (`enable_write_tools: true`, `enable_subagent_tools: true`, `enable_mcp_tools: true`) مع **إلزامية استخدام أدوات استخبارات الأكواد (`roslyn-mcp`, `ast-grep`, `graphify`)**.

تعتمد المهارة مبدأ **التفريع الشجري الذكي المشروط (Adaptive Tree Delegation)** لمشروع PureGram Desktop:
1. **Subagent 1: الفاحص التشكيكي العام (Lead Adversarial Auditor)** — يدير الفحص التشكيكي الصارم للفلاتر الستة باستخدام `roslyn-mcp` و `ast-grep` ومطابقة خريطة `graphify`، ويفرع وكلاء فرعيين للمستوى الثاني في المهام الكبيرة.
2. **Subagent 2: المصلح الجراحي (Surgical Fixer)** — يمتلك صلاحيات الكتابة الحصرية لتطبيق الإصلاحات الدقيقة وفق الدستور دون المساس بباقي الكود.
3. **Subagent 3: المدقق الدستوري (Constitution Auditor)** — يتحقق إجبارياً من التوافق التام مع ميثاق المشروع المحلي (`.specify/memory/constitution.md`) واستخدام الأدوات الإلزامية.

---

## 🌳 مخطط سير العمل الشجري والدائري المغلق (Adaptive Gauntlet Loop)

```mermaid
flowchart TD
    A[طلب المراجعة / انتهاء التعديل] --> Pre[فحص نطاق التأثير عبر graphify]
    Pre --> B{هل التعديل متعدد الطبقات أو متصل بـ God Node؟}
    
    B -- نعم: تفريع شجري هرمي -- --> D1[Lead Auditor: يفرع 3 وكلاء متخصصين بالتوازي Tier 2]
    D1 --> SubTDLib[Child 1A: فاحص بروتوكول TDLib و C++/WinRT عبر roslyn-mcp]
    D1 --> SubState[Child 1B: فاحص التزامن و Dispatcher عبر ast-grep & roslyn-mcp]
    D1 --> SubUI[Child 1C: فاحص واجهات XAML وموارد الثيمات و RTL عبر ast-grep]
    SubTDLib & SubState & SubUI --> D1Report[تجميع التقرير التشكيكي المدعوم بأدلة الأدوات]
    
    B -- لا: تعديل بسيط أو محدد -- --> D2[Lead Auditor: فحص تشكيكي مباشر بعمق 1]
    
    D1Report & D2 --> E{هل توجد أخطاء منطقية أو تسريبات؟}
    E -- نعم --> F{هل تجاوزنا 3 جولات؟}
    F -- نعم --> G[تدخل القائد المباشر لكسر الحلقة Circuit Breaker]
    F -- لا --> H[إطلاق Subagent 2: المصلح الجراحي Targeted Fix]
    H --> B
    
    E -- 0 أخطاء --> I[إطلاق Subagent 3: المدقق الدستوري الإجباري]
    I --> J{هل يوجد تعارض دستوري أو إهمال للأدوات؟}
    J -- نعم --> F
    J -- 100% متطابق --> K[فحص القائد المستقل: تشغيل البناء MSBuild / PowerShell]
    K --> L[توليد التقرير التنفيذي Artifact وطلب إذن الـ Commit]
```

---

## ⚙️ إعداد الصلاحيات الإلزامي لجميع الوكلاء

عند استدعاء أو تعريف أي وكيل فرعي، يتم تمرير كامل حزمة الصلاحيات:
```json
{
  "enable_write_tools": true,
  "enable_subagent_tools": true,
  "enable_mcp_tools": true
}
```

---

## 📋 مراحل التنفيذ التفصيلية

### المرحلة 0: فحص البيئة ونطاق التأثير (Pre-flight Gate)
- الاستعلام الإلزامي من خريطة `graphify` (`graphify-out/graph.json`): هل تلمس الملفات المعدلة أياً من العقد المركزية (`IClientService`, `Telegram.Td.Api`, `MessageViewModel`, إلخ)؟
- فحص حجم وتعقيد التعديلات (`git status` و `git diff --stat`) لتحديد وضع التفريع (شجري هرمي أم مباشر).

---

### المرحلة 1: إطلاق الفاحص التشكيكي (Lead Adversarial Auditor)
يطلق الوكيل الرئيسي الوكيل الأول بكامل الصلاحيات وبحقن الـ Prompt الموجود في:
📄 [references/adversarial-auditor-prompt.md](references/adversarial-auditor-prompt.md).

#### 🔀 التفريع الشجري المشروط للمستوى الثاني (Tier 2 Child Subagents):
إذا كانت التعديلات تشمل **أكثر من طبقتين** أو تتصل بـ God Node، يقوم `Lead Auditor` تلقائياً بتفريع 3 وكلاء متخصصين:
1. **Child 1A (TDLib & Native Protocol Auditor)**:
   - استخدام `roslyn-mcp` لفحص استدعاءات TDLib (`Telegram/Td/`) والتحقق من التراجع الآمن عند انقطاع الاتصال.
   - فحص إدارة المؤشرات الأصلية في C++/WinRT والتأكد من عدم وجود تسريبات ذاكرة غير مدارة.
2. **Child 1B (Concurrency & ViewModel Auditor)**:
   - استخدام `ast-grep` لكشف أي دوال `async void` غير مبررة في الـ ViewModels.
   - التحقق من ترحيل تعديلات الـ State لخيط الواجهة عبر `DispatcherQueue` أو `Execute.BeginOnUIThread()`.
   - استخدام `ast-grep` لفحص فك ربط الأحداث (Event Unsubscriptions) في `Unloaded` و `Dispose()`.
3. **Child 1C (XAML UI & Theme System Auditor)**:
   - استخدام `ast-grep` لمسح كافة ملفات XAML المعدلة والتأكد الصارم من عدم وجود ألوان صلبة (Hardcoded Hex Colors).
   - التحقق من استخدام `ThemeResource` ومفاتيح `Themes/Theme.xaml`.
   - فحص اتساق التخطيط من اليمين لليسار (`FlowDirection="RightToLeft"`).

---

### المرحلة 2: الإصلاح الجراحي وإعادة الفحص (Refinement Loop)
- **مبدأ الكاتب المنفرد (Single-Writer Safety)**: وكلاء التدقيق يقرؤون ويحللون فقط عبر الأدوات؛ بينما التعديل والكتابة محصورة في **Subagent 2 (Surgical Fixer)** لمنع أي تعارض.
- يطلق **Subagent 2 (Surgical Fixer)** باستخدام:
  📄 [references/surgical-fixer-prompt.md](references/surgical-fixer-prompt.md).
- **إعادة الفحص الإلزامية**: أي تعديل يُجريه المصلح يُعاد فحصه فوراً عبر **Lead Auditor** لضمان عدم توليد أي عيب جانبي.
- **قاطع الدورة (Circuit Breaker)**: حد أقصى 3 جولات تدقيق وإصلاح.

---

### المرحلة 3: التدقيق الدستوري والدورة المغلقة (Constitution Closed Loop)
- فور وصول الفاحص إلى **0 أخطاء**، يُطلق **Subagent 3 (Constitution Auditor)** باستخدام:
  📄 [references/constitution-auditor-prompt.md](references/constitution-auditor-prompt.md).
- إذا وجد أي مخالفة للدستور المحلي (`.specify/memory/constitution.md`) أو إهمال للتحقق عبر `roslyn-mcp` و `ast-grep`، تعود الدورة للمصلح الجراحي ثم يُعاد الفحص.

---

### المرحلة 4: التحقق التجريبي للقائد وبوابة الـ Commit (Commit Gate)
1. يقوم الوكيل الرئيسي بنفسه بتشغيل:
   - أمر البناء `powershell -File .\Build.ps1` أو `msbuild Telegram.slnx /t:Telegram /p:Configuration=Debug`.
   - التحقق من خلو المشروع تماماً من أي خطأ ترجمة (0 Compile Errors).
2. إنشاء ملف التقرير التنفيذي كـ **Artifact** باسم `audit_executive_report.md`.
3. التوقف التام وعرض رسالة في الشات تطلب من المستخدم صراحة:
   > *"تم الانتهاء من التدقيق والإصلاح الدستوري لـ PureGram Desktop بنجاح 100%. هل تأذن لي بعمل Commit للتغييرات؟"*
