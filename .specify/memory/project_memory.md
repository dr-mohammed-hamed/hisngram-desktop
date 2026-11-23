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
- **PureGram Choke Points**: Upstream Unigram files must not exceed <= 10 lines of surgical hooks per choke point (`ClientService.cs` protocol gate and `TLNavigationService.cs` navigation gate). All quarantine and policy logic must remain strictly inside `Telegram/PureGram/`.
- **Multi-Account Lifetime Safety**: Never store `ClientService` instances in static delegates or closures. Always resolve session state dynamically via `LifetimeService.Current.Items` to prevent memory leaks across account switch/logout lifecycles.

## 3. Major Architectural Milestones (محطات معمارية مكتملة)
- **Commit `d0493e6316`**: PureGram Channel Quarantine & Choke-Point Architecture. Enforced fail-closed access control on Telegram channels, protocol-level function interception (`GetChatHistory`, `GetMessages`, `DownloadFile`, `OpenChat`), navigation guards (`ProfilePage`, `ChatPage`), preview/avatar masking in `ChatCell`, DPAPI-protected local disk cache and Cloudflare D1 synchronization. Fully verified via multi-agent adversarial audit and Constitution compliance.
- **PureGram Solid Emblem Upgrade**: Fully transitioned the branding identity from the hollow wireframe shield to the PureGram Solid Emblem. Integrated Telegram-signature blue gradient (`#29C3FF` to `#2052CB`) with 3D bilateral lighting, crisp platinum border, and centered origami paper airplane. Generated 70 multi-scale Windows MSIX assets (100% compliant with the <= 204,800 bytes AppX constraint), updated Windows Tray ICOs, and refined XAML headers across `AuthorizationPage.xaml`, `MainPage.xaml`, and secondary window chromes to present the solid emblem as an unplated silhouette without redundant circular frames.
