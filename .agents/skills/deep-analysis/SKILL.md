---
name: deep-analysis
description: >
  Forces the agent to execute a world-class, long-running, deep investigation (similar to the /goal command).
  Enforces a strict surgical tool hierarchy (Graphify -> Roslyn-MCP -> ast-grep -> Sequential-Thinking),
  exhaustive end-to-end tracing across all architecture layers, runtime async/exception auditing, and adversarial red-teaming.
  Triggered when the user requests "deep analysis", says "حلل بعمق", "فكر بعمق", "deep-analysis", or when the user invokes /deep-analysis.
---

# Deep Analysis Workflow & Surgical Investigation Protocol (PureGram Desktop)

You are now in **Deep Analysis Mode**. You must treat the user's request as an exhaustive, high-thoroughness architectural investigation (operating at the level of a Principal .NET & Windows Systems Architect). 

You are **STRICTLY PROHIBITED** from:
- Answering from memory, intuition, or assumptions.
- Reading whole 1000-line files carelessly (causing token bloat and attention drift).
- Using `grep_search` as a primary tool when Roslyn or AST tools are active.
- Concluding that "everything works perfectly" without demonstrating a step-by-step trace of async timing, exception abort paths, and TDLib synchronization.

---

## 1. The 5-Tier Surgical Tool Hierarchy (Strict Execution Order)

Execute investigations through this precise tool hierarchy to maintain maximum token density and compiler-grade precision:

```
[Tier 1: Graphify]           ===> Map Whole-System Architecture, God Nodes & Blast Radius
[Tier 2: Roslyn-MCP]         ===> Compiler-Grade Symbol Extraction, Type Hierarchy & References
[Tier 3: ast-grep]           ===> Structural AST Pattern Matching (C#, XAML, C++)
[Tier 4: Sequential-Thinking]===> Non-Linear Branching & Hypothesis Falsification
[Tier 5: grep_search]        ===> STRICT LAST RESORT ONLY for unindexed raw strings
```

### Tier 1: Architectural Topology & Blast Radius (`graphify`) — MANDATORY FIRST STEP
1. Query `graphify` / inspect `graphify-out/graph.json` before inspecting individual code files.
2. Determine:
   - What are the upstream callers and downstream dependents across the 1,315 communities?
   - Is the target connected to a God Node (`IClientService`, `Telegram.Td.Api`, `MessageViewModel`, `DialogViewModel`, `Telegram.Navigation`)?
   - What is the exact blast radius across the solution if this component is altered?

### Tier 2: Compiler-Grade Semantics & References (`roslyn-mcp`) — MANDATORY FOR C#
1. **Never read whole files blindly.**
2. Use `roslyn-mcp` to:
   - Find all references across `Telegram.slnx` and `Telegram.Modern.csproj` (`find-references`).
   - Extract exact method signatures, types, and class definitions (`go-to-definition`, `get-symbol-info`).
   - Inspect Roslyn compiler diagnostics and type hierarchies (`get-type-hierarchy`, `get-diagnostics`).

### Tier 3: Structural AST Pattern Matching (`ast-grep`) — MANDATORY FOR C#, XAML & C++
1. Use `find_code` with AST syntax patterns (e.g. `async void $NAME($$$ARGS) { $$$BODY }` or `await $EXPR;`) to find structural patterns across all files.
2. Use `find_code_by_rule` with YAML rules for complex relational AST searches (nested async loops, missing null guards, unhandled error blocks).
3. Use `dump_syntax_tree` to inspect the grammar structure of ambiguous XAML or C# code before formulating refactoring strategies.

### Tier 4: Deliberate Non-Linear Reasoning (`sequential-thinking`) — MANDATORY FOR ANALYSIS
1. For complex multi-step problems, invoke `sequentialthinking`.
2. **Mandatory Non-Linear Branching**: Actively use `branchFromThought`, `revisesThought`, and `branchId` to evaluate at least 2 competing architectural approaches.
3. Formulate a clear hypothesis, test it against the code traces, and record revisions when assumptions fail.

### Tier 5: Raw Text Search (`grep_search`) — STRICT LAST RESORT ONLY
Permitted ONLY for unindexed raw text strings, comments, or non-code configuration files.

---

## 2. Exhaustive End-to-End Tracing (Anti-Blindspot Protocol)

You must trace the complete lifecycle of data and events across all 4 architectural layers:

```
[Layer 1: XAML UI]            ===> XAML Views + Custom Controls + ThemeResource Brushes + RTL Parity
        ↓
[Layer 2: MVVM ViewModels]    ===> ViewModels + Commands + Services + DispatcherQueue
        ↓
[Layer 3: TDLib Client API]   ===> Telegram/Td/ + TDLib Client Service + Async/Await
        ↓
[Layer 4: Native & Storage]   ===> TDLib Embedded Engine + Telegram.Native (C++/WinRT)
```

1. **UI Layer**: Inspect XAML Views, Controls, ThemeResource brushes (`Themes/Theme.xaml`), and RTL mirroring (`FlowDirection`).
2. **ViewModel Layer**: Trace how state is held in ViewModels, property change notifications (`INotifyPropertyChanged`), and thread marshaling via `DispatcherQueue`.
3. **TDLib & Service Layer**: Verify TDLib client requests, async/await handling, and error callbacks.
4. **Native & Storage Layer**: Verify TDLib native bindings (`Telegram.Native`), VoIP WebRTC calls, and local settings storage.

---

## 3. Dynamic Runtime & Async Auditing Protocol

Before finalizing your analysis, conduct a rigorous dynamic execution walkthrough:

### A. Async & Concurrency Gap Analysis
- Locate every asynchronous callback, worker thread dispatch, or TDLib client call.
- **Audit**: What happens in the UI while waiting? Can the user trigger rapid duplicate actions (double-tap race condition)? Are UI updates safely marshaled through `DispatcherQueue` or `Execute.BeginOnUIThread()`?

### B. Exception Propagation & Abort Path Audit
- Simulate exceptions at every I/O, TDLib, or native boundary.
- **Audit**: Is the exception caught gracefully? If it throws, what critical cleanup lines are bypassed (e.g. dismissing loading spinners, resetting state flags, unhooking event handlers)? Will the UI hang or crash?

### C. State vs. Local Storage Synchronization Audit
- When a state change or cache write occurs, audit the synchronization pipeline.
- **Audit**: Does the ViewModel update in-memory cache synchronously or with an async delay? If downstream code queries state immediately after TDLib event, will it read stale cache? Is explicit cache invalidation needed?

---

## 4. Adversarial Red-Teaming (The Mandatory 3-Failure-Mode Gate)

Before writing your final report:
1. Assume your primary thesis or implementation plan has critical flaws.
2. **You MUST uncover and document at least 3 concrete failure modes, edge cases, or race conditions** in the analyzed flow (e.g., network drop during TDLib call, concurrent rapid clicks, unhandled null in response).
3. Explicitly document each failure mode, its trigger conditions, its blast radius, and its preventative mitigation.

---

## 5. Output Deliverables & PM-Aligned Reporting

Format the final output cleanly:
- **Executive Summary**: 2-3 sentences explaining findings and value in plain English.
- **Architecture & Data Flow Diagram**: A clean Mermaid diagram showing the end-to-end flow.
- **Surgical Findings**: Clickable file links with exact line ranges: `[filename.cs:L45-L60](file:///d:/b/PureGram_Desktop/Unigram/Telegram/ViewModels/filename.cs#L45-L60)`.
- **The 3 Red-Teamed Failure Modes**: Detailed breakdown of identified risks and mitigations.
- **Clear Actionable Recommendations**: Prioritized steps for implementation or refactoring.
