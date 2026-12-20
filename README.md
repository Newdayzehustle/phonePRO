# Phoenix Tool

**100% proprietary phone servicing suite — no third-party dependencies, no credits, no license, no internet.**

Replaces Google ADB, SP Flash Tool, Samsung Odin, and ChimeraTool licensing — all in one portable `.exe`.

## Architecture

```
┌─────────────────────────────────────────────┐
│        PHOENIX TOOL (single .exe)           │
│                                             │
│  BatchDeviceManager  (unlimited parallel)   │
│  ├── ProprietaryAdbBridge  (force ADB)      │
│  ├── MtkBromEngine         (BROM/DA)        │
│  ├── SamsungFlashEngine    (Odin-style)     │
│  ├── EdlEngine             (9008)           │
│  ├── PhoenixFw (.pfw)      ← firmware       │
│  │     load + SHA-256 verify                │
│  └── TestPointLibrary      ← embedded XML + │
│            board images, operator guides    │
│                                             │
│  No license server. No credits. No internet.│
└─────────────────────────────────────────────┘
```

## Components

| Component | Replaces | Our Version |
|-----------|----------|-------------|
| ADB | Google `adb.exe` | `ProprietaryAdbBridge` (in-house protocol + USB stack) |
| MTK SP Flash | SP Flash Tool / MTKAuth | `MtkBromEngine` (our DA + BROM handshake) |
| Odin | Samsung Odin/Heimdall | `SamsungFlashEngine` (loke protocol, in-house) |
| License/credits | ChimeraTool licenses | Removed entirely — everything free |
| SCRCPY | scrcpy | `ScreenMirrorService` (raw socket JPEG streaming) |

## Directory Structure

```
phoenix-tool/
├── android/
│   └── ScreenMirrorService.java    # Android screen mirroring (Java)
├── src/
│   ├── PhoenixTool.csproj
│   ├── ProprietaryAdbBridge.cs     # Force ADB via MTP/USB
│   ├── MtkBromEngine.cs            # MTK BROM mode + DA
│   ├── SamsungFlashEngine.cs       # Odin-style Samsung flashing
│   ├── PhoenixFw.cs                # .pfw firmware format
│   ├── TestPointLibrary.cs         # Test point database
│   └── BatchDeviceManager.cs       # Unlimited parallel device jobs
├── data/
│   └── testpoints.xml              # Embedded test point database
└── features/
    ├── kmart-100-features.md       # 100 Kmart.com e-commerce features
    └── chimeratool-100-features.md # 100 ChimeraTool features
```

## Quick Start

1. Flash FRP removal onto an MTK phone in BROM mode:
   ```csharp
   var fw = PhoenixFw.LoadAndVerify("SM-A125F_frpfix.pfw");
   var brom = new MtkBromEngine();
   brom.Connect("COM7");
   brom.JumpToDa("phoenixDA.bin");
   brom.WriteFlash(fw.Entries.Find(e => e.PartitionName == "frp").FlashAddress,
                   fw.GetPartitionImage("frp"));
   ```

2. Batch FRP removal on 10 phones at once:
   ```csharp
   var mgr = new BatchDeviceManager();
   mgr.StartMonitoring();
   var job = new FrpRemoveJob();
   var report = mgr.RunOnAll(job);
   Console.WriteLine(report.ToHtml());
   ```

3. Force ADB on a locked Samsung:
   ```csharp
   var adb = new ProprietaryAdbBridge();
   adb.ForceAdbSamsung();
   adb.SecureSetup();
   ```

## Key Features

- **Proprietary ADB Bridge** — forces ADB on FRP-locked devices via MTP metadata injection
- **MTK BROM Mode** — in-house Download Agent, no SP Flash Tool or MTKAuth
- **Odin-style Flash Engine** — talks the loke protocol directly over USB
- **PhoenixFW (.pfw)** — universal firmware container with SHA-256 integrity
- **Test Point Library** — visual guides + detection, embedded in the .exe
- **Batch Multi-Device Manager** — unlimited parallel operations
- **No credits, no activation, no license** — every operation free

## Requirements

- Windows 7/8/10/11 (x64 recommended)
- USB data cable
- No internet connection required