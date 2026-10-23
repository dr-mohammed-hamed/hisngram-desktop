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
