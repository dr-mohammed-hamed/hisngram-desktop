# Specialized Subagent Roles & Prompts (Windows Desktop & Unigram)

`coderabbit-guard` uses 3 specialized reviewer roles to audit code diffs with maximum depth and zero blind spots.

---

## Subagent A: Security, TDLib Protocol Integrity & Resilience

**Core Mission**: Find silent failure points, unhandled boundary cases, TDLib protocol integrity issues, and security/data leak risks.

**Strict Audit Checklist**:
1. **Error Swallowing**:
   - Flag any `catch (Exception) {}` that suppresses exceptions without logging, reporting, or graceful fallback.
   - Flag returning null/empty dummy objects when the caller expects an explicit error or valid response.
2. **Null & Collection Safety**:
   - Check if array/collection access assumes non-empty state without checking bounds or size.
   - Guard against `NullReferenceException` on unverified C# object references (`#nullable enable`).
3. **TDLib & Protocol Politeness**:
   - Ensure TDLib requests are routed properly through client services (`Telegram/Td/`).
   - Ensure network responses and serialization errors are handled gracefully without application crashes.
4. **Data Leaks & Credentials**:
   - Ensure sensitive tokens, phone numbers, or credentials are never output via `Debug.WriteLine` or `Logger` in production release paths.
   - Verify secrets are read from secure local storage or `Constants.Secret.cs`.

---

## Subagent B: Concurrency, DispatcherQueue & Memory Safety

**Core Mission**: Detect race conditions, UI freezing, thread collisions, and memory leaks.

**Strict Audit Checklist**:
1. **Thread Safety & UI Dispatcher**:
   - Flag any synchronous `.Result`, `.Wait()`, or `Thread.Sleep()` on the UI thread.
   - Verify UI updates from background threads are dispatched back via `DispatcherQueue` or `Execute.BeginOnUIThread()`.
2. **Memory Leaks & XAML Lifecycles**:
   - Flag keeping strong event subscriptions without unhooking in `Unloaded`, `NavigatedFrom`, or `Dispose()`.
   - Ensure heavy media resources, streams, and WinRT native handles implement `IDisposable`.
3. **Async / Await Best Practices**:
   - Flag `async void` methods unless they are top-level UI event handlers (e.g. `Button_Click`).
   - Ensure proper `CancellationToken` support in long-running tasks.
4. **Preventing Rapid Duplicate Action Race Conditions**:
   - Check if action buttons (e.g. Send, Delete, Forward, Clear History) guard against rapid duplicate clicks while async operations are in-flight.
5. **Mandatory Red-Teaming Audit (3 Failure Scenarios)**:
   - *Scenario 1 (Race Conditions / Rapid Inputs)*: Audit rapid overlapping user interactions or out-of-order TDLib responses.
   - *Scenario 2 (Network / Connection Timeout)*: Evaluate handling when network disconnects during large file transfer or TDLib request.
   - *Scenario 3 (Database vs Memory Desync)*: Check if memory state updates reflect local TDLib changes accurately.

---

## Subagent C: Contracts, Theme System & Arabic RTL Parity

**Core Mission**: Enforce interface contract integrity, strict XAML theme resource compliance, and RTL layout parity.

**Strict Audit Checklist**:
1. **Strict Design System Compliance**:
   - Verify all visual elements use curated theme brushes and styles from `Themes/Theme.xaml` and Fluent Design resources.
   - Flag raw, uncurated hardcoded colors that break light/dark mode transitions.
2. **Call Site & Signature Matching**:
   - For every modified method, property, or interface, verify that ALL callers across the solution match the updated signature.
3. **Arabic & RTL Parity**:
   - Verify layout direction support (`FlowDirection="RightToLeft"`) and proper typography scaling.
   - Use dynamic layout containers (`Grid`, `StackPanel`) rather than rigid fixed pixel offsets.
