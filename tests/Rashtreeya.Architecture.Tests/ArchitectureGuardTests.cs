// SPDX-License-Identifier: MIT
// Copyright 2026 Rashtreeya / Innvt contributors.

using System.Security.Cryptography;
using System.Text.Json;
using Rashtreeya.UI.Tokens;

namespace Rashtreeya.Architecture.Tests;

/// <summary>
/// Automated ecosystem governance &amp; boundary guard tests for Rashtreeya:
/// 1. Strict ava-only naming (zero retired legacy identifiers);
/// 2. Zero InnvtSpatialShell forks &amp; direct consumption of Framework RashtreeyaBrandTokens.axaml;
/// 3. Framework brands.rashtreeya token parity &amp; WCAG AA+ small-text companion validation;
/// 4. Country-agnostic Rashtreeya.Core.Domain (zero hardcoded country portal URLs in Domain models);
/// 5. Zero Ava Rust source copying inside Repositories/App.
/// </summary>
public sealed class ArchitectureGuardTests
{
    private static string ResolveAppRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Rashtreeya.slnx")))
                return dir.FullName;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Could not locate Rashtreeya.slnx root directory.");
    }

    [Fact]
    public void Zero_Retired_Legacy_Identifiers_In_App_Repository()
    {
        var appRoot = ResolveAppRoot();
        var bannedA = new string(['j', 'o', 'v', 'i', 't', 'h']);
        var violations = new List<string>();

        foreach (var file in Directory.EnumerateFiles(appRoot, "*.*", SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(appRoot, file);
            if (rel.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase) ||
                rel.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase) ||
                rel.StartsWith(".artifacts", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (rel.Contains(bannedA, StringComparison.OrdinalIgnoreCase))
                violations.Add($"Path contains banned identifier: {rel}");

            var ext = Path.GetExtension(file);
            if (ext is ".cs" or ".axaml" or ".csproj" or ".props" or ".targets" or ".json" or ".slnx" or ".plist" or ".xml")
            {
                var content = File.ReadAllText(file);
                if (content.Contains(bannedA, StringComparison.OrdinalIgnoreCase))
                    violations.Add($"Content contains banned identifier: {rel}");
            }
        }

        Assert.Empty(violations);
    }

    [Fact]
    public void Zero_InnvtSpatialShell_Forks_And_Direct_Framework_Brand_Tokens_Used()
    {
        var appRoot = ResolveAppRoot();
        var uiRoot = Path.Combine(appRoot, "src", "Rashtreeya.UI");
        var appAxaml = File.ReadAllText(Path.Combine(uiRoot, "App.axaml"));
        var mainShellAxaml = File.ReadAllText(Path.Combine(uiRoot, "Views", "MainShellView.axaml"));

        Assert.Contains("avares://Innvt.Framework.Design/Themes/RashtreeyaBrandTokens.axaml", appAxaml, StringComparison.Ordinal);
        Assert.Contains("avares://Innvt.Framework.Avalonia/Themes/InnvtSpatialShell.axaml", appAxaml, StringComparison.Ordinal);
        Assert.Contains("avares://Innvt.Framework.Avalonia/Themes/DisclosureAndNotice.axaml", appAxaml, StringComparison.Ordinal);
        Assert.Contains("<fw:InnvtSpatialShell", mainShellAxaml, StringComparison.Ordinal);
        Assert.Contains("<onboarding:InnvtStartupGateOverlayHost", mainShellAxaml, StringComparison.Ordinal);
        Assert.Contains("<fw:InnvtStartupRecoveryHost", mainShellAxaml, StringComparison.Ordinal);
        Assert.Contains("CanRestoreFromBackup=", mainShellAxaml, StringComparison.Ordinal);
        Assert.Contains("BackupSummaryPreview=", mainShellAxaml, StringComparison.Ordinal);
        Assert.Contains("RestoreFromBackupCommand=", mainShellAxaml, StringComparison.Ordinal);
        Assert.Contains("TermsHighlights=", mainShellAxaml, StringComparison.Ordinal);
        Assert.Contains("FullTermsBody=", mainShellAxaml, StringComparison.Ordinal);
        Assert.Contains("FullTermsUrl=", mainShellAxaml, StringComparison.Ordinal);
        Assert.Contains("IsFullTermsOpen=", mainShellAxaml, StringComparison.Ordinal);
        Assert.DoesNotContain("OnboardingGateOverlay", mainShellAxaml, StringComparison.Ordinal);

        // Wave 37: zero template placeholder or contradictory "Private & Offline" phrasing in src/
        foreach (var srcFile in Directory.EnumerateFiles(Path.Combine(appRoot, "src"), "*.*", SearchOption.AllDirectories))
        {
            if (Path.GetExtension(srcFile) is not (".cs" or ".axaml"))
                continue;
            var text = File.ReadAllText(srcFile);
            Assert.DoesNotContain("Pre-Release Template", text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Private & Offline", text, StringComparison.OrdinalIgnoreCase);
        }

        var coordinatorCs = File.ReadAllText(Path.Combine(appRoot, "src", "Rashtreeya.Infrastructure", "Onboarding", "RashtreeyaOnboardingCoordinator.cs"));
        Assert.Contains("ResetForFreshStart", coordinatorCs, StringComparison.Ordinal);
        Assert.Contains("RequiresInitialTermsAcceptance", coordinatorCs, StringComparison.Ordinal);
        Assert.Contains("DiscoverLatestEncryptedBackupSummary", coordinatorCs, StringComparison.Ordinal);
        Assert.Contains("InnvtBackupDestinationMigrationCoordinator", coordinatorCs, StringComparison.Ordinal);
        Assert.Contains("InnvtContractBackupDestinationMigrationCoordinator", coordinatorCs, StringComparison.Ordinal);
        Assert.Contains("RecoverInterruptedBackupMigrationAsync", coordinatorCs, StringComparison.Ordinal);

        // Wave 38 Pillar B: live backup destination switching + SQLCipher snapshot adapter + zero duplicate Wave 33 modal
        var vaultSettingsAxaml = File.ReadAllText(Path.Combine(uiRoot, "Views", "VaultSettingsView.axaml"));
        var vaultSettingsCs = File.ReadAllText(Path.Combine(uiRoot, "Views", "VaultSettingsView.axaml.cs"));
        var adapterCs = File.ReadAllText(Path.Combine(appRoot, "src", "Rashtreeya.Infrastructure", "Storage", "RashtreeyaBackupSnapshotTransferAdapter.cs"));
        Assert.Contains("<fw:InnvtBackupDestinationSettingsView", vaultSettingsAxaml, StringComparison.Ordinal);
        Assert.Contains("OpenFolderPickerAsync", vaultSettingsCs, StringComparison.Ordinal);
        Assert.Contains("IBackupSnapshotTransferAdapter", adapterCs, StringComparison.Ordinal);
        Assert.Contains("IInnvtContractBackupSnapshotTransferAdapter", adapterCs, StringComparison.Ordinal);
        Assert.Contains("PRAGMA journal_mode = DELETE;", adapterCs, StringComparison.Ordinal);
        Assert.Contains("PRAGMA integrity_check(1);", adapterCs, StringComparison.Ordinal);
        Assert.DoesNotContain("BackupSettingsOverlay", mainShellAxaml, StringComparison.Ordinal);

        // Wave 38.1: tiling-safe window defaults (MinWidth <= 480, MinHeight <= 480) + public InnvtOverlayDragHelper
        var mainWindowAxaml = File.ReadAllText(Path.Combine(appRoot, "src", "Rashtreeya.Desktop", "MainWindow.axaml"));
        var mainWindowCs = File.ReadAllText(Path.Combine(appRoot, "src", "Rashtreeya.Desktop", "MainWindow.axaml.cs"));
        var mainShellCs = File.ReadAllText(Path.Combine(uiRoot, "Views", "MainShellView.axaml.cs"));
        var shellVmCs = File.ReadAllText(Path.Combine(uiRoot, "ViewModels", "RashtreeyaShellViewModel.cs"));
        Assert.Contains("MinWidth=\"480\"", mainWindowAxaml, StringComparison.Ordinal);
        Assert.Contains("MinHeight=\"480\"", mainWindowAxaml, StringComparison.Ordinal);
        Assert.Contains("InnvtWindowChrome.ApplyDesktopWindowDefaults", mainWindowCs, StringComparison.Ordinal);
        Assert.Contains("InnvtOverlayDragHelper.AttachBackdropWindowDrag", mainShellCs, StringComparison.Ordinal);

        // Wave 39: structured non-secret DiagnosticCode on recovery + zero-cognitive-load concise copy
        Assert.Contains("DiagnosticCode=", mainShellAxaml, StringComparison.Ordinal);
        Assert.Contains("ResolveDefaultDiagnosticCode", shellVmCs, StringComparison.Ordinal);

        var vaultStoreCs = File.ReadAllText(Path.Combine(appRoot, "src", "Rashtreeya.Infrastructure", "Storage", "RashtreeyaVaultStore.cs"));
        Assert.Contains("InnvtDatabaseMigrationRunner", vaultStoreCs, StringComparison.Ordinal);
        Assert.Contains("InnvtContractDatabaseMigrationRunner", vaultStoreCs, StringComparison.Ordinal);
        Assert.Contains("InnvtDatabaseRekeyCoordinator", vaultStoreCs, StringComparison.Ordinal);
        Assert.Contains("DeleteTemporarySnapshotAfterVerifiedSuccess = true", vaultStoreCs, StringComparison.Ordinal);

        // Wave 36 permanent zero-garbage guard: zero "Archive & Start Fresh" or recovery-archives/ anywhere in src/
        var forbiddenWave36 = new[]
        {
            "Archive & Start Fresh",
            "ArchiveAndStartFresh",
            "PART_ArchiveButton",
            "PART_ArchiveConfirmBanner",
            "ArchiveDestinationPreview",
            "ArchiveUnreadableLocalData",
            "recovery-archives",
            "lost-key-",
            "ProfileArchiveCoordinator",
        };
        foreach (var srcFile in Directory.EnumerateFiles(Path.Combine(appRoot, "src"), "*.*", SearchOption.AllDirectories))
        {
            if (Path.GetExtension(srcFile) is not (".cs" or ".axaml"))
                continue;
            var srcText = File.ReadAllText(srcFile);
            foreach (var token in forbiddenWave36)
                Assert.DoesNotContain(token, srcText, StringComparison.OrdinalIgnoreCase);
        }

        var globalJson = File.ReadAllText(Path.Combine(appRoot, "global.json"));
        Assert.Contains("\"10.0.405\"", globalJson, StringComparison.Ordinal);
        Assert.Contains("\"10.0.405.2\"", globalJson, StringComparison.Ordinal);

        var desktopProgram = File.ReadAllText(Path.Combine(appRoot, "src", "Rashtreeya.Desktop", "Program.cs"));
        var mobileAppCs = File.ReadAllText(Path.Combine(uiRoot, "App.axaml.cs"));
        Assert.Contains("CreateForStartupRecovery", desktopProgram, StringComparison.Ordinal);
        Assert.Contains("CreateForStartupRecovery", mobileAppCs, StringComparison.Ordinal);
        Assert.Contains("RashtreeyaVaultMigrationException", desktopProgram, StringComparison.Ordinal);
        Assert.Contains("RashtreeyaVaultMigrationException", mobileAppCs, StringComparison.Ordinal);

        // Zero local forks of InnvtSpatialShell anywhere under src/
        var shellForks = Directory.EnumerateFiles(Path.Combine(appRoot, "src"), "*SpatialShell*.cs", SearchOption.AllDirectories)
            .ToList();
        Assert.Empty(shellForks);

        // Zero Ava Rust source copying anywhere under Repositories/App
        var rustFiles = Directory.EnumerateFiles(appRoot, "*.rs", SearchOption.AllDirectories).ToList();
        Assert.Empty(rustFiles);
    }

    [Fact]
    public void Framework_Design_Tokens_Registers_Exact_Rashtreeya_Tricolour_Brand_And_Wcag_Passes()
    {
#if INNVT_FRAMEWORK_LOCALSOURCE
        var appRoot = ResolveAppRoot();
        var frameworkTokensPath = Path.GetFullPath(Path.Combine(appRoot, "..", "..", "..", "Framework", "design", "tokens.json"));
        Assert.True(File.Exists(frameworkTokensPath), $"Expected Framework tokens.json at {frameworkTokensPath}");

        using var doc = JsonDocument.Parse(File.ReadAllText(frameworkTokensPath));
        var rashtreeya = doc.RootElement.GetProperty("brands").GetProperty("rashtreeya");

        Assert.Equal("#C85A00", rashtreeya.GetProperty("Accent").GetProperty("light").GetString());
        Assert.Equal("#FF9933", rashtreeya.GetProperty("Accent").GetProperty("dark").GetString());
        Assert.Equal("#A84900", rashtreeya.GetProperty("AccentText").GetProperty("light").GetString());
        Assert.Equal("#FF9933", rashtreeya.GetProperty("AccentText").GetProperty("dark").GetString());
        Assert.Equal("#132B75", rashtreeya.GetProperty("Institutional").GetProperty("light").GetString());
        Assert.Equal("#4F74D6", rashtreeya.GetProperty("Institutional").GetProperty("dark").GetString());
        Assert.Equal("#7B9CF0", rashtreeya.GetProperty("InstitutionalText").GetProperty("dark").GetString());
        Assert.Equal("#138808", rashtreeya.GetProperty("Verified").GetProperty("light").GetString());
        Assert.Equal("#22A855", rashtreeya.GetProperty("Verified").GetProperty("dark").GetString());
#endif

        var eval = RashtreeyaDesignTokenBridge.EvaluateWcagTextOverlay();
        Assert.True(
            eval.IsValid,
            $"Brand overlay WCAG evaluation failed: {eval.RefusalReason} (light={eval.LightContrastRatio:F2}, dark={eval.DarkContrastRatio:F2})");
        Assert.True(eval.LightContrastRatio >= 4.5, $"Light contrast {eval.LightContrastRatio:F2} below WCAG AA 4.5:1");
        Assert.True(eval.DarkContrastRatio >= 4.5, $"Dark contrast {eval.DarkContrastRatio:F2} below WCAG AA 4.5:1");
    }

    [Fact]
    public void Framework_Wave33_Lockstep_Pins_Match_PublicSource_DesignTokens_And_AvaNative()
    {
        var appRoot = ResolveAppRoot();
        var pinPath = Path.Combine(appRoot, "eng", "FrameworkPin.json");

        Assert.True(File.Exists(pinPath), $"Expected FrameworkPin.json at {pinPath}");
#if INNVT_FRAMEWORK_LOCALSOURCE
        var frameworkRoot = Path.GetFullPath(Path.Combine(appRoot, "..", "..", "..", "Framework"));
        var publicSourcePath = Path.Combine(frameworkRoot, "eng", "PublicSource.json");
        var designTokensPath = Path.Combine(frameworkRoot, "design", "tokens.json");
        var avaNativePath = Path.Combine(frameworkRoot, "artifacts", "native", "ava", "osx-arm64", "libava_mobile_ffi.dylib");
        var avaManifestPath = Path.Combine(frameworkRoot, "artifacts", "native", "ava", "osx-arm64", "ava-native-handoff-manifest.json");

        Assert.True(File.Exists(publicSourcePath), $"Expected Framework PublicSource.json at {publicSourcePath}");
        Assert.True(File.Exists(designTokensPath), $"Expected Framework design/tokens.json at {designTokensPath}");
        Assert.True(File.Exists(avaNativePath), $"Expected Framework libava_mobile_ffi.dylib at {avaNativePath}");
        Assert.True(File.Exists(avaManifestPath), $"Expected Framework ava-native-handoff-manifest.json at {avaManifestPath}");

        using var pinDoc = JsonDocument.Parse(File.ReadAllText(pinPath));
        var root = pinDoc.RootElement;

        static string ComputeSha256(string path) =>
            Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();

        Assert.Equal(root.GetProperty("frameworkPublicSourceJsonSha256").GetString(), ComputeSha256(publicSourcePath));
        Assert.Equal(root.GetProperty("frameworkDesignTokensJsonSha256").GetString(), ComputeSha256(designTokensPath));
        Assert.Equal(root.GetProperty("avaNativeOsxArm64").GetProperty("sha256").GetString(), ComputeSha256(avaNativePath));

        using var manifestDoc = JsonDocument.Parse(File.ReadAllText(avaManifestPath));
        var manifest = manifestDoc.RootElement;
        Assert.Equal(root.GetProperty("avaNativeOsxArm64").GetProperty("lcUuid").GetString(), manifest.GetProperty("lc_uuid").GetString());
        Assert.Equal(19, manifest.GetProperty("exported_symbols").GetArrayLength());
        Assert.True(manifest.GetProperty("memkernel_abi_exported").GetBoolean());
        Assert.True(manifest.GetProperty("firecrawl_abi_exported").GetBoolean());
#endif
    }

    [Fact]
    public void Domain_Models_Contain_Zero_Hardcoded_Country_Portal_Urls()
    {
        var appRoot = ResolveAppRoot();
        var domainFile = Path.Combine(appRoot, "src", "Rashtreeya.Core", "Domain", "CivicDomainModels.cs");
        var text = File.ReadAllText(domainFile);

        Assert.DoesNotContain("egazette.gov.in", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("sansad.in", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("prsindia.org", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("rbi.org.in", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("mospi.gov.in", text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Application_Name_And_MacOs_Bundle_Identity_Are_Explicitly_Rashtreeya_With_Zero_Legacy_Keychain_Calls()
    {
        var appRoot = ResolveAppRoot();
        var appAxaml = File.ReadAllText(Path.Combine(appRoot, "src", "Rashtreeya.UI", "App.axaml"));
        var appCs = File.ReadAllText(Path.Combine(appRoot, "src", "Rashtreeya.UI", "App.axaml.cs"));
        var desktopProgramCs = File.ReadAllText(Path.Combine(appRoot, "src", "Rashtreeya.Desktop", "Program.cs"));
        var macInfoPlist = File.ReadAllText(Path.Combine(appRoot, "packaging", "macos", "Info.plist"));

        Assert.Contains("Name=\"Rashtreeya\"", appAxaml, StringComparison.Ordinal);
        Assert.Contains("Name = \"Rashtreeya\"", appCs, StringComparison.Ordinal);
        Assert.Contains("Name = \"Rashtreeya\"", desktopProgramCs, StringComparison.Ordinal);
        Assert.Contains("InnvtDesktopBootstrap", desktopProgramCs, StringComparison.Ordinal);
        Assert.Contains("InnvtDesktopLifecycleCoordinator", desktopProgramCs, StringComparison.Ordinal);
        Assert.Contains("<key>CFBundleName</key>", macInfoPlist, StringComparison.Ordinal);
        Assert.Contains("<key>CFBundleDisplayName</key>", macInfoPlist, StringComparison.Ordinal);
        Assert.Contains("<string>Rashtreeya</string>", macInfoPlist, StringComparison.Ordinal);
        Assert.Contains("<key>CFBundleURLTypes</key>", macInfoPlist, StringComparison.Ordinal);
        Assert.Contains("<string>rashtreeya</string>", macInfoPlist, StringComparison.Ordinal);
        Assert.Contains("<string>com.rashtreeya.app.deeplink</string>", macInfoPlist, StringComparison.Ordinal);

        // Zero macOS legacy login Keychain calls anywhere under src/
        var srcDir = Path.Combine(appRoot, "src");
        var forbiddenTokens = new[] { "SecItemAdd", "SecItemCopyMatching", "SecItemDelete", "SecItemUpdate", "DarwinProfileNativeSupplier" };
        foreach (var file in Directory.EnumerateFiles(srcDir, "*.cs", SearchOption.AllDirectories))
        {
            var content = File.ReadAllText(file);
            foreach (var token in forbiddenTokens)
                Assert.DoesNotContain(token, content, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void MultiPlatform_Packaging_Manifests_And_ThirdParty_Notices_Are_Complete_And_Consistent()
    {
        var appRoot = ResolveAppRoot();
        var repoRoot = Path.GetFullPath(Path.Combine(appRoot, "..", ".."));

        var licensePath = Path.Combine(repoRoot, "LICENSE");
        var noticesPath = Path.Combine(repoRoot, "THIRD_PARTY_NOTICES.md");
        Assert.True(File.Exists(licensePath), "Missing root LICENSE file.");
        Assert.True(File.Exists(noticesPath), "Missing root THIRD_PARTY_NOTICES.md file.");
        var notices = File.ReadAllText(noticesPath);
        Assert.Contains("SQLCipher", notices, StringComparison.Ordinal);
        Assert.Contains("Avalonia.Fonts.Inter", notices, StringComparison.Ordinal);
        Assert.Contains("SkiaSharp", notices, StringComparison.Ordinal);
        Assert.Contains("HarfBuzzSharp", notices, StringComparison.Ordinal);
        Assert.Contains("AvaMobileFfi.xcframework", notices, StringComparison.Ordinal);
        Assert.Contains("Innvt.CivicConcepts.v1", notices, StringComparison.Ordinal);

        // iOS manifest & project checks (AvaMobileFfi.xcframework + rashtreeya:// scheme)
        var iosInfoPlist = File.ReadAllText(Path.Combine(appRoot, "src", "Rashtreeya.iOS", "Info.plist"));
        var iosCsproj = File.ReadAllText(Path.Combine(appRoot, "src", "Rashtreeya.iOS", "Rashtreeya.iOS.csproj"));
        Assert.Contains("<string>com.rashtreeya.app</string>", iosInfoPlist, StringComparison.Ordinal);
        Assert.Contains("<string>rashtreeya</string>", iosInfoPlist, StringComparison.Ordinal);
        Assert.Contains("<InnvtPackageAvaIosNative>true</InnvtPackageAvaIosNative>", iosCsproj, StringComparison.Ordinal);
        Assert.Contains("ava_memkernel_open", iosCsproj, StringComparison.Ordinal);
        Assert.Contains("ava_firecrawl_scrape", iosCsproj, StringComparison.Ordinal);

        // Android project & MainActivity checks (16 KB ELF alignment + rashtreeya:// scheme)
        var androidCsproj = File.ReadAllText(Path.Combine(appRoot, "src", "Rashtreeya.Android", "Rashtreeya.Android.csproj"));
        var androidMain = File.ReadAllText(Path.Combine(appRoot, "src", "Rashtreeya.Android", "MainActivity.cs"));
        Assert.Contains("<ApplicationId>com.rashtreeya.app</ApplicationId>", androidCsproj, StringComparison.Ordinal);
        Assert.Contains("max-page-size=16384", androidCsproj, StringComparison.Ordinal);
        Assert.Contains("<InnvtPackageAvaAndroidNative>true</InnvtPackageAvaAndroidNative>", androidCsproj, StringComparison.Ordinal);
        Assert.Contains("DataScheme = \"rashtreeya\"", androidMain, StringComparison.Ordinal);

        // Windows MSIX manifest & Linux Snapcraft checks
        var winManifest = File.ReadAllText(Path.Combine(appRoot, "packaging", "windows", "Package.appxmanifest"));
        var linuxSnap = File.ReadAllText(Path.Combine(appRoot, "packaging", "linux", "snapcraft.yaml"));
        var linuxDesktop = File.ReadAllText(Path.Combine(appRoot, "packaging", "linux", "rashtreeya.desktop"));
        Assert.Contains("Name=\"com.rashtreeya.app\"", winManifest, StringComparison.Ordinal);
        Assert.Contains("<uap:Protocol Name=\"rashtreeya\">", winManifest, StringComparison.Ordinal);
        Assert.Contains("name: rashtreeya", linuxSnap, StringComparison.Ordinal);
        Assert.Contains("confinement: strict", linuxSnap, StringComparison.Ordinal);
        Assert.Contains("MimeType=x-scheme-handler/rashtreeya;", linuxDesktop, StringComparison.Ordinal);
    }

    [Fact]
    public void ThreeMode_OssBoundary_TransitiveCvePinning_And_Sanitized_Governance_Are_Enforced()
    {
        var appRoot = ResolveAppRoot();
        var repoRoot = Path.GetFullPath(Path.Combine(appRoot, "..", ".."));

        var buildProps = File.ReadAllText(Path.Combine(appRoot, "Directory.Build.props"));
        var pkgProps = File.ReadAllText(Path.Combine(appRoot, "Directory.Packages.props"));

        Assert.Contains("InnvtFrameworkMode", buildProps, StringComparison.Ordinal);
        Assert.Contains("INNVT001", buildProps, StringComparison.Ordinal);
        Assert.Contains("INNVT002", buildProps, StringComparison.Ordinal);
        Assert.Contains("INNVT003", buildProps, StringComparison.Ordinal);
        Assert.Contains("INNVT004", buildProps, StringComparison.Ordinal);
        Assert.Contains("Innvt.ConsumerMode.props", buildProps, StringComparison.Ordinal);

        Assert.Contains("<CentralPackageTransitivePinningEnabled>true</CentralPackageTransitivePinningEnabled>", pkgProps, StringComparison.Ordinal);
        Assert.Contains("BouncyCastle.Cryptography", pkgProps, StringComparison.Ordinal);
        Assert.Contains("2.7.0", pkgProps, StringComparison.Ordinal);
        Assert.Contains("Microsoft.Bcl.Cryptography", pkgProps, StringComparison.Ordinal);
        Assert.Contains("10.0.16", pkgProps, StringComparison.Ordinal);

        var agentsMd = Path.Combine(repoRoot, "AGENTS.md");
        var rootCodeowners = Path.Combine(repoRoot, ".github", "CODEOWNERS");
        var rootGitignore = Path.Combine(repoRoot, ".gitignore");
        var rootSecurity = Path.Combine(repoRoot, "SECURITY.md");
        var appCodeowners = Path.Combine(appRoot, ".github", "CODEOWNERS");
        var appGitignore = Path.Combine(appRoot, ".gitignore");

        foreach (var path in new[] { agentsMd, rootCodeowners, rootGitignore, rootSecurity, appCodeowners, appGitignore })
        {
            Assert.True(File.Exists(path), $"Expected governance file at {path}");
            var text = File.ReadAllText(path);
            Assert.DoesNotContain("/Users/", text, StringComparison.Ordinal);
        }

        Assert.Contains("@jirankurian", File.ReadAllText(rootCodeowners), StringComparison.Ordinal);
        Assert.Contains("@jirankurian", File.ReadAllText(appCodeowners), StringComparison.Ordinal);

        // Enforce 2026-12-30 SharedServices <-> Framework exclusive gateway rule & Wave 33 shared onboarding adoption
        Assert.Contains("SharedServices", File.ReadAllText(agentsMd), StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Combine(appRoot, "src", "Rashtreeya.Infrastructure", "Onboarding", "RashtreeyaOnboardingCoordinator.cs")));
        Assert.True(File.Exists(Path.Combine(appRoot, "src", "Rashtreeya.UI", "Controls", "RashtreeyaOssOnboardingAdapter.cs")));
        foreach (var cs in Directory.EnumerateFiles(Path.Combine(appRoot, "src"), "*.cs", SearchOption.AllDirectories))
        {
            var srcText = File.ReadAllText(cs);
            Assert.DoesNotContain("InnvtFoundation/SharedServices", srcText, StringComparison.Ordinal);
            Assert.DoesNotContain("Innvt.SharedServices", srcText, StringComparison.Ordinal);
        }
    }
}
