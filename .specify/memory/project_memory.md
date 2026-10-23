# Project Architectural Memory — PureGram Desktop (Unigram)

## 1. Non-Negotiables (ثوابت معمارية غير قابلة للتفاوض)
- **Application Target**: Windows Desktop Telegram Client (Unigram).
- **Languages**: C# (.NET 10 / .NET Native / CsWinRT) and C++ (C++/WinRT / TDLib / WebRTC).
- **Core Engine**: Official Telegram Database Library (TDLib) via C++/WinRT interop (`Telegram.Native`).
- **UI Framework**: XAML, MVVM pattern, Theme resources (`Telegram/Themes/Theme.xaml`).
- **Build System**: PowerShell build scripts (`Build.ps1`, `Build.Modern.ps1`, `Build.Win32.ps1`) and MSBuild solutions (`Telegram.slnx`, `Telegram.Modern.slnx`, `Telegram.Win32.slnx`).

## 2. Hard-Learned Lessons (دروس مستفادة وأخطاء محظورة)
- **UI Thread Freezes**: Blocking the UI thread with synchronous `.Result` or `.Wait()` on TDLib async calls causes WinRT watchdog crashes.
- **XAML Event Handler Leaks**: Subscribing to ViewModel or Service events in XAML UserControls without unhooking on `Unloaded` leaks entire visual trees.
- **NativeAOT / .NET Native Trimming**: Types instantiated via reflection or JSON serialization must be preserved in packaging or CsWinRT projections.
- **Crash Triage**: Crash line numbers refer to the released build, not uncommitted working copy. Use `crashctl` to fetch and symbolicate stack traces against release PDBs.
