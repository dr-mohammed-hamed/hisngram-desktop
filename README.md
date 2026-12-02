<p align="center">
  <img src="Telegram/Assets/PureGram/puregram_emblem_shaded.png" alt="HisnGram Desktop Emblem" width="96" height="96">
</p>

<h1 align="center">HisnGram Desktop (حصن جرام)</h1>

<p align="center">
  <strong>An open-source, privacy-first, Islamic-values-aligned Telegram client for Windows</strong><br>
  Built on <a href="https://github.com/UnigramDev/Unigram">Unigram</a> (WinUI 3 / UWP / .NET 10 / TDLib) with a protocol-level, fail-closed content &amp; channel guard architecture (<code>Telegram/PureGram/</code>).
</p>

<p align="center">
  <a href="LICENSE"><img src="https://img.shields.io/badge/License-GPL--3.0-blue.svg" alt="License: GPL-3.0"></a>
  <img src="https://img.shields.io/badge/Platform-Windows%2010%2F11%20(x64%20%7C%20ARM64)-0078D6.svg" alt="Platform: Windows 10/11 x64 & ARM64">
  <img src="https://img.shields.io/badge/Stack-.NET%2010%20%7C%20WinUI%203%20%7C%20C%2B%2B%2FWinRT%20%7C%20TDLib-512BD4.svg" alt="Stack">
</p>

---

## Overview

**HisnGram Desktop** extends Unigram with an embedded, defense-in-depth moderation and distraction-reduction layer (`Telegram/PureGram/`). Rather than relying solely on UI hiding, HisnGram intercepts Telegram traffic at the **TDLib protocol choke point** (`ClientService.Send` / `SendAsync`, `ClientService.OnResult`, and file/stream readers), ensuring that unverified or blocked channels, public supergroups, and bots cannot leak messages, media, thumbnails, or notifications before verification.

- **Fail-Closed by Default:** Only entities explicitly resolved as `ALLOWED` can open or download media. Unscanned (`UNKNOWN`), in-flight (`SYNCING`), uncertain (`REVIEW`), and explicitly banned (`BLOCKED`) entities remain locked.
- **Private Chats Exempt:** One-to-one human private chats, basic groups, and secret chats are exempt from quarantine (with fail-closed protection for unloaded private peers until TDLib confirms whether the peer is a human or a bot).
- **Local-First & Resilient:** Works offline using a Windows DPAPI-encrypted (HMAC-SHA256 fallback) local rule cache, with optional cloud rule synchronization and on-demand multimodal AI inspection.

---

## Key Features

### 1. Fail-Closed Channel, Supergroup & Bot Guard

All five core policy flags in `Telegram/PureGram/Core/PurePolicy.cs` default to `true`:

| Policy Flag | Default | Effect |
| :--- | :---: | :--- |
| `IsChannelQuarantineActive` | `true` | Locks channels, public supergroups, and bots until verified as `ALLOWED`. |
| `IsGlobalSearchBlocked` | `true` | Disables global/public/server-side search while preserving local chat & contact search. |
| `IsStoriesBlocked` | `true` | Blocks all Stories & Live Stories across 48 TDLib RPCs and all UI surfaces. |
| `IsInlineBotsBlocked` | `true` | Disables inline bot queries, results, and switch-inline triggers. |
| `IsMiniAppsBlocked` | `true` | Blocks Telegram Mini Apps (`OpenWebApp`, `GetWebAppUrl`, `GetMainWebApp`, `GetGrossingWebAppBots`). |

### 2. Protocol-Level TDLib Interception & Media Lockdown

- **Outgoing RPC Choke Point (`PureChannelAccessGate`, `PuregramSearchGate`, `PureStoriesGate`):** Intercepts outgoing TDLib calls in `ClientService.Send` / `SendAsync` and synthesizes type-safe empty results or `Error` responses before requests reach the network—blocking history fetches, message sending/forwarding, pinned/scheduled messages, sponsored messages, inline queries, stories, and global discovery.
- **Inbound Stream Interception (`PuregramStreamInterceptor`):** Inspects incoming `UpdateNewMessage`, `UpdateChatLastMessage`, `UpdateMessageContent`, `UpdateNewChat`, `UpdateChatPhoto`, and `UpdateUser` (bots) at the entry of `ClientService.OnResult`. For any non-`ALLOWED` peer, all media/avatar file IDs are registered in `PuregramFileOriginTracker` and in-memory `Minithumbnail` previews are purged.
- **Download & Streaming Block (`PuregramFileOriginTracker`, `RemoteFileSource`, `MessageDelegate`):** Maps TDLib `fileId`s back to their canonical peer ID and blocks `DownloadFile`, byte-range reads (`OpenFileRead` / `RequestFileRead`), media streaming (`RemoteFileSource.Open`), auto-downloads, and file opening unless the peer is `ALLOWED` or under an active scoped inspection.

### 3. UI Masking, Live-Eject & Sanitization

- **In-Place Gate Overlay (`PuregramGateOverlay` & `PuregramGateViewModel`):** Full-bleed RTL Arabic overlay placed above `ChatView` (`ZIndex="100"`). Automatically hides chat content with zero flicker and supports **live-eject** via `ContentGuardManager.OnVerdictChanged` if a peer's verdict changes while open. Users can trigger an on-demand AI scan or copy diagnostic error details.
- **Navigation & Profile Gate (`PureGateDialog` & `TLNavigationService`):** Intercepts blocked sender/profile navigation and presents a guarded modal dialog (with an on-demand AI scan action for unscanned peers).
- **Chat List & Avatar Masking (`ChatCell`, `ProfilePicture`):** Replaces message previews of locked/blocked peers with masked Arabic status labels and swaps avatars/invite-link photos with lock or shield glyphs.
- **Forwarded Message Sanitization (`ContentGuardManager.SanitizeForwardedFromBlocked`, `MessageViewModel`):** Replaces messages forwarded from `BLOCKED` or `REVIEW` channels with a notice and strips reply markup.
- **Notification Suppression (`NotificationsService`):** Removes and suppresses desktop toast notifications originating from disallowed chats.

### 4. Brand Normalization, Protocol & Theme Support

- **Dynamic Brand Normalization (`PureBrandNormalizer` & `LocaleService`):** Rewrites legacy `Unigram` / `PureGram` tokens in TDLib language packs to `HisnGram` (or `حصن جرام` in Arabic) while preserving URLs and Telegram brand names.
- **Custom URI Scheme & Themes:** Registers the `hisngram:` URI protocol (mapped to `tg:`) and `.hisngram-theme` file association alongside `.unigram-theme`.
- **Isolated App Identity:** Unpackaged builds store local data under `%LOCALAPPDATA%\HisnGram` and register AUMID `HisnGram.Desktop`.

---

## Three-Tier Guard Architecture

```text
TDLib Updates / Outgoing RPCs / Navigation
                    │
                    ▼
┌─────────────────────────────────────────────────────────────┐
│ Tier 1: Local Fail-Closed Guard (0 ms, Offline-Capable)     │
│ • ContentGuardManager (O(1) RAM cache + DPAPI/HMAC cache)   │
│ • TelegramNativeGuardHelper (Scam/Fake & NSFW flags)        │
│ • PuregramStreamInterceptor & PuregramFileOriginTracker     │
│ • PureChannelAccessGate / PuregramSearchGate / StoriesGate  │
└──────────────────────────┬──────────────────────────────────┘
                           │ Cache Miss (UNKNOWN)
                           ▼
┌─────────────────────────────────────────────────────────────┐
│ Tier 2: Cloud Rule Sync & Single-Entity Failover            │
│ • Primary: Cloudflare Workers + D1 (PureCloudClient &       │
│   CloudflareDriver: GET/POST /channels, 20-min refresh)     │
│ • Failover: Supabase PostgREST (SupabaseDriver, read-only   │
│   single-channel fallback on Cloudflare network/HTTP error) │
└──────────────────────────┬──────────────────────────────────┘
                           │ Not Found (404) + User Scan
                           ▼
┌─────────────────────────────────────────────────────────────┐
│ Tier 3: On-Demand Multimodal AI Inspection                  │
│ • Scoped AsyncLocal PureInspectionScope (15 s) + 60 s       │
│   channel bypass for AIBotFetcher / AIChannelFetcher        │
│ • Primary: Cloudflare Guard Gateway (POST /inspect)         │
│ • Failover: Direct Google Gemini API (gemini-2.5-flash)     │
│ • Anti-Poisoning Verdict Engine → Publishes summary to D1   │
└─────────────────────────────────────────────────────────────┘
```

### Five-State Verdict Machine (`ChannelStatus`)

- **`ALLOWED`** — The only open state (`IsOpen == true`). For AI scans, requires `!HasError`, `!ShouldBan`, `Confidence >= 50`, and a non-empty `Reason` (anti-poisoning floor).
- **`BLOCKED`** — Explicitly banned. For AI scans, requires `ShouldBan == true` and `Confidence >= 80` (or an instant Tier-1 native/safety-filter hit at `100`).
- **`REVIEW`** — Fail-closed quarantine used for errors, low-confidence bans (`< 80`), unverified clean verdicts (`< 50` or empty reason), and newly discovered bots awaiting inspection.
- **`SYNCING`** — In-flight cloud lookup, AI scan, or unloaded private-peer resolution.
- **`UNKNOWN`** — Uninspected peer; remains locked until verified.

### Offline Cache Protection

`puregram_guard_cache.bin` is stored in the app's local data directory using atomic temporary-file swaps and two-layer tamper protection:

1. **Primary:** Windows DPAPI (`CryptProtectData` / `CryptUnprotectData`, magic header `PGDP`).
2. **Fallback:** Per-user HMAC-SHA256 envelope (magic header `PGHM`, constant-time verification).

Any missing, corrupted, or tampered cache fails closed by clearing in-memory allowlists.

---

## Repository Structure

```text
hisngram-desktop/
├── Telegram/
│   ├── PureGram/                     # HisnGram Guard & AI subsystem
│   │   ├── AI/                       # AIChannelAnalyzer, AIChannelFetcher, AIBotFetcher
│   │   ├── Cloud/                    # PureCloudClient, CloudflareDriver, SupabaseDriver, PureIdNormalizer
│   │   ├── Config/                   # PuregramConfig, PuregramConstants, AOT JSON context
│   │   ├── Controls/                 # PureGateDialog
│   │   ├── Core/                     # PurePolicy (default-true fail-closed switches)
│   │   ├── Gates/                    # PureChannelAccessGate, PureSearchGate, PureStoriesGate
│   │   ├── Guard/                    # ContentGuardManager, ChannelAccessGate, StreamInterceptor,
│   │   │                             # FileOriginTracker, SearchGate, PureInspectionScope, NativeGuardHelper
│   │   ├── Models/                   # ChannelStatus, GateVerdict, ChannelScanResult, AIHarvestContext, etc.
│   │   ├── Resources/                # PureBrandNormalizer, PureStrings
│   │   ├── UI/                       # PuregramGateOverlay.xaml(.cs)
│   │   └── ViewModels/               # PuregramGateViewModel
│   ├── Constants.cs                  # App-wide constants & optional telemetry/update fields
│   ├── Constants.Secret.cs.example   # Template for required Telegram & optional Guard keys
│   ├── Telegram.WinUI.csproj         # WinUI 3 (.NET 10, Windows App SDK 2.x, NativeAOT)
│   ├── Telegram.Modern.csproj        # Modern UWP (.NET 10, WinUI 2, NativeAOT)
│   └── Telegram.csproj               # Legacy UWP (.NET Native, WinUI 2)
├── Telegram.Native/                  # C++/WinRT native media, rendering, and OCR layer
├── Telegram.Native.Calls/            # C++/WinRT VoIP / WebRTC calls layer
├── Telegram.Generators*/             # Roslyn source generators for TDLib schema & WinRT
├── Telegram.WinUI.Rewriter/          # Build-time XAML rewriter for WinUI 3
├── Telegram.Stub/                    # Full-trust desktop bridge helper (UWP/Modern)
├── Telegram.Updater/                 # Self-updater for unpackaged WinUI 3 builds
├── Telegram.Installer/               # Inno Setup 6 script (HisnGram-<Version>-<Arch>-setup.exe)
├── Libraries/                        # TDLib (tdjson), Win2D interop, vcpkg overlay ports, etc.
├── Documentation/                    # Build instructions, keyboard shortcuts, TDLib logs
├── Build.WinUI.ps1                   # WinUI 3 MSIX & Unpackaged/Installer build script
├── Build.Modern.ps1                  # Modern UWP (.NET 10) MSIX bundle build script
└── Build.ps1                         # Legacy UWP MSIX bundle build script
```

---

## Technology Stack & Build Flavours

HisnGram maintains three Windows build targets supporting **x64** and **ARM64**:

| Flavour | Solution | Target Framework | UI Stack | Compilation | Min Windows | Packaging |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| **WinUI 3** *(Recommended)* | `Telegram.WinUI.slnx` | `net10.0-windows10.0.26100.0` | WinUI 3 (Windows App SDK `2.5.1`) + Win2D `1.4.0` | .NET 10 + CsWinRT `2.3.1` + NativeAOT (Release) | Windows 10 1809 (`17763`) | MSIX or Unpackaged ZIP + Inno Setup `.exe` |
| **Modern UWP** | `Telegram.Modern.slnx` | `net10.0-windows10.0.26100.0` | UWP XAML + WinUI 2 (`2.8.7`) + Win2D `1.28.3` | .NET 10 + CsWinRT `2.3.1` + NativeAOT (Release) | Windows 10 1903 (`18362`) | MSIX Bundle |
| **Legacy UWP** | `Telegram.slnx` | UAP (`10.0.26100.0`) | UWP XAML + WinUI 2 (`2.8.7`) + Win2D `1.28.3` | .NET Native (Release) | Windows 10 1903 (`18362`) | MSIX Bundle |

- **Native Layer:** C++20 (`PlatformToolset=v145`), C++/WinRT (`3.0.260715.1`), TDLib (`tdjson.dll`), and manifest-mode `vcpkg` dependencies (`ffmpeg` with `dav1d`/`opus`/`vpx`, `libyuv`, `webrtc`, `opus`, `libogg`, `lz4`, `nu-book-zxing-cpp`, `openssl`, `zlib`, `boost-regex`).

---

## Building from Source

### Prerequisites

1. **Visual Studio 2026** (`v145` toolset) with the following workloads & components (see `.vsconfig` and [`Documentation/Build-instructions.md`](Documentation/Build-instructions.md)):
   - **.NET desktop development** (.NET 10 SDK)
   - **Desktop development with C++** — including **C++ Clang Compiler for Windows** (required by `libyuv`)
   - **Universal Windows Platform development** — including **Windows 11 SDK (`10.0.26100.0`)**
   - Ensure Visual Studio's **MSBuild** (`MSBuild\Current\Bin\amd64\MSBuild.exe`) and `vswhere.exe` are available. *(Modern and WinUI 3 builds must use Visual Studio MSBuild against the `.slnx` file rather than `dotnet build`.)*
2. **vcpkg:** A **full** git clone (no `--depth` or `--filter`) at or newer than commit `c3867e714dd3a51c272826eea77267876517ed99` pointed to by `VCPKG_ROOT` (or sibling `..\vcpkg`). Do **not** run `vcpkg integrate install`.
3. **TDLib Build Tools:** **CMake 4.4+** and **PHP** (`php.exe`) on `PATH`.
4. **Inno Setup 6** *(optional)*: Required only if building the unpackaged WinUI 3 setup installer (`winget install JRSoftware.InnoSetup`).

### Step 1: Configure Secrets (Required to Compile)

Copy [`Telegram/Constants.Secret.cs.example`](Telegram/Constants.Secret.cs.example) to `Telegram/Constants.Secret.cs` (gitignored) and fill in your credentials:

| Field | Required? | Purpose |
| :--- | :---: | :--- |
| `ApiId` | **Required (runtime)** | Telegram API ID from [my.telegram.org](https://my.telegram.org) |
| `ApiHash` | **Required (runtime)** | Telegram API Hash from [my.telegram.org](https://my.telegram.org) |
| `AppChannel` | Optional | Distribution channel label (defaults to `"hisngram"`) |
| `CloudflareUrl` | Optional | Cloudflare Guard Worker base URL (`/channels`, `/inspect`). Leave empty for local-only fail-closed mode. |
| `CloudKey` | Optional | Bearer token for Cloudflare Guard requests (also overridable at runtime via `PuregramConfig`). |
| `SupabaseUrl` | Optional | Supabase PostgREST base URL for single-channel read failover. |
| `SupabaseKey` | Optional | Supabase API key (`apikey` & `Authorization: Bearer`). |
| `GeminiApiKey` | Optional | Google Gemini API key enabling direct `gemini-2.5-flash` fallback if Cloudflare `/inspect` fails. |

> **Note:** `Telegram/Constants.Secret.cs` is referenced directly at compile time; all symbol declarations must exist even if optional cloud keys are left as `""`.

### Step 2: Build TDLib

From `Libraries\tdjson`:

```powershell
# For WinUI 3 (x64-windows / arm64-windows)
powershell -ExecutionPolicy ByPass ./build.ps1 -arch x64 -target windows

# For UWP / Modern UWP (x64-uwp / arm64-uwp)
powershell -ExecutionPolicy ByPass ./build.ps1 -arch x64
```

### Step 3: Build & Package HisnGram

#### WinUI 3 — Unpackaged & Inno Setup Installer

```powershell
.\Build.WinUI.ps1 -Platform x64 -Configuration Release -Unpackaged
```

Produces a self-contained publish folder, update/symbol ZIPs, and (when Inno Setup 6 is installed) `HisnGram-<Version>-x64-setup.exe` installing per-user to `%LOCALAPPDATA%\HisnGram`.

#### WinUI 3 — Packaged MSIX Bundle

```powershell
.\Build.WinUI.ps1 -Platform x64 -Configuration Release
```

Output is written to `Telegram\AppPackages`. Supports `-Platform ARM64`, `-Identity Layout|Bundle`, and `-SkipNative`.

#### Modern UWP (.NET 10 / NativeAOT) — MSIX Bundle

```powershell
.\Build.Modern.ps1 -Platform x64 -Configuration Release
```

Output is written to `Telegram.Msix.Modern\AppPackages`. Supports `-Platform ARM64, x64`, `-Mode SideloadOnly|StoreUpload`, `-Identity Alternative|Original`, and `-Instrumented`.

#### Legacy UWP — MSIX Bundle

```powershell
.\Build.ps1 -arch "x64|arm64" -mode "SideloadOnly"
```

---

## Privacy & Data Handling

- **Private & Secret Chats:** Human private chats, basic groups, and secret chats are exempt from quarantine and are never harvested for AI inspection.
- **Local-Only Mode:** When `CloudflareUrl`, `SupabaseUrl`, and `GeminiApiKey` are left empty, HisnGram makes zero third-party moderation requests and operates strictly with its local fail-closed guard.
- **On-Demand AI Inspection:** When a user manually triggers an AI scan on a locked channel, supergroup, or bot:
  - `AIChannelFetcher` harvests the entity's title, username, description, up to **20** text messages/captions (truncated to 400 characters each), and at most **1** low-resolution photo/avatar (`< 4 MB`).
  - `AIBotFetcher` harvests the bot's name, username, bio, bot commands, up to **10** text messages (truncated to 300 characters each), and its profile photo (`< 4 MB`).
  - This payload is sent to your configured Cloudflare Guard Worker (`/inspect`) or, on failover, directly to Google's Gemini API (`gemini-2.5-flash`).
  - Only verdict summary metadata (`channel_id`, `username`, `status`, `ban_reason`, `confidence_score`, `evidence_summary`, `reviewed_by`, `updated_at`) is published to Cloudflare D1—raw messages and images are never published.
- **Telegram Service Data:** Standard Telegram messaging data is governed by Telegram's [Privacy Policy](https://telegram.org/privacy).

---

## Additional Notes

- **Keyboard Shortcuts:** See [`Documentation/Shortcuts.md`](Documentation/Shortcuts.md) for the full list of supported keyboard shortcuts.
- **Windows 10 N:** Media playback requires the **Media Feature Pack** (`Settings > Apps > Optional features > Add a feature > Media Feature Pack`, then reboot).
- **Contributing:** See [`CONTRIBUTING.md`](CONTRIBUTING.md) and [`CODE_OF_CONDUCT.md`](CODE_OF_CONDUCT.md).

---

## Upstream Attribution & License

HisnGram Desktop is based on **[Unigram](https://github.com/UnigramDev/Unigram)** (Copyright © Fela Ameghino 2015–2026) and incorporates the **HisnGram / PureGram** content guard layer (Copyright © 2026 Dr. Mohammed Hamed / PureGram Desktop Team).

Licensed under the **GNU General Public License v3.0 (GPL-3.0)**. See [`LICENSE`](LICENSE) for the full license text.
