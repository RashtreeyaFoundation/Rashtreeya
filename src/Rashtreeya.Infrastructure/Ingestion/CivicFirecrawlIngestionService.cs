// SPDX-License-Identifier: MIT
// Copyright 2026 Rashtreeya / Innvt contributors.

using System.Collections.Immutable;
using Innvt.Framework.AI.Abstractions;
using Innvt.Framework.AI.Ava;
using Rashtreeya.Core.Domain;
using Rashtreeya.Core.Services;
using Rashtreeya.Infrastructure.Memory;

namespace Rashtreeya.Infrastructure.Ingestion;

/// <summary>
/// Provenance-stamped result of ingesting a local Parliamentary Bill, Gazette, Court Order,
/// or official HTML/PDF document via live native Rust <see cref="IFirecrawlEngine"/>
/// (<c>ava_firecrawl_*</c>) into Rashtreeya's <see cref="CivicMemKernelService"/> (<c>U &gt; T &gt; A</c>)
/// and non-partisan <see cref="PolicyDeconstructionV1"/> pipeline.
/// </summary>
public sealed record CivicPrimaryIngestionOutcome(
    FirecrawlPageDocument ExtractedDocument,
    MemKernelIngestResult MemKernelIngest,
    MemKernelTrustRing EffectiveTrustRing,
    string PortalTrustTier,
    string NormalizedMarkdown,
    string SourceAttribution,
    PolicyDeconstructionV1 DeconstructedPolicy);

/// <summary>
/// Live native Rust <see cref="IFirecrawlEngine"/> adapter for Rashtreeya's offline primary-source
/// Gazette, Parliamentary Bill, Budget, and Court Order ingestion pipeline.
///
/// Security &amp; Editorial Integrity Guarantees:
/// - Zero mocks: dispatches directly to <c>ava_firecrawl_scrape</c>, <c>ava_firecrawl_crawl</c>,
///   <c>ava_firecrawl_map</c>, and <c>ava_firecrawl_extract_to_memkernel</c> via <see cref="AvaFirecrawlEngine"/>.
/// - Air-gap default: strictly sets <c>AllowRemoteEgress = false</c> and <c>AllowLoopbackFixtures = false</c>.
/// - Fail-closed SSRF guard: rejects private/loopback/link-local/metadata/non-HTTP(S) URIs before native dispatch.
/// - Strict <c>U &gt; T &gt; A</c> trust-ring ceiling: allowlisted official country-pack portals ingest into
///   <see cref="MemKernelTrustRing.Tool"/> (<c>[T]</c> VerifiedFacts); non-allowlisted commentary strictly downgrades
///   to <see cref="MemKernelTrustRing.Assistant"/> (<c>[A]</c> WorkingContext); <see cref="MemKernelTrustRing.User"/>
///   (<c>[U]</c> Editorial Neutrality Charter) can NEVER be written or overwritten by ingested content.
/// </summary>
public sealed class CivicFirecrawlIngestionService
{
    public const string CivicNamespace = "rashtreeya.civic";

    private readonly IFirecrawlEngine _firecrawlEngine;
    private readonly CivicMemKernelService _memKernel;
    private readonly CountryCivicPackRegistry _packRegistry;
    private readonly OptInPrimarySourceGroundingService _groundingPolicy;
    private readonly CivicAnalysisEngine _analysisEngine;

    public CivicFirecrawlIngestionService(
        IFirecrawlEngine firecrawlEngine,
        CivicMemKernelService memKernel,
        CountryCivicPackRegistry? packRegistry = null,
        CivicAnalysisEngine? analysisEngine = null)
    {
        ArgumentNullException.ThrowIfNull(firecrawlEngine);
        ArgumentNullException.ThrowIfNull(memKernel);
        _firecrawlEngine = firecrawlEngine;
        _memKernel = memKernel;
        _packRegistry = packRegistry ?? new CountryCivicPackRegistry();
        _groundingPolicy = new OptInPrimarySourceGroundingService(_packRegistry);
        _analysisEngine = analysisEngine ?? new CivicAnalysisEngine(_packRegistry);
    }

    public IFirecrawlEngine Engine => _firecrawlEngine;
    public bool IsNativeBackendActive => _firecrawlEngine.IsNativeBackendActive;

    /// <summary>
    /// Attempts to open the live native <see cref="AvaFirecrawlEngine"/> from the staged
    /// <c>libava_mobile_ffi</c> library and wrap it with Rashtreeya's civic provenance guards.
    /// </summary>
    public static bool TryCreateFromStagedNative(
        CivicMemKernelService memKernel,
        string? stagedBaseDirectory,
        out CivicFirecrawlIngestionService? service,
        out string? errorMessage,
        CountryCivicPackRegistry? packRegistry = null,
        CivicAnalysisEngine? analysisEngine = null)
    {
        ArgumentNullException.ThrowIfNull(memKernel);
        service = null;

        if (!AvaNativeLibraryApi.TryLoadDefault(out var libraryApi, out errorMessage, stagedBaseDirectory))
            return false;

        if (!AvaFirecrawlEngine.TryCreate(libraryApi, out var engine, out errorMessage))
            return false;

        service = new CivicFirecrawlIngestionService(engine, memKernel, packRegistry, analysisEngine);
        errorMessage = null;
        return true;
    }

    /// <summary>
    /// Ingests an offline Parliamentary Bill, Gazette, Budget, or Court Order HTML/PDF document
    /// through live native Rust <c>ava_firecrawl_extract_to_memkernel</c>, strictly enforcing SSRF refusal,
    /// country-pack primary-source trust-ring classification (<c>[T]</c> vs <c>[A]</c>), zero <c>[U]</c> overwrite,
    /// and automated non-partisan neutrality checks.
    /// </summary>
    public async Task<CivicPrimaryIngestionOutcome> IngestPrimaryDocumentToMemKernelAsync(
        string documentId,
        string sourceUri,
        string inlineUtf8Content,
        string? mimeHint = null,
        string? fallbackTitle = null,
        CivicDocumentClass documentClass = CivicDocumentClass.Bill,
        string countryPackId = CountryCivicPackRegistry.IndiaPackId,
        string languageCode = "en-IN",
        bool allowNonAllowlistedAsCommentary = false,
        MemKernelTrustRing? requestedTrustRingOverride = null,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(documentId);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceUri);
        ArgumentException.ThrowIfNullOrWhiteSpace(inlineUtf8Content);

        // 1. Hard fail-closed SSRF & URI scheme validation (blocks private IPs, metadata, loopback, file://, userinfo, port 0).
        FirecrawlSsrfPolicy.ValidateTargetUri(sourceUri, allowLoopbackFixtures: false, nameof(sourceUri));
        var parsedUri = new Uri(sourceUri, UriKind.Absolute);
        if (!OptInPrimarySourceGroundingService.IsSafePublicHttpsUri(parsedUri))
        {
            throw new ArgumentException(
                $"ssrf_blocked: Rashtreeya primary-source ingestion requires a public HTTPS URI ('{sourceUri}').",
                nameof(sourceUri));
        }

        // 2. Hard [U] Editorial Charter ceiling — ingested external/document content can NEVER claim User trust ring.
        if (requestedTrustRingOverride == MemKernelTrustRing.User)
        {
            throw new ArgumentException(
                "trust_ring_violation: Ingested civic documents or web commentary can never write to MemKernel [U] User ring.",
                nameof(requestedTrustRingOverride));
        }

        // 3. Classify provenance trust tier against Country Civic Pack official primary-source allowlist.
        var isAllowlisted = _groundingPolicy.IsAllowlistedOfficialUrl(
            parsedUri,
            countryPackId,
            out var portalTrustTier,
            out _);

        if (!isAllowlisted && !allowNonAllowlistedAsCommentary)
        {
            throw new InvalidOperationException(
                $"source_not_allowlisted: Domain '{parsedUri.Host}' is not an allowlisted official portal in pack '{countryPackId}'. " +
                "Pass allowNonAllowlistedAsCommentary=true to quarantine it strictly in MemKernel [A] Assistant ring.");
        }

        var effectiveRing = isAllowlisted
            ? (requestedTrustRingOverride ?? MemKernelTrustRing.Tool)
            : MemKernelTrustRing.Assistant;
        var effectiveZone = effectiveRing == MemKernelTrustRing.Tool
            ? MemKernelZone.VerifiedFacts
            : MemKernelZone.WorkingContext;

        // 4. Execute LIVE native Rust ava_firecrawl_extract_to_memkernel (offline, zero network egress).
        var scrapeRequest = new FirecrawlScrapeRequest(
            RequestId: $"rashtreeya-ingest-{documentId}",
            SourceUri: sourceUri,
            InlineUtf8: inlineUtf8Content,
            MimeHint: mimeHint,
            Formats: ImmutableArray.Create(
                FirecrawlOutputFormat.Markdown,
                FirecrawlOutputFormat.Links),
            AllowRemoteEgress: false,
            AllowLoopbackFixtures: false,
            OnlyMainContent: true);

        var ingestOptions = new FirecrawlMemKernelIngestOptions(
            Namespace: CivicNamespace,
            Zone: effectiveZone,
            TrustRing: effectiveRing,
            MaxChunkBytes: 2048);

        var extractResult = await _firecrawlEngine.ExtractToMemKernelAsync(
            _memKernel.Store,
            scrapeRequest,
            ingestOptions,
            ct).ConfigureAwait(false);

        var extractedMarkdown = (extractResult.Document.Markdown ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(extractedMarkdown))
        {
            throw new InvalidOperationException(
                $"Firecrawl extracted empty Markdown content for '{sourceUri}'.");
        }

        var title = !string.IsNullOrWhiteSpace(extractResult.Document.Title)
            ? extractResult.Document.Title!
            : !string.IsNullOrWhiteSpace(extractResult.Document.Metadata.Title)
                ? extractResult.Document.Metadata.Title!
                : !string.IsNullOrWhiteSpace(fallbackTitle)
                    ? fallbackTitle!
                    : $"Official Civic Record ({parsedUri.Host})";

        var shortHash = extractResult.Document.ContentSha256.Length >= 12
            ? extractResult.Document.ContentSha256[..12]
            : extractResult.Document.ContentSha256;
        var ringTag = MemKernelTrustRingPolicy.ToShortBadge(effectiveRing);
        var attribution = $"{parsedUri.Host} · {portalTrustTier} {ringTag} · sha256:{shortHash}";

        // 5. Feed clean extracted Markdown directly into Rashtreeya's neutrality-guarded 6-sector deconstructor.
        var policy = _analysisEngine.DeconstructPolicyOffline(
            documentId: documentId,
            title: title,
            rawPrimaryText: extractedMarkdown,
            sourceAttribution: attribution,
            documentClass: documentClass,
            countryPackId: countryPackId,
            languageCode: languageCode);

        return new CivicPrimaryIngestionOutcome(
            ExtractedDocument: extractResult.Document,
            MemKernelIngest: extractResult.MemKernelIngest,
            EffectiveTrustRing: effectiveRing,
            PortalTrustTier: portalTrustTier,
            NormalizedMarkdown: extractedMarkdown,
            SourceAttribution: attribution,
            DeconstructedPolicy: policy);
    }

    /// <summary>
    /// Crawls an offline multi-page official Gazette or Parliamentary archive bundle via live native Rust
    /// <c>ava_firecrawl_crawl</c> with fail-closed air-gap and SSRF protection.
    /// </summary>
    public Task<FirecrawlCrawlOutcome> CrawlOfflineGazetteArchiveAsync(
        string requestId,
        string rootUri,
        FirecrawlArchiveBundle archiveBundle,
        int maxDepth = 2,
        int maxPages = 16,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(archiveBundle);
        FirecrawlSsrfPolicy.ValidateTargetUri(rootUri, allowLoopbackFixtures: false, nameof(rootUri));

        var req = new FirecrawlCrawlRequest(
            RequestId: requestId,
            RootUri: rootUri,
            ArchiveBundle: archiveBundle,
            Formats: ImmutableArray.Create(FirecrawlOutputFormat.Markdown, FirecrawlOutputFormat.Links),
            MaxDepth: maxDepth,
            MaxPages: maxPages,
            AllowRemoteEgress: false,
            AllowLoopbackFixtures: false);

        return _firecrawlEngine.CrawlAsync(req, ct);
    }

    /// <summary>
    /// Discovers allowlisted bill/clause links inside an offline Parliamentary archive bundle via live native Rust
    /// <c>ava_firecrawl_map</c>.
    /// </summary>
    public Task<FirecrawlMapOutcome> MapOfflineGazetteArchiveAsync(
        string requestId,
        string rootUri,
        FirecrawlArchiveBundle archiveBundle,
        string? search = null,
        int limit = 64,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(archiveBundle);
        FirecrawlSsrfPolicy.ValidateTargetUri(rootUri, allowLoopbackFixtures: false, nameof(rootUri));

        var req = new FirecrawlMapRequest(
            RequestId: requestId,
            RootUri: rootUri,
            ArchiveBundle: archiveBundle,
            Search: search,
            Limit: limit,
            AllowRemoteEgress: false,
            AllowLoopbackFixtures: false);

        return _firecrawlEngine.MapAsync(req, ct);
    }
}
