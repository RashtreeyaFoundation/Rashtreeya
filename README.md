# Rashtreeya (`RashtreeyaFoundation/Rashtreeya`)

**`Rashtreeya`** (*राष्ट्रीय* / *രാഷ്ട്രീയം*) is a local-first, strictly non-partisan civic & political literacy application built with .NET 10 and Avalonia UI (`com.rashtreeya.app` · Snap `rashtreeya` · URL scheme `rashtreeya://`).

- **License:** Apache License 2.0 ([LICENSE](LICENSE)) · Third-Party Notices ([THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md))
- **Security Policy:** NSA CNSA 2.0 Post-Quantum Standard ([SECURITY.md](SECURITY.md))

---

## Core Capabilities

- **Policy, Bill, Gazette & Budget Deconstructor:** Offline clause-cited breakdowns, delegated-legislation alerts, and a 6-sector civic impact matrix across 22 Scheduled Indian languages + English (including RTL mirroring for Urdu, Kashmiri, and Sindhi) plus pluggable global country civic packs.
- **6-Part "Read Between the Lines" Statement Lens:** Verbatim quote, verifiable primary-source baseline, steel-manned proponents' rationale, steel-manned critics' & affected counter-arguments, and transparent multi-lens context hypotheses — enforced by an automated non-partisan neutrality guard.
- **Constitutional Concept Codex (`Innvt.CivicConcepts.v1`):** Read-only `rashtreeya://concept/<slug>` deep-link router with a fail-closed epistemic firewall.
- **Local-First Encrypted Civic Vault & CNSA 2.0 Backups:** AES-256 SQLCipher vault with FTS5 search and post-quantum encrypted local backup bundles (`INNVTKE1`: FIPS 203 `ML-KEM-1024 + HKDF-SHA-512 + AES-256-GCM`) signed verify-before-decrypt with FIPS 204 `ML-DSA-87` (`"rashtreeya-backup-v1"`).

---

## 3-Mode Build Switch (`InnvtFrameworkMode`)

`Directory.Build.props` enforces a deterministic 3-mode build boundary:

| Mode | When Selected | Behavior |
| --- | --- | --- |
| **`OpenSource`** *(Default)* | Public `git clone`, GitHub Actions (`CI=true` / `GITHUB_ACTIONS=true`), external fork PRs | Consumes public Apache-2.0 `Innvt.Framework.Contracts*` packages only; fails closed (`INNVT004`) if any private Framework source or `libava_mobile_ffi.*` binary is present. |
| **`OfficialPackage`** | Release builds (`-p:InnvtFrameworkMode=OfficialPackage`) | Consumes signed versioned binary SDK packages. |
| **`LocalSource`** | Internal non-CI dev loop when sibling `../../../Framework` exists | Fails closed in CI (`INNVT002`) or when sibling Framework is absent (`INNVT003`). |

---

## Quick Build & Verification

```bash
# Public OSS build (default on CI / public clones)
dotnet build Rashtreeya.slnx -c Release

# Offline build using a local NuGet package cache
dotnet build Rashtreeya.slnx -c Release --source "${NUGET_PACKAGES:-$HOME/.nuget/packages}"
```

All pull requests and pushes are enforced by `.github/workflows/zero-leak-ci.yml` (full-history air-gap boundary guard + SHA-256 verified MIT Gitleaks scan + Apache-2.0/SPDX check). Maintainers also install the workspace `Deployment/GitHub/pre-push-zero-leak.sh` hook in `.git/hooks/pre-push`.
