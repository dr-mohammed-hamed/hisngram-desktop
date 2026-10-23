# PureGram Desktop (Unigram) Architecture Guardrails

This reference document outlines specific anti-patterns and failure modes unique to Windows Desktop, .NET, and Unigram codebase.

---

## 1. UI Layer & XAML Anti-Patterns

### Anti-Pattern 1.1: Blocking the UI Thread
- **Defect**: Calling `.Result`, `.Wait()`, `Task.WaitAll()`, or `Thread.Sleep()` on the UI thread during async TDLib or file operations.
- **Impact**: UI freezes, app stops responding, and Windows watchdog terminates the process.

### Anti-Pattern 1.2: Event Handler Leaks
- **Defect**: Subscribing to ViewModel, Service, or static events inside a XAML `UserControl` or `Page` without unsubscribing in `Unloaded` or `NavigatedFrom`.
- **Impact**: The garbage collector cannot reclaim the control, leading to massive memory leaks as users navigate between chats.

### Anti-Pattern 1.3: Async Void Misuse
- **Defect**: Declaring non-event handler methods as `async void` instead of `async Task`.
- **Impact**: Unhandled exceptions inside `async void` crash the process immediately without being catchable by the caller.

### Anti-Pattern 1.4: Hardcoded Colors & Theme Bypass
- **Defect**: Using raw hex colors in XAML elements instead of `ThemeResource` references to brushes defined in `Themes/Theme.xaml`.
- **Impact**: Breaks dynamic theme switching between Light, Dark, and Night modes.

---

## 2. TDLib & Data Layer Anti-Patterns

### Anti-Pattern 2.1: Swallowing TDLib Errors
- **Defect**: Catching TDLib error responses or RPC failures without updating UI state or notifying the user.
- **Impact**: The UI remains in an infinite loading state or silent failure mode.

### Anti-Pattern 2.2: Unhandled Disconnection / Timeout
- **Defect**: Failing to handle network drops during file downloads or large media uploads.
- **Impact**: Resources remain hung, tasks never complete, and UI controls remain locked.

---

## 3. NativeAOT & .NET Native Anti-Patterns

### Anti-Pattern 3.1: Untracked Reflection in NativeAOT
- **Defect**: Using reflection (`Type.GetType()`, dynamic member access) on types not preserved in packaging or CsWinRT projections.
- **Impact**: NativeAOT compiler (ILC) trims the type/members, causing runtime `MissingMetadataException` or `NullReferenceException` in release builds.

### Anti-Pattern 3.2: Native Memory Leaks in C++/WinRT Interop
- **Defect**: Failing to release native buffers, audio streams, or WebRTC call handles in `Telegram.Native`.
- **Impact**: Unmanaged memory accumulation and crashes during extended audio/video calls.
