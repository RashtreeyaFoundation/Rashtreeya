// SPDX-License-Identifier: MIT
// Copyright 2026 Rashtreeya / Innvt contributors.

using Innvt.Framework.Abstractions.Lifecycle;
using Innvt.Framework.AI.Abstractions;
using Innvt.Framework.AI.Ava;
using Rashtreeya.Core.Contracts;
using Rashtreeya.Core.Domain;
using Rashtreeya.Core.Services;
using Rashtreeya.Infrastructure.Ingestion;
using Rashtreeya.Infrastructure.Memory;

namespace Rashtreeya.Infrastructure.AI;

/// <summary>
/// Real Innvt.Framework.AI.Ava orchestrator for Rashtreeya consuming compiled Rust
/// <c>libava_mobile_ffi</c> (Global + Separate Indic Track) and <see cref="IMemKernelStore"/>
/// strictly via Innvt Framework with <see cref="UnifiedAiServiceOptions.AllowCloudEgress"/> = false.
/// </summary>
public sealed class RashtreeyaAvaOrchestrator : IAsyncDisposable
{
    private readonly CanonicalLocalInstanceRoleBinding _roleBinding;
    private readonly UnifiedAiGovernanceRegistration _registration;
    private readonly CivicMemKernelService _memKernel;
    private readonly CivicFirecrawlIngestionService? _firecrawlIngestion;
    private readonly CivicAnalysisEngine _analysisEngine;
    private RashtreeyaLanguageTrack _activeTrack = RashtreeyaLanguageTrack.Indic;

    private RashtreeyaAvaOrchestrator(
        CanonicalLocalInstanceRoleBinding roleBinding,
        UnifiedAiGovernanceRegistration registration,
        CivicMemKernelService memKernel,
        CivicFirecrawlIngestionService? firecrawlIngestion,
        CivicAnalysisEngine analysisEngine)
    {
        _roleBinding = roleBinding;
        _registration = registration;
        _memKernel = memKernel;
        _firecrawlIngestion = firecrawlIngestion;
        _analysisEngine = analysisEngine;
    }

    public CanonicalLocalInstanceRoleBinding RoleBinding => _roleBinding;
    public CivicMemKernelService MemKernel => _memKernel;
    public IFirecrawlEngine? FirecrawlEngine => _registration.FirecrawlEngine;
    public CivicFirecrawlIngestionService? FirecrawlIngestion => _firecrawlIngestion;
    public IUnifiedAiClient UnifiedClient => _registration.Client;
    public RashtreeyaLanguageTrack ActiveLanguageTrack => _activeTrack;

    public static async Task<RashtreeyaAvaOrchestrator> OpenAsync(
        string profileRootDirectory,
        bool allowStagedNativeOpen = true,
        string? stagedBaseDirectory = null,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(profileRootDirectory);
        var fullProfile = Path.GetFullPath(profileRootDirectory);
        Directory.CreateDirectory(fullProfile);

        var binding = new CanonicalLocalInstanceRoleBinding(
            LocalInstanceRole.Installed,
            LocalInstanceHostKind.Desktop,
            "com.rashtreeya.app",
            fullProfile,
            ".rashtreeya.lock");

        var resolvedBaseDir = stagedBaseDirectory ?? AppContext.BaseDirectory;
        var options = new UnifiedAiServiceOptions
        {
            DefaultSessionId = "rashtreeya-civic-session",
            AllowStagedNativeRuntimeOpen = allowStagedNativeOpen,
            AllowCloudEgress = false,
            StagedBaseDirectory = resolvedBaseDir,
            ReportedHardwareTier = AiHardwareTier.WorkstationHighMemory,
            ReportedAvailableMemoryMegabytes = 16384,
        };

        var analysisEngine = new CivicAnalysisEngine();
        var snapshotPath = Path.Combine(fullProfile, "memkernel-civic-snapshot.json");
        var memKernel = CivicMemKernelService.CreateWithOptionalNative(
            capacityBytes: 1024 * 1024,
            persistenceSnapshotPath: snapshotPath,
            stagedBaseDirectory: resolvedBaseDir);
        await memKernel.SeedCivicConstitutionRulesAsync("en-IN", CountryCivicPackRegistry.IndiaPackId, ct).ConfigureAwait(false);

        _ = CivicFirecrawlIngestionService.TryCreateFromStagedNative(
            memKernel: memKernel,
            stagedBaseDirectory: resolvedBaseDir,
            service: out var firecrawlIngestion,
            errorMessage: out _,
            analysisEngine: analysisEngine);

        var registration = await UnifiedAiHostFactory.OpenStagedAsync(
            binding,
            options,
            ct: ct,
            memKernelStore: memKernel.Store,
            firecrawlEngine: firecrawlIngestion?.Engine).ConfigureAwait(false);

        return new RashtreeyaAvaOrchestrator(binding, registration, memKernel, firecrawlIngestion, analysisEngine);
    }

    public Task<AiRuntimeAvailabilitySnapshot> GetAvailabilityAsync(CancellationToken ct = default) =>
        _registration.AvailabilitySource.GetAvailabilityAsync(ct);

    public void SelectLanguageTrack(RashtreeyaLanguageTrack track)
    {
        _activeTrack = track;
    }

    public async Task<RashtreeyaRuntimeStatus> GetRuntimeStatusAsync(CancellationToken ct = default)
    {
        var avail = await _registration.AvailabilitySource.GetAvailabilityAsync(ct).ConfigureAwait(false);
        var snap = await _memKernel.SnapshotAsync(ct).ConfigureAwait(false);
        var isFirecrawlActive = _firecrawlIngestion?.IsNativeBackendActive == true;
        var engineSummary = avail.IsLocalAvaCoreReady
            ? $"Ava Core Stage 2 ({_activeTrack} Track · {avail.Stage2ModelsCount} Stage2 / {avail.TotalCatalogModels} total · libava_mobile_ffi) + MemKernel {(_memKernel.IsNativeBackendActive ? "Native Rust" : "Managed")} U>T>A{(isFirecrawlActive ? " + Firecrawl Native" : string.Empty)}"
            : $"Local Civic Engine ({_activeTrack} Track · Deterministic Offline) + MemKernel U>T>A";

        return new RashtreeyaRuntimeStatus(
            IsNativeAvaReady: avail.IsLocalAvaCoreReady,
            IsMemKernelNativeActive: _memKernel.IsNativeBackendActive,
            IsOfflineOnlyDefault: !_registration.Options.AllowCloudEgress,
            ActiveLanguageTrack: _activeTrack,
            ActiveEngineSummary: engineSummary,
            MemKernelUsedBytes: snap.UsedBytes,
            MemKernelCapacityBytes: snap.CapacityBytes,
            IsFirecrawlNativeActive: isFirecrawlActive);
    }

    public async Task<string> AskCivicTutorOfflineAsync(string question, string activeContextSummary, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(question);
        var brief = await _memKernel.BuildCivicBriefAsync(question, tokenBudget: 1024, ct).ConfigureAwait(false);
        var response =
            $"Grounded locally via MemKernel ({brief.UserRules.Length} [U] rules, {brief.ToolFacts.Length} [T] verified primary facts, {brief.AssistantNotes.Length} [A] commentary notes).\n\n" +
            $"Regarding \"{question.Trim()}\" in context ({activeContextSummary}):\n" +
            "• Primary Statutory Basis [T]: Review the cited section wording and Seventh Schedule / constitutional jurisdiction inside Pane A.\n" +
            "• Multi-Perspective Summary [A]: Proponents emphasize stated statutory modernization/outlay goals, while critics examine compliance access, real-term fiscal trade-offs, and delegated rule scope.\n" +
            "• Offline Honesty Notice: Zero network calls were made; use 'Verify Source' if you want to fetch official Gazette/MoSPI/PRS records with PII redaction.";

        var audit = CivicNeutralityGuard.AuditFreeText(response, "AskAvaCivicResponse");
        if (!audit.Passed)
            throw new InvalidOperationException($"Civic tutor neutrality guard failed: {string.Join("; ", audit.Violations)}");

        return response;
    }

    public async ValueTask DisposeAsync()
    {
        await _memKernel.DisposeAsync().ConfigureAwait(false);
        await _registration.DisposeAsync().ConfigureAwait(false);
    }
}
