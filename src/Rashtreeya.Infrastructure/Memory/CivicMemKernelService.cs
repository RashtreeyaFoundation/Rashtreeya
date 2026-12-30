// SPDX-License-Identifier: MIT
// Copyright 2026 Rashtreeya / Innvt contributors.

using System.Collections.Immutable;
using Innvt.Framework.AI.Abstractions;
using Innvt.Framework.AI.Ava;
using Rashtreeya.Core.Domain;

namespace Rashtreeya.Infrastructure.Memory;

/// <summary>
/// Rashtreeya's Civic Provenance Memory layer backed strictly by Innvt Framework's
/// <see cref="IMemKernelStore"/> (<see cref="AvaMemKernelStore"/>). Enforces <c>U &gt; T &gt; A</c>
/// trust isolation so political speeches and untrusted web commentary (<c>[A]</c>) can never
/// overwrite or spoof verified official statutes, budgets, or court orders (<c>[T]</c>) or
/// user editorial neutrality constraints (<c>[U]</c>).
/// </summary>
public sealed class CivicMemKernelService : IAsyncDisposable
{
    public const string NeutralityRuleKey = "civic.rule.editorial_neutrality";
    public const string LanguageRuleKey = "civic.rule.preferred_language";
    public const string CountryPackRuleKey = "civic.rule.country_pack";

    private readonly IMemKernelStore _store;

    public CivicMemKernelService(IMemKernelStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        _store = store;
    }

    public static CivicMemKernelService CreateDefault(
        int capacityBytes = 512 * 1024,
        string? persistenceSnapshotPath = null,
        string? stagedBaseDirectory = null) =>
        CreateWithOptionalNative(capacityBytes, persistenceSnapshotPath, stagedBaseDirectory);

    public static CivicMemKernelService CreateInMemory(
        int capacityBytes = 512 * 1024,
        string? persistenceSnapshotPath = null)
    {
        var config = new MemKernelStoreConfig(
            CapacityBytes: capacityBytes,
            PersistenceSnapshotPath: persistenceSnapshotPath,
            Namespace: "rashtreeya.civic",
            EnforceStrictTrustPrecedence: true);
        return new CivicMemKernelService(AvaMemKernelStore.CreateInMemory(config));
    }

    /// <summary>
    /// Opens Rashtreeya's MemKernel store backed by LIVE native Rust <c>ava_memkernel_*</c> exports
    /// from staged <c>libava_mobile_ffi</c> via <see cref="AvaMemKernelStore.CreateWithOptionalNative"/>,
    /// falling back deterministically to the managed 5-zone <c>U &gt; T &gt; A</c> store if native binaries are absent.
    /// </summary>
    public static CivicMemKernelService CreateWithOptionalNative(
        int capacityBytes = 512 * 1024,
        string? persistenceSnapshotPath = null,
        string? stagedBaseDirectory = null)
    {
        var config = new MemKernelStoreConfig(
            CapacityBytes: capacityBytes,
            PersistenceSnapshotPath: persistenceSnapshotPath,
            Namespace: "rashtreeya.civic",
            EnforceStrictTrustPrecedence: true);

        IAvaMemKernelNativeApi? nativeApi = null;
        if (AvaNativeLibraryApi.TryLoadDefault(out var nativeLib, out _, stagedBaseDirectory))
        {
            _ = nativeLib.TryCreateMemKernelNativeApi(out nativeApi);
        }

        return new CivicMemKernelService(AvaMemKernelStore.CreateWithOptionalNative(nativeApi, config));
    }

    public IMemKernelStore Store => _store;

    public bool IsNativeBackendActive => _store.IsNativeBackendActive;

    public async Task SeedCivicConstitutionRulesAsync(
        string languageCode,
        string countryPackId,
        CancellationToken ct = default)
    {
        await _store.UpsertFactAsync(new MemKernelFact(
            Key: NeutralityRuleKey,
            Value: "Strictly non-partisan: separate verbatim primary text [T], verifiable baseline, steel-manned proponents, steel-manned critics, and transparent analytical lenses. Zero party endorsements or fabricated bias scores.",
            TrustRing: MemKernelTrustRing.User,
            Zone: MemKernelZone.Identity,
            SourceId: "rashtreeya:charter:v1",
            Tags: ImmutableArray.Create("neutrality", "charter", "editorial")), ct).ConfigureAwait(false);

        await _store.UpsertFactAsync(new MemKernelFact(
            Key: LanguageRuleKey,
            Value: languageCode,
            TrustRing: MemKernelTrustRing.User,
            Zone: MemKernelZone.Identity,
            SourceId: "rashtreeya:preferences",
            Tags: ImmutableArray.Create("language", "indic")), ct).ConfigureAwait(false);

        await _store.UpsertFactAsync(new MemKernelFact(
            Key: CountryPackRuleKey,
            Value: countryPackId,
            TrustRing: MemKernelTrustRing.User,
            Zone: MemKernelZone.Identity,
            SourceId: "rashtreeya:country-pack",
            Tags: ImmutableArray.Create("country-pack", "jurisdiction")), ct).ConfigureAwait(false);
    }

    public Task<MemKernelUpsertResult> RecordVerifiedPrimaryFactAsync(
        string key,
        string verbatimPrimaryText,
        string officialSourceCitation,
        CancellationToken ct = default) =>
        _store.UpsertFactAsync(new MemKernelFact(
            Key: key,
            Value: verbatimPrimaryText,
            TrustRing: MemKernelTrustRing.Tool,
            Zone: MemKernelZone.VerifiedFacts,
            SourceId: officialSourceCitation,
            Tags: ImmutableArray.Create("primary-source", "verified")), ct);

    public Task<MemKernelUpsertResult> RecordUntrustedCommentaryOrQuoteAsync(
        string key,
        string commentaryOrQuote,
        string originLabel,
        CancellationToken ct = default) =>
        _store.UpsertFactAsync(new MemKernelFact(
            Key: key,
            Value: commentaryOrQuote,
            TrustRing: MemKernelTrustRing.Assistant,
            Zone: MemKernelZone.WorkingContext,
            SourceId: originLabel,
            Tags: ImmutableArray.Create("commentary", "untrusted")), ct);

    public Task<MemKernelSubagentBrief> BuildCivicBriefAsync(
        string civicQuestionOrTask,
        int tokenBudget = 1200,
        CancellationToken ct = default) =>
        _store.BuildSubagentBriefAsync(civicQuestionOrTask, tokenBudget, ct);

    public Task<MemKernelIngestResult> IngestCivicReportAsync(
        string task,
        string report,
        CivicTrustRing trustRing,
        CancellationToken ct = default) =>
        _store.IngestSubagentReportAsync(task, report, MapTrustRing(trustRing), ct);

    public Task<MemKernelSnapshot> SnapshotAsync(CancellationToken ct = default) =>
        _store.SnapshotAsync(ct);

    public static MemKernelTrustRing MapTrustRing(CivicTrustRing ring) => ring switch
    {
        CivicTrustRing.UserRule => MemKernelTrustRing.User,
        CivicTrustRing.PrimaryOfficialRecord => MemKernelTrustRing.Tool,
        _ => MemKernelTrustRing.Assistant,
    };

    public ValueTask DisposeAsync() => _store.DisposeAsync();
}
