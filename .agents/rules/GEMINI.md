# Workspace Rules & Quality Standards — PureGram Desktop (Unigram)

Strict guidelines, architecture contracts, and mandatory tool enforcement for developer agents in this workspace.

---

## 1. Constitution & Architectural Foundation
* **Mandatory Session Boot Hook (إقلاع الجلسة الإلزامي)**: Before proposing any architectural plan, answering queries, or writing code in a new session, the agent **MUST** immediately inspect [.specify/memory/constitution.md](file:///.specify/memory/constitution.md) to ground itself in the Project Manager's decisions, Unigram architecture integrity, and single-source-of-truth theme contracts.
* **Constitution Supreme**: Read and strictly follow [.specify/memory/constitution.md](file:///.specify/memory/constitution.md) before research, design, or implementation.
* **PureGram Desktop Architecture (Unigram)**:
  - `UI Layer`: XAML Views (`Telegram/Views/`), Custom Controls (`Telegram/Controls/`), UserControls, and MVVM DataTemplates.
  - `ViewModels & State`: `Telegram/ViewModels/`, `Telegram/Services/`, managing app state, navigation, and message flows.
  - `Network & Protocol`: Telegram Database Library (`Libraries/tdlib`), TDLib client bindings (`Telegram/Td/`), WebRTC calls (`Libraries/tgcalls`).
  - `Native Bridge`: `Telegram.Native` (C++/WinRT), `Telegram.Native.Calls`, and `Libraries/tlottie`.
  - `Storage Engine`: Embedded TDLib database engine and Windows `ApplicationData` / LocalSettings.
  - Zero heavy business logic or blocking queries inside XAML code-behind (`*.xaml.cs`).
* **Design System Single Source of Truth**: All UI components MUST reference XAML resource keys and brushes defined in `Themes/Theme.xaml` and Fluent Design resources. Hardcoded hex color codes in UI files are strictly discouraged.

---

## 2. Mandatory Codebase Intelligence & Tool Hierarchy (إلزامية أدوات الاستخبارات البرمجية)
The agent is **STRICTLY FORBIDDEN** from guessing types, signatures, or calling hierarchies, and **STRICTLY FORBIDDEN** from reading whole 1,000+ line files blindly when targeted symbol extraction is possible.

All investigation and auditing MUST follow this mandatory 5-tier pipeline:

1. **Topology & Blast Radius Mapping (`graphify`) — MANDATORY FIRST STEP**:
   - Query `graphify` and inspect `graphify-out/graph.json` to identify God Nodes (`IClientService`, `Telegram.Td.Api`, `MessageViewModel`, `DialogViewModel`, `Telegram.Navigation`), cluster communities, and upstream/downstream dependents before touching code.
2. **Compiler-Grade Semantics & References (`roslyn-mcp`) — MANDATORY FOR C# & .NET**:
   - Use `roslyn-mcp` as the primary engine for C# symbols, finding all references across `Telegram.slnx` and `Telegram.Modern.csproj`, verifying type hierarchies, and inspecting compiler diagnostics.
3. **Structural AST Pattern Matching (`ast-grep`) — MANDATORY FOR C#, XAML & C++**:
   - Use `ast-grep` (`find_code`, `find_code_by_rule`, `dump_syntax_tree`, `rewrite_code`) to locate syntactic patterns across the entire codebase (e.g., detecting `async void`, unhandled exceptions in async methods, unhooked event handlers, or raw hex color attributes in XAML).
4. **Deliberate Non-Linear Reasoning (`sequential-thinking`) — MANDATORY FOR ARCHITECTURE & AUDITING**:
   - For complex architectural decisions, refactoring, and red-teaming, invoke `sequentialthinking` to evaluate competing hypotheses, branch from alternative thoughts, and verify edge cases.
5. **Raw Text Search (`grep_search`) — STRICTLY LAST RESORT ONLY**:
   - Permitted ONLY for unindexed raw text strings, comments, or non-code configuration files. Blindly using `grep_search` to trace C# symbols when `roslyn-mcp` or `ast-grep` are available is a direct protocol violation.

* **End-to-End Tracing (Anti-Blindspot)**: Trace complete flow across XAML Views, ViewModels, TDLib layer, and Native C++/WinRT interop. Never inspect snippets in isolation.
* **Concurrency & Queue Politeness**: Respect Windows UI Dispatcher model. Perform all I/O and network operations asynchronously via `async Task`, and dispatch UI mutations back via `DispatcherQueue` or `Execute.BeginOnUIThread()`.

---

## 3. Platform Standards (Windows Desktop / .NET / XAML)
* **Threading & Lifecycle Safety**:
  - Never block the UI thread (`.Result`, `.Wait()`, `Thread.Sleep()`).
  - Prevent memory leaks: Unhook event handlers in `Unloaded`, `NavigatedFrom`, or `Dispose()`.
  - Support RTL (Right-to-Left) natively across all layouts (`FlowDirection="RightToLeft"`) and Arabic typography.
* **AOT & Trimming Safety**:
  - Respect .NET Native and NativeAOT reflection trimming rules. Ensure any type accessed reflectively is preserved in CsWinRT projections.
* **Error Handling & Resilience**:
  - Wrap file operations, native interop calls, and network parsing in proper `try-catch` blocks.
  - Never crash the application on unexpected server responses or network dropouts; provide graceful recovery states.

---

## 4. Mandatory Code Quality & Safety Standards
* **Strict Null Safety**: Protect against `NullReferenceException` with explicit guards and verified checks (`#nullable enable`).
* **Native & C++/WinRT Stability**: Do not modify C/C++ native code (`Telegram.Native`, `Libraries/tdlib`) unless explicitly specified in an approved task.
* **Production-Ready & Zero Placeholders**: No `// TODO` or partial code stubs. Write complete, robust, production-ready code.
* **Verification Gate**: Run PowerShell build scripts (`.\Build.ps1`, `.\Build.Modern.ps1`) or `msbuild Telegram.slnx` to ensure zero compiler errors or regressions.

---

## 5. Planning, Ambiguity Gate & Execution Protocol
* **Ambiguity Gate**: If requirements have multiple interpretations or confidence is < **85%**, stop and ask targeted questions or recommend `/grill-me`. Never make silent assumptions on core features.
* **Self-Critique (Red-Teaming)**: Before presenting any plan or completing an analysis, identify at least 3 potential failure modes, race conditions, or edge cases and address them.
* **Subagent Delegation & Governance**:
  - Always grant full capabilities (`enable_write_tools: true`, `enable_subagent_tools: true`, `enable_mcp_tools: true`) when defining or invoking subagents.
  - **Zero-Improvisation Blueprint**: The Leader Agent MUST provide an exhaustive architectural spec in the executor's prompt.
  - **Leader Pre-Audit Git Diff Gate**: Before dispatching code to auditors, the Leader MUST inspect `git diff` for scope creep, debug litter (`Console.WriteLine`, `Debug.WriteLine`), and partial implementations.
  - **Auditor Sanctity**: Never kill or terminate auditing subagents prematurely. They must run their full test matrix to completion.

---

## 6. Communication & Reporting (Caveman + PM-Focused)
* **Caveman Mode (Active on Demand)**: Compressed, direct, no filler words, no pleasantries. Preserve 100% technical precision.
* **Artifact Protocol**: Never re-summarize artifact contents in chat; point directly to the created/updated artifact file.
* **PM-Focused Verification**: Frame user updates around functionality and clear, actionable manual verification steps.