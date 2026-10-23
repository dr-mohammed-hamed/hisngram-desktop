---
name: stop-think-search-and-plan
description: >
  Enforces a strict Zero-Code Pre-Flight protocol: Stop completely, think deeply via sequential-thinking MCP,
  search the web via DuckDuckGo MCP, verify existing codebase with LSP/AST/Graphify, interview the user via /grill-me (ask_question),
  build a comprehensive master plan, decompose into specialized subagents, and supervise/review every subagent before delivery.
  Writing code is strictly forbidden while this skill is active until explicit user approval is granted.
  Triggered when user says "stop,think,search and plan", "stop-think-search-and-plan", "/stop-think-search-and-plan", "توقف وفكر وابحث وخطط", "خطط قبل الكود", or when deep planning & user grilling is requested before implementation.
---

# 🛑 Stop, Think, Search and Plan (توقف، فكّر، ابحث وخطّط)

> **Core Philosophy**: Never write a single line of code until you have thought rigorously, searched thoroughly, verified existing code, grilled the user on every ambiguity, constructed an airtight plan, decomposed work into supervised subagents, and obtained explicit user approval.

---

## 🚫 The Iron Rule: ZERO CODE & STRICT GATE (القانون الحديدي)

When this skill is active in a conversation:
1. **ABSOLUTE CODE BAN**: You are **STRICTLY PROHIBITED** from calling `write_to_file`, `replace_file_content`, or running modifying/destructive shell commands on project source code during the planning phase.
2. **NO EXECUTION WITHOUT EXPLICIT PERMISSION**: You MUST NOT start any execution, code generation, or subagent implementation until the user explicitly reviews the plan and provides unequivocal approval (e.g. *"ابدأ"*, *"نفذ"*, *"Approved"*, *"Proceed"*).
3. **READ-ONLY EXPLORATION & ARTIFACTS ONLY**: You may only read files, search the web, query MCP servers, ask clarifying questions, and write plan/walkthrough artifacts (`implementation_plan.md`).

---

## 🧭 The 6-Stage Pre-Flight Blueprint

```mermaid
flowchart TD
    Start(["User Request / Task"]) --> S1["1. STOP (Zero-Code Lock)"]
    S1 --> S2["2. THINK (sequential-thinking MCP)"]
    S2 --> S3["3. SEARCH (duckduckgo-mcp-server)"]
    S3 --> S4["4. VERIFY CODE (LSP, Code-Index, Graphify, AST)"]
    S4 --> S5["5. INTERVIEW USER (ask_question / /grill-me)"]
    S5 --> S6["6. MASTER PLAN & SUBAGENT BLUEPRINT"]
    S6 --> Gate{"User Approval Gate"}
    Gate -- "User Approves" --> Exec["7. SUPERVISED SUBAGENT EXECUTION"]
    Gate -- "User Rejects / Edits" --> S5
```

---

## 🛑 المرحلة 1: STOP (توقف تماماً وقفل أدوات التعديل)
- Acknowledge the mode immediately.
- Lock down all code editing tools (`write_to_file`, `replace_file_content`).
- Enter **Planning Mode** and set context to pure discovery and architecting.

---

## 🧠 المرحلة 2: THINK (`thinking mcp` / `sequential-thinking`)
Before jumping to solutions, engage deliberate reasoning via `sequential-thinking`:

1. Call `call_mcp_tool` with `ServerName: "sequential-thinking"`, `ToolName: "sequentialthinking"`.
2. **Mandatory Non-Linear Exploration**:
   - Break down the problem into atomic logical components.
   - Generate at least **2 alternative architectural approaches** using `branchFromThought` and `revisesThought`.
   - Evaluate trade-offs, state persistence, backward compatibility, and complexity.
3. **Mandatory 3-Failure-Mode Red-Teaming**:
   - Identify 3 ways this feature/change could fail, cause race conditions, corrupt state, or introduce regressions.
   - Design explicit preventative mitigations for each failure mode.

---

## 🔍 المرحلة 3: SEARCH (`duckduckgo-mcp-server` & Official Docs)
Gather ground truth from external documentation and ecosystem best practices:

1. Call `call_mcp_tool` with `ServerName: "duckduckgo-mcp-server"`, `ToolName: "search"` / `ToolName: "fetch_content"` (or `search_web`).
2. Search queries must focus on:
   - Official library APIs, deprecations, and breaking changes in target package versions (.NET, Windows SDK, WinUI/XAML, TDLib).
   - Best practices for the requested feature (e.g. Windows XAML performance, DispatcherQueue thread marshaling, SQLite / TDLib client safety).
   - Proven UI/UX and Fluent Design architectural patterns for Windows desktop.

---

## 🔬 المرحلة 4: VERIFY EXISTING CODE (التأكد الجراحي من الكود الحالي)
Inspect the codebase thoroughly using surgical tools (strictly avoiding blind file reading):

```
[Tier 1: Graphify]            ===> Map System Topology, God Nodes & Blast Radius (graphify-out/graph.json)
[Tier 2: roslyn-mcp]          ===> Compiler-Grade C# Semantics, References & Callers (Telegram.slnx)
[Tier 3: ast-grep]            ===> Structural AST Pattern Matching across C#, XAML & C++
[Tier 4: sequential-thinking] ===> Deliberate Architectural Reasoning & Red-Teaming
[Tier 5: grep_search]         ===> LAST RESORT ONLY for unindexed raw strings
```

1. **Topology & Blast Radius**: Check `graphify` / knowledge graph (`graphify-out/`) for upstream callers and downstream dependents.
2. **Compiler-Grade Extraction**: Use `roslyn-mcp` (`find_references`, `find_callers`, `get_symbol_info`, `get_diagnostics`) to inspect C# contracts without guessing.
3. **Syntactic Patterns**: Use `ast-grep` (`find_code`, `dump_syntax_tree`) across C#, XAML, and C++ to verify structure and identify anti-patterns.
4. **End-to-End Trace**: Trace data flow across all layers:
   - **UI Layer**: XAML Views, Controls, RTL layout (`FlowDirection`), and ThemeResource brushes single source of truth.
   - **ViewModel & State Layer**: ViewModels, Services, thread marshaling via `DispatcherQueue` or `Execute.BeginOnUIThread()`.
   - **Network & Protocol Layer**: TDLib client bindings (`Telegram/Td/`) and C++/WinRT native bridge.
   - **Data Layer**: TDLib embedded database, local configuration, and secure storage.

---

## 🎙️ المرحلة 5: INTERVIEW USER via `/grill-me` (`ask_question`)
Never assume underspecified requirements. Conduct a structured interview:

1. Use the `ask_question` tool to present clear, structured questions to the user.
2. Walk down the decision tree systematically:
   - **Business Rules & Constraints**: Telegram upstream integrity, data safety, permissions, and edge cases.
   - **UX & Workflows**: Screen transitions, error feedback, dialogs vs inline notifications, and RTL layout parity.
   - **Data Persistence**: Local cache behavior, sync conflict rules, and offline capabilities.
3. Guidelines for questions:
   - Group related questions or ask step-by-step.
   - Always prefix your recommended answer with `(Recommended)`.
   - Never ask trivial questions that can be answered by exploring the codebase.

---

## 📋 المرحلة 6: MASTER PLAN & SUBAGENT DECOMPOSITION
Compile all insights into the master implementation plan artifact:

1. **Create/Update Artifact**: Write to `implementation_plan.md` (`ArtifactMetadata: {RequestFeedback: true, UserFacing: true}`).
2. **Plan Structure**:
   - **Executive Summary & Business Value** (Plain Arabic / English for PM).
   - **Current Architecture vs Proposed Solution** (with Mermaid flow diagrams).
   - **3 Red-Teamed Failure Modes & Mitigations**.
   - **Surgical File Diff Blueprint** (`[NEW]`, `[MODIFY]`, `[DELETE]` with exact symbol paths).
   - **Subagent Task Breakdown** (Clear division of labor).
   - **Verification & Testing Plan** (PowerShell build script `.\Build.ps1`, PM verification steps).

### 🌳 Subagent Task Decomposition Schema
Structure the execution phase into specialized, parallelizable subagents:

| Subagent Role | Type / Name | Domain / Responsibilities | Supervision Gate |
|---|---|---|---|
| **Subagent 1: TDLib & Storage Specialist** | `self` / `storage-specialist` | TDLib client bindings, local storage, native caching | Review async bindings, verify disposal & thread safety |
| **Subagent 2: ViewModel & State Specialist** | `self` / `logic-specialist` | ViewModels, Services, DispatcherQueue marshaling | Review thread safety, UI thread handoffs, error handling |
| **Subagent 3: UI & XAML Specialist** | `self` / `ui-specialist` | XAML Views, Controls, ThemeResource brushes, RTL layout | Review theme resource usage, zero hardcoded colors, 60fps |
| **Subagent 4: Neutral Auditor** | `self` / `coderabbit-guard` | CodeRabbit-grade audit, security, concurrency, static analysis | Run MSBuild compilation, verify 0 errors |

---

## 🛡️ Supervised Subagent Execution Protocol (مراجعة الوكلاء)

Once user approval is granted, the Leader Agent executes the plan following strict supervision:

1. **Full Subagent Capabilities**: When defining or invoking subagents, equip them with full permissions:
   ```json
   {
     "enable_write_tools": true,
     "enable_subagent_tools": true,
     "enable_mcp_tools": true
   }
   ```
2. **Step-by-Step Leader Review**:
   - After each subagent completes its assigned task, the Leader Agent **must review its work** before launching the next subagent.
   - Leader inspects modified files, checks for adherence to Clean Architecture, Constitution principles, Theme resources, and null safety.
3. **Independent Empirical Verification Gate**:
   - The Leader Agent MUST run project compilation / build checks directly in the shell to confirm 0 errors.
   - Verify zero build regressions via `powershell -File .\Build.ps1` or `msbuild Telegram.slnx`.
4. **Iterative Fixing**: If any subagent introduces errors, syntax flaws, or broken builds, the Leader Agent immediately tasks a fixer or resolves it before presenting to the PM.

---

## 🚦 The Final Gate (بوابة إذن المستخدم)

> [!IMPORTANT]
> **STOP AND AWAIT USER APPROVAL.**
> After publishing the `implementation_plan.md` artifact:
> - Present the plan summary clearly to the user.
> - Provide the user with the action to approve or adjust the plan.
> - **DO NOT call any write tools or launch implementation subagents until the user explicitly confirms.**
