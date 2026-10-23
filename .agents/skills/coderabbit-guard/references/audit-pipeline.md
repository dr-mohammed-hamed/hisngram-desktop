# CodeRabbit Audit Pipeline Details (Windows Desktop & Unigram)

This reference file defines the 5-stage automated audit pipeline used by `coderabbit-guard` for PureGram Desktop (Unigram).

---

## Stage 1: AST-like Diff Retrieval & Layer Chunking

1. Retrieve active git changes:
   - For working directory: `git diff HEAD` or staged `git diff --cached`.
   - For specific commit: `git show <commit_hash>`.
2. Parse added/modified chunks:
   - Separate code diffs from project configurations (`*.csproj`, `Directory.Build.props`, `vcpkg.json`).
   - Group modified symbols (Classes, Interfaces, Views, ViewModels, Services, Controls).
3. Classify file layer:
   - **Native/TDLib Layer**: `Telegram/Td/`, `Libraries/tdlib`, `Telegram.Native`.
   - **ViewModel/State**: `Telegram/ViewModels/`, `Telegram/Services/`, `Telegram/Navigation/`.
   - **UI/Presentation**: `Telegram/Views/`, `Telegram/Controls/`, `Themes/Theme.xaml`.

---

## Stage 2: Mechanical Static Linter Pass

Execute MSBuild or PowerShell build via `run_command`:
- Filter output to only include compiler warnings (`CS...`, `CA...`) affecting changed files.
- Treat compiler errors as immediate `[CRITICAL]` failures.
- Treat Roslyn warnings (async void, unawaited tasks, missing null guards) as input context for Subagents.

---

## Stage 3: Mandatory Codebase Intelligence Pipeline (`graphify` + `roslyn-mcp` + `ast-grep`)

1. **Topology & Blast Radius Mapping (`graphify`) — MANDATORY**:
   - Query `graphify-out/graph.json` or run `graphify` for all modified file nodes.
   - Detect if modified symbols interface with critical God Nodes (`IClientService`, `Telegram.Td.Api`, `MessageViewModel`, etc.).
   - Trace upstream callers and downstream dependencies up to 2-3 levels deep.
2. **Compiler Symbol & Reference Tracing (`roslyn-mcp`) — MANDATORY**:
   - Query `roslyn-mcp` (`find-references`, `get-symbol-info`, `get-type-hierarchy`) for modified C# symbols.
   - Verify that caller sites across the solution compile against the updated signatures.
3. **Structural AST Pattern Scanning (`ast-grep`) — MANDATORY**:
   - Run `ast-grep` pattern queries across modified and neighboring files:
     - Detect `async void` outside UI event handlers.
     - Detect unhandled exceptions in async methods.
     - Detect hardcoded hex colors or direct brush bypasses in XAML.

---

## Stage 4: Subagent Execution Protocol

Subagents are executed in parallel (or sequential dedicated prompt blocks) with strict non-overlapping responsibilities:
- Subagent A: Focuses exclusively on Security, TDLib API Integrity, Exceptions, and Null Safety (using `ast-grep` & `roslyn-mcp`).
- Subagent B: Focuses exclusively on C# Concurrency, DispatcherQueue usage, and XAML Event Handler Leak Prevention (using `roslyn-mcp` & `ast-grep`).
- Subagent C: Focuses exclusively on API Contract Integrity, Signature Parity, and Strict Theme/Resource Compliance (using `roslyn-mcp` & `ast-grep`).

---

## Stage 5: Noise Reduction & Severity Deduplication

Before rendering the final report:
1. Deduplicate findings across subagents.
2. Filter out subjective style nitpicks unless explicitly requested.
3. Categorize severity:
   - `[CRITICAL]`: UI thread blocking (.Result/.Wait), XAML event memory leaks, hardcoded uncurated UI styling, app crashes, NativeAOT trimming breaks.
   - `[MAJOR]`: Silent exception swallowing, async void without catch, worker thread lockups.
   - `[MINOR]`: Redundant using directives, minor code duplication.
4. Output concise GitHub-flavored markdown with code diffs.
