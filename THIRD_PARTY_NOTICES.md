# Rashtreeya — Third-Party Software Notices & Open-Source Licenses

**Product:** Rashtreeya (*राष्ट्रीय* / *രാഷ്ട്രീയം*) — `com.rashtreeya.app` (Snap: `rashtreeya`)  
**Version:** `0.1.0`  
**First-Party License:** Apache License 2.0 (see `LICENSE` and `NOTICE`)  
**Last Verified:** `2027-01-02` (Framework Wave 38 + Wave 38.1 Lockstep `4ead9262` + `.NET 10.0.405` + CNSA 2.0 `Innvt.Framework.Contracts.Crypto`)

Rashtreeya incorporates third-party open-source libraries, fonts, and native components. Every upstream dependency retains its original copyright, license, and attribution notice without relicensing.

---

## 1. Innvt Ecosystem Platform & Intelligence Components

### 1.1 Innvt Framework (`Innvt.Framework.*`, Wave 38 + Wave 38.1)
- **Version / Pin:** `0.1.0-alpha.1` (`eng/PublicSource.json` SHA-256 `59d52adb616d3544bdea894c5c1a2620cb8e591f0023890d19fe2a4d0b71ca13`, `920` files; `design/tokens.json` SHA-256 `75f6e6a4ae973c4622d500d299fe78c7809448becfc717072b198aa8029176dd`)
- **Consumed Modules:** Public OSS Apache-2.0 contracts (`Innvt.Framework.Contracts`, `Innvt.Framework.Contracts.Crypto`, `Innvt.Framework.Contracts.Avalonia`) plus official/local modules (`Innvt.Framework.Abstractions`, `Innvt.Framework.Core`, `Innvt.Framework.AI.Abstractions`, `Innvt.Framework.AI.Ava`, `Innvt.Framework.Design`, `Innvt.Framework.Avalonia`, `Innvt.Framework.Avalonia.Desktop`, `Innvt.Framework.Platform.Desktop`, `Innvt.Framework.Profile.Desktop`)
- **License:** Apache License 2.0 (Public Contracts) & Innvt Foundation Proprietary Binary SDK (OfficialPackage)

### 1.2 Ava & Ava Core Native FFI (`libava_mobile_ffi` / `AvaMobileFfi.xcframework`)
- **Version / Pin:** ABI 1 (`0.1.0`, Wave 31 — `19/19` exports: `8` ABI-1 + `7` `ava_memkernel_*` + `4` `ava_firecrawl_*`)
  - `osx-arm64/libava_mobile_ffi.dylib`: `LC_UUID=A7E17894-3253-318C-8105-111B907C3EA3`, SHA-256 `007891771774a8afee3128181b3e44d0f31ad2960939b5541913065b6bc1f6ac`
  - `AvaMobileFfi.xcframework` (`ios-arm64`, `ios-arm64-simulator`): `Info.plist` SHA-256 `501fd11c7f2a63b53c944e054b09e89e18fe130ca5f9b6961ed6c533b3b10a46`
  - `android-arm64/libava_mobile_ffi.so` (`16384` B ELF page aligned): SHA-256 `0cd4947f71e807ea9983947e5115f0095cc9b0cce675eac738da393e2839a565`
  - `android-x64/libava_mobile_ffi.so` (`16384` B ELF page aligned): SHA-256 `bdaa410034b686b78e683294d54d7562ffc276e856a8d56e63ebb41b609d5c55`
- **License:** Apache License 2.0 (Copyright 2026 Innvt Foundation and Ava contributors)
- **Bundled Upstream Notice File:** `runtimes/NOTICE` (desktop) / `dependency-licenses/ava-native-ffi/NOTICE` (mobile), on-disk SHA-256 `ecc18ea3b4b51610b1a9c102bbffcb92c22f32b3a2688b291ee9063a3861141a` (preserving full verbatim notices for:
  - Model Context Protocol (MCP) 2026-07-28 Schema (Apache-2.0 / MIT)
  - GPUI Kit 0.7.0 & GPUI Kit Assets 0.7.0 (Apache-2.0; Lucide Icons ISC License; Feather Icons MIT License)
  - Tokio 1.53.2 (MIT License)
  - JetBrains Mono 2.304 (SIL Open Font License 1.1)
  - toml-rs 0.9.12+spec-1.1.0 adaptation (MIT License)
  - libsqlite3-sys 0.35.0 (MIT License)
  - ryu-js 1.0.3 (Apache-2.0)
  - block 0.1.6 (MIT License)

---

## 2. Encrypted Local Storage & Database Libraries

### 2.1 SQLCipher `4.19.0` (Owned Framework Build: `libe_sqlcipher.dylib` / `e_sqlcipher.a` / `libe_sqlcipher.so`)
- **License:** BSD-3-Clause License (Copyright 2008–2026 Zetetic LLC)
- **Bundled Upstream Notice:** `dependency-licenses/native-sqlcipher/SQLCIPHER-LICENSE.txt`
- **Summary Terms:** Redistribution and use in source and binary forms, with or without modification, are permitted provided that source/binary redistributions retain the copyright notice, list of conditions, and disclaimer, and do not use Zetetic LLC's name for endorsement without prior written permission.

### 2.2 SQLite `3.53.4`
- **License:** Public Domain (SQLite Blessing)
- **Bundled Upstream Notice:** `dependency-licenses/native-sqlcipher/SQLITE-LICENSE.txt`

### 2.3 LibTomCrypt (Android / Linux SQLCipher Crypto Provider)
- **License:** The Unlicense / Public Domain (WTFPL / Public Domain dedication)
- **Bundled Upstream Notice:** `dependency-licenses/native-sqlcipher/LIBTOMCRYPT-LICENSE.txt` (Android/Linux targets)

### 2.4 SQLitePCLRaw (`SQLitePCLRaw.core` `3.0.6-innvt.owned2`, `SQLitePCLRaw.provider.dynamic_cdecl` `3.0.5`, `SQLitePCLRaw.provider.internal` `3.0.5`)
- **Upstream:** https://github.com/ericsink/SQLitePCL.raw
- **License:** Apache License 2.0 (Copyright Eric Sink / SourceGear LLC; owned-feed source build maintains Apache-2.0)

### 2.5 Microsoft.Data.Sqlite.Core (`10.0.16`) & Microsoft.Bcl.Cryptography (`10.0.16`)
- **Upstream:** https://github.com/dotnet/efcore & https://github.com/dotnet/runtime
- **License:** MIT License (Copyright .NET Foundation and Contributors; transitively pinned `>= 10.0.16` per `CVE-2026-128145`)

### 2.6 BouncyCastle.Cryptography (`2.7.0`)
- **Upstream:** https://github.com/bcgit/bc-csharp
- **License:** MIT License (Copyright The Legion of the Bouncy Castle Inc.; transitively pinned `>= 2.7.0` per `CVE-2026-63569`, backing NSA CNSA 2.0 `ML-KEM-1024`, `ML-DSA-87`, `INNVTKE1`, `AES-256-GCM`, and `SHA-384/512`)

---

## 3. UI Framework, Graphics, Typography & MVVM Packages

### 3.1 Avalonia UI (`12.1.4`)
- **Packages:** `Avalonia`, `Avalonia.Desktop`, `Avalonia.Android`, `Avalonia.iOS`, `Avalonia.Skia`, `Avalonia.HarfBuzz`, `Avalonia.Themes.Fluent`, `Avalonia.Fonts.Inter`
- **Upstream:** https://github.com/AvaloniaUI/Avalonia
- **License:** MIT License (Copyright AvaloniaUI OÜ and Contributors)

### 3.2 Inter Typeface (bundled via `Avalonia.Fonts.Inter` `12.1.4`)
- **Upstream:** https://github.com/rsms/inter
- **License:** SIL Open Font License, Version 1.1 (Copyright The Inter Project Authors)

### 3.3 SkiaSharp (`4.153.1`) & Skia
- **Packages:** `SkiaSharp`, `SkiaSharp.NativeAssets.macOS`, `SkiaSharp.NativeAssets.Win32`, `SkiaSharp.NativeAssets.Linux`, `SkiaSharp.NativeAssets.iOS`, `SkiaSharp.NativeAssets.Android`
- **Upstream:** https://github.com/mono/SkiaSharp & https://skia.org/
- **License:** MIT License (SkiaSharp, Copyright Microsoft Corporation / Xamarin Inc.) and BSD-3-Clause License (Skia, Copyright Google Inc.)

### 3.4 HarfBuzzSharp (`14.2.1.301`) & HarfBuzz
- **Packages:** `HarfBuzzSharp`, `HarfBuzzSharp.NativeAssets.macOS`, `HarfBuzzSharp.NativeAssets.Win32`, `HarfBuzzSharp.NativeAssets.Linux`, `HarfBuzzSharp.NativeAssets.iOS`, `HarfBuzzSharp.NativeAssets.Android`
- **Upstream:** https://github.com/mono/SkiaSharp & https://github.com/harfbuzz/harfbuzz
- **License:** MIT License (HarfBuzzSharp) and Old MIT License (HarfBuzz, Copyright Behdad Esfahbod & Contributors)

### 3.5 CommunityToolkit.Mvvm (`8.4.2`)
- **Upstream:** https://github.com/CommunityToolkit/dotnet
- **License:** MIT License (Copyright .NET Foundation and Contributors)

### 3.6 .NET 10 Runtime & Base Class Libraries (`10.0.12`)
- **Upstream:** https://github.com/dotnet/runtime
- **License:** MIT License (Copyright .NET Foundation and Contributors)

---

## 4. Companion Website Dependencies (`Repositories/Website`, Next.js `16.5.3`)

- **Next.js (`16.5.3`)** — MIT License (Copyright Vercel, Inc., https://github.com/vercel/next.js)
- **React & React DOM (`19.2.4`)** — MIT License (Copyright Meta Platforms, Inc. and affiliates, https://github.com/facebook/react)
- **TypeScript (`5.9.x`, dev/build-time)** — Apache License 2.0 (Copyright Microsoft Corporation)
- **ESLint & `eslint-config-next` (`16.5.3`, dev/lint-time)** — MIT License

---

## 5. Development & Test-Only Dependencies (Not Shipped in Release Application Bundles)

- **xUnit.net v3 (`3.2.2`)** (`xunit.v3`) — Apache License 2.0
- **Avalonia.Headless (`12.1.4`)** — MIT License
- **Pillow (`11.3.0`)** (build-time icon asset generation script only) — MIT-CMU License

---

## 6. Official Public Statutory Sources Attribution (`Innvt.CivicConcepts.v1` & Country Civic Packs)

Rashtreeya's built-in read-only Constitutional Concept Codex (`Innvt.CivicConcepts.v1`, 16 canonical concepts) and India Country Civic Pack (`in-union-states-v1.json`) contain concise neutral explanatory summaries authored for Rashtreeya and point citizens solely to official public statutory and institutional portals:
- `https://egazette.gov.in/` (The Gazette of India)
- `https://sansad.in/` (Parliament of India — Lok Sabha & Rajya Sabha)
- `https://indiacode.nic.in/` (India Code — Digital Repository of All Central and State Acts)
- `https://indiabudget.gov.in/` (Union Budget of India)
- `https://fincomindia.nic.in/` (Finance Commission of India)
- `https://gstcouncil.gov.in/` (Goods and Services Tax Council)
- `https://mospi.gov.in/` (Ministry of Statistics and Programme Implementation)
- `https://rbi.org.in/` (Reserve Bank of India)
- `https://eci.gov.in/` (Election Commission of India)
- `https://cag.gov.in/` (Comptroller and Auditor General of India)
- `https://sci.gov.in/` (Supreme Court of India)
- `https://niti.gov.in/` (NITI Aayog)
- `https://prsindia.org/` (PRS Legislative Research — non-partisan parliamentary bill tracker, Tier-2 opt-in reference)

No proprietary scraped archives, partisan datasets, or copyrighted news corpora are redistributed with Rashtreeya.
