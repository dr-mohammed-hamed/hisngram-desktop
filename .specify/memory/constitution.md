# Supreme Constitution — PureGram Desktop (Unigram)

Architectural guidelines, quality contracts, and platform standards for PureGram Desktop (Windows Telegram client).

---

## Principle I: Platform & Architecture Foundation (Windows XAML / C# / TDLib)
* **Core Framework**: C# on .NET 10 (Modern SDK) / .NET Native (Legacy UWP), WinUI, CsWinRT, and C++/WinRT native components.
* **Architecture Pattern**: MVVM (Model-View-ViewModel):
  - **View Layer**: XAML controls (`Telegram/Views/`, `Telegram/Controls/`), UserControls, and Templates.
  - **ViewModel Layer**: `Telegram/ViewModels/`, managing UI state, commands, and data aggregation.
  - **Core/Service Layer**: `Telegram/Services/`, `Telegram/Td/` interfacing with Telegram via TDLib (`Libraries/tdlib`).
  - **Native Layer**: `Telegram.Native` (C++/WinRT), `Telegram.Native.Calls` (VoIP/WebRTC), and `Libraries/tlottie`.
* **Zero Heavy Logic in Views**: UI code-behind files (`*.xaml.cs`) must strictly handle UI lifecycle, layout rendering, and animations. All state and network mutations must flow through ViewModels and Services.

---

## Principle II: Concurrency, Dispatcher & Async Discipline
* **UI Thread Safety**: Never block the UI thread with synchronous waits (`.Result`, `.Wait()`, or `Thread.Sleep()`).
* **UI Thread Marshaling**: Always dispatch UI updates from background threads via `DispatcherQueue` or `Execute.BeginOnUIThread()`.
* **Async/Await Standards**: Use `async Task` instead of `async void` (except for top-level UI event handlers). Always pass `CancellationToken` to cancellable async operations.

---

## Principle III: Memory Management & Leak Prevention
* **Event Handler Lifecycle**: Always unsubscribe event handlers in `Unloaded`, `NavigatedFrom`, or `Dispose()`. Prefer `WeakReferenceMessenger` or weak events for cross-component messaging.
* **Resource Disposal**: Implement `IDisposable` on objects holding unmanaged Win32/WinRT handles, streams, or TDLib client instances.
* **AOT & Reflection Safety**: Respect .NET Native and NativeAOT trimming rules. Avoid runtime reflection that depends on types stripped by ILC compiler without proper RD.xml / preserve attributes.

---

## Principle IV: Design System & Theming Integrity
* **Single Source of Truth**: UI styling and colors must reference XAML resource keys and brushes defined in `Themes/Theme.xaml` and system Fluent Design resources. Hardcoded hex colors in UI controls are strictly discouraged.
* **Full RTL & Typography**: Support Right-to-Left (`FlowDirection="RightToLeft"`) natively across all layouts and Arabic typography.

---

## Principle V: Verification & Build Gate
* **Validation**: Run project builds via PowerShell (`.\Build.ps1` or `.\Build.Modern.ps1`) or Visual Studio MSBuild (`msbuild Telegram.slnx`).
* **Production Integrity**: No `// TODO` or partial code stubs. Deliver complete, type-safe, and robust code.

---

## Principle VI: PureGram Domain & Choke-Point Architecture (معمارية بيورجرام ونقاط الاختناق)
* **Core Mission & Values**: PureGram Desktop is an Islamic-values-aligned, privacy-first Windows Telegram client dedicated to lowering the gaze (*Ghad al-Basr*), eliminating unmonitored channels, and restricting search to user-owned data.
* **Strict Prohibition of Scattered Modifications (حظر التعديل الموزع العشوائي)**:
  - All AI agents and developers are **STRICTLY FORBIDDEN** from scattering custom policy, filtering, or quarantine logic across general Views, ViewModels, or Controls.
  - All custom domain models, gates, policy services, and resources MUST reside inside `Telegram/PureGram/`.
* **The Two Immutable Choke Points (نقطتا الاختناق الحاكمتان)**:
  1. **Protocol & Network Gate**: Any server/network request blocking or sanitization MUST occur at [`Telegram/Services/ClientService.cs`](file:///d:/b/PureGram_Desktop/Unigram/Telegram/Services/ClientService.cs) (`Send` and `SendAsync`) routed through `PureSearchGate`.
  2. **Navigation & Access Gate**: Any chat, channel, or link quarantine MUST occur at [`Telegram/Common/TLNavigationService.cs`](file:///d:/b/PureGram_Desktop/Unigram/Telegram/Common/TLNavigationService.cs) (`NavigateToChat`) routed through `PureChannelAccessGate`.
* **Upstream Merge Resilience Contract (سلامة التحديثات الرسمية)**:
  - Hooks into Unigram original source files must be surgical and minimal (<= 10 lines per choke-point) to guarantee zero git merge conflicts when pulling upstream releases.
* **Fail-Closed Contract (الإغلاق الوقائي الحتمي)**:
  - Any server request or channel state that is unverified or blocked MUST fail closed immediately with a synthetic valid empty TDLib response (never throwing unhandled exceptions or returning null that hangs UI skeletons).

