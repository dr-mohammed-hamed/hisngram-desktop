---
name: run
description: >
  Fast inner-loop build and launch runner for PureGram Desktop (Unigram).
  Terminates running instances, executes fast incremental compilation without rebuilding
  31 MSIX language packages, synchronizes the development package layout, launches the Windows app,
  and verifies process health. Use when user says "run", "شغل التطبيق", "عمل run", "شغل",
  "جرب التطبيق", "ابدأ التشغيل", "/run", or wants to quickly test code changes on the device
  without long delays.
---

# PureGram Desktop (Unigram) Fast Runner Skill (`run`)

This skill provides an ultra-fast, 1-click execution flow for PureGram Desktop (Unigram), replicating the instant inner-loop experience of Android Studio's **Run** button (Shift+F10).

It completely bypasses the slow 8-10 minute MSIX store-packaging process (which compresses 31 separate language packages) by leveraging Windows Developer Mode layout registration.

---

## 1. Quick Execution Command

To build and run the application immediately, invoke the integrated helper script:

```powershell
powershell -ExecutionPolicy Bypass -File ".agents\skills\run\scripts\run.ps1"
```

### Options:
- **`-SkipBuild`**: Skips recompilation and restarts the existing binaries immediately (~3-4 seconds total):
  ```powershell
  powershell -ExecutionPolicy Bypass -File ".agents\skills\run\scripts\run.ps1" -SkipBuild
  ```
- **`-Configuration <Debug|Release>`**: Target configuration (default: `Debug`).
- **`-Platform <x64|ARM64>`**: Target architecture (default: `x64`).

---

## 2. Inner-Loop Pipeline Architecture

The runner executes 5 automated stages in sequence:

```
[1. Kill Active Telegram.exe]
         │
         ▼
[2. Incremental Build (Telegram.csproj)] ── (C# & XAML incremental only)
         │
         ▼
[3. Synchronize Development Layout]
    ├── Core\Telegram.exe (8 KB)  ──> Telegram.Msix\bin\x64\Debug\Telegram.exe
    ├── Telegram.exe (17 MB)      ──> Telegram.Msix\bin\x64\Debug\entrypoint\Telegram.exe
    └── resources.pri             ──> Telegram.Msix\bin\x64\Debug\resources.pri
         │
         ▼
[4. Launch Registered App via Shell]
    cmd.exe /c "start shell:AppsFolder\38833FF26BA1D.UnigramExperimental_g9c9v27vpyspw!App"
         │
         ▼
[5. Health Check & PID Verification]
    Get-Process -Name Telegram -> Report PID & Memory
```

---

## 3. Critical Architecture Contracts

1. **Native Launcher vs Managed Entrypoint**:
   - The root executable `Telegram.Msix\bin\x64\Debug\Telegram.exe` is the **8 KB native launcher bridge** (`Telegram\bin\x64\Debug\Core\Telegram.exe`).
   - The 17 MB managed application binary **MUST** reside at `Telegram.Msix\bin\x64\Debug\entrypoint\Telegram.exe`.
   - Never overwrite the root launcher with the 17 MB binary, or the application will fail with error `0xe0434352` / `e06d7363`.

2. **Package Registration**:
   - Package identity: `38833FF26BA1D.UnigramExperimental`
   - Application ID: `App`
   - Target URI: `shell:AppsFolder\38833FF26BA1D.UnigramExperimental_g9c9v27vpyspw!App`

---

## 4. Verification Check

After executing `run.ps1`, verify that the process is healthy:
```powershell
Get-Process -Name Telegram | Select-Object Id, ProcessName, Responding, CPU, WorkingSet64
```
Ensure `Responding: True`.
