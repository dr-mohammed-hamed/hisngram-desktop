---
name: coderabbit-guard
description: Strict CodeRabbit-grade code reviewer & AI failure-mode detector for PureGram Desktop (Unigram). Enforces mandatory Roslyn-MCP, AST-Grep, and Graphify tools to audit XAML UI lifecycle, C# async/await, DispatcherQueue marshaling, and TDLib client safety. Use when user says "coderabbit", "review PR", "audit changes", "coderabbit-guard", "فحص الكود قبل الـ commit", or asks for deep strict AI code review.
---

# CodeRabbit Guard (Windows Desktop & Unigram Agentic Reviewer)

## Overview

`coderabbit-guard` performs strict, multi-agent AI code reviews tailored for PureGram Desktop (Unigram). It replicates CodeRabbit's deep inspection pipeline without external paid APIs by combining git diff chunk parsing with **Mandatory Tool Enforcement**:
1. **`roslyn-mcp`**: Compiler-level symbol tracing, type contracts, and cross-project reference verification.
2. **`ast-grep`**: Structural syntax pattern validation across C#, XAML, and C++.
3. **`graphify`**: Architectural topology, God Node impact mapping, and blast radius calculation.
4. **MSBuild**: Static compiler diagnostics and Roslyn analyzers.

---

## Mandatory Review Workflow

When triggered (e.g. before `git commit` or when reviewing changes):

1. **Diff Retrieval & Layer Chunking**:
   - Extract staged/unstaged changes or target commit diff.
   - Categorize changed files into: Native/TDLib Layer (`Libraries/tdlib`, `Telegram/Td/`, `Telegram.Native`), ViewModel/State Layer (`Telegram/ViewModels/`, `Services/`), and UI Layer (`Telegram/Views/`, `Telegram/Controls/`, `Themes/`).

2. **Architectural Blast Radius Mapping (`graphify`) — MANDATORY**:
   - Query `graphify-out/graph.json` to map affected nodes and communities.
   - Flag if modified components connect to core God Nodes (`IClientService`, `Telegram.Td.Api`, `MessageViewModel`, `DialogViewModel`, `Telegram.Navigation`).

3. **Compiler Symbol & Reference Tracing (`roslyn-mcp`) — MANDATORY**:
   - For every modified method, property, or class, invoke `roslyn-mcp` (`find-references`, `get-symbol-info`).
   - Verify that NO external call sites across `Telegram.slnx` or `Telegram.Modern.csproj` were broken by parameter changes or signature shifts.

4. **Structural AST Pattern Scanning (`ast-grep`) — MANDATORY**:
   - Use `ast-grep` to verify:
     - Zero `async void` declarations (outside top-level XAML event handlers).
     - Proper exception handling in async methods calling TDLib.
     - Unhooked event subscriptions in XAML code-behind or ViewModels.
     - Zero uncurated raw hex color strings in XAML views.

5. **Static Linter & Compiler Pass**:
   - Run MSBuild check or PowerShell build (`.\Build.ps1` or `msbuild Telegram.slnx /t:Telegram /p:Configuration=Debug`) to capture compiler & Roslyn analyzer warnings.

6. **Parallel Subagent Audit**:
   Spawn 3 parallel subagents using roles defined in [references/subagents-roles.md](references/subagents-roles.md):
   - **Subagent A (Security, TDLib & Protocol Safety)**: Uses `ast-grep` & `roslyn-mcp` for TDLib client parameters, API credentials protection, exception handling, and data leaks.
   - **Subagent B (Concurrency, Thread Safety & Memory Leaks)**: Uses `roslyn-mcp` & `ast-grep` for blocking calls on UI thread (`.Result`/`.Wait()`), worker thread offloading, marshaling via `DispatcherQueue` / `Execute.BeginOnUIThread()`, XAML event unhooking on unload, and **Mandatory Red-Teaming Audit** (3 scenarios: rapid duplicate actions, network timeouts, stale cache).
   - **Subagent C (API Contracts & Design System Compliance)**: Uses `roslyn-mcp` for method signature changes and broken call sites, and `ast-grep` for **STRICT compliance with XAML theme resources (`Themes/Theme.xaml`)**.

7. **Framework-Specific Guardrails**:
   Apply rules from [references/unigram-csharp-checks.md](references/unigram-csharp-checks.md).

8. **Synthesis & Severity Rating**:
   Consolidate findings into a clean report:
   - `[CRITICAL]`: Must fix before commit (UI thread blocking, event handler memory leaks in XAML, app crash, broken contracts, reflection/trimming violations in NativeAOT).
   - `[MAJOR]`: Maintainability/performance risk (swallowed errors, UI freeze on worker thread, missing cancellation token on long tasks).
   - `[MINOR]`: Code style & minor optimization.
   Provide exact code replacement diffs for all `[CRITICAL]` and `[MAJOR]` findings.

## Output Format

Report findings using:
- Priority breakdown (`[CRITICAL]`, `[MAJOR]`, `[MINOR]`).
- Exact file path & line numbers `[file_basename](file:///path/to/file#L10-L25)`.
- Tool proof (trace from `roslyn-mcp`, `ast-grep`, or `graphify`).
- Root cause explanation.
- Drop-in git diff replacement.
