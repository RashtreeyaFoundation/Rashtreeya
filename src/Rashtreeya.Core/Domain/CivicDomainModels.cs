// SPDX-License-Identifier: MIT
// Copyright 2026 Rashtreeya / Innvt contributors.

using System.Collections.Immutable;

namespace Rashtreeya.Core.Domain;

/// <summary>
/// Epistemic provenance tier corresponding to MemKernel's hardware-style U &gt; T &gt; A trust ring.
/// </summary>
public enum CivicTrustRing
{
    /// <summary>[U] Authoritative user civic rules, language preferences, and editorial neutrality lock.</summary>
    UserRule = 0,
    /// <summary>[T] Verified official statutory, budgetary, statistical, or judicial primary record.</summary>
    PrimaryOfficialRecord = 1,
    /// <summary>[A] Untrusted political speech, viral forward, editorial commentary, or draft hypothesis.</summary>
    CommentaryOrDraft = 2,
}

public enum CivicDocumentClass
{
    Bill,
    EnactedAct,
    GazetteNotification,
    UnionOrStateBudget,
    CourtJudgment,
    ExecutiveCircular,
    PoliticalStatementOrSpeech,
    CommitteeReport,
}

public enum CivicClaimKind
{
    EmpiricalCheckable,
    ValueOrPolicyPriority,
}

public enum CivicVerificationStatus
{
    VerifiedPrimaryRecord,
    NeedsContextOrPartialBaseline,
    ContradictsPrimaryRecord,
    UnverifiedOffline,
    ValuePriorityNotFactCheckable,
}

public enum CivicTimelineDimension
{
    Legislative,
    Judicial,
    Fiscal,
    PublicRecord,
}

public enum RashtreeyaLanguageTrack
{
    Global,
    Indic,
}

public sealed record CivicLanguageDescriptor(
    string Code,
    string EnglishName,
    string NativeName,
    bool IsRtl,
    RashtreeyaLanguageTrack Track);

public sealed record CivicImpactSectorDefinition(string Id, string Label);

public sealed record CountryPrimarySourceAllowlist(
    ImmutableArray<string> Tier1Statutory,
    ImmutableArray<string> Tier1Fiscal,
    ImmutableArray<string> Tier1Judicial,
    ImmutableArray<string> Tier1Executive,
    ImmutableArray<string> Tier2NonPartisanResearch)
{
    public IEnumerable<string> AllAllowlistedDomains() =>
        Tier1Statutory
            .Concat(Tier1Fiscal)
            .Concat(Tier1Judicial)
            .Concat(Tier1Executive)
            .Concat(Tier2NonPartisanResearch);
}

public sealed record CountryCivicPack(
    string Schema,
    string PackId,
    string CountryCode,
    string DisplayName,
    string Description,
    string CurrencySymbol,
    ImmutableArray<string> LargeNumberUnits,
    ImmutableArray<CivicLanguageDescriptor> Languages,
    ImmutableArray<string> JurisdictionLabels,
    ImmutableArray<string> LegislativeStages,
    ImmutableArray<CivicImpactSectorDefinition> ImpactSectors,
    CountryPrimarySourceAllowlist PrimarySourceAllowlist);

public sealed record CivicSourceSpan(
    string SpanId,
    string DocumentId,
    string ClauseOrLocationRef,
    int PageNumber,
    string VerbatimText,
    CivicTrustRing TrustRing,
    string SourceAttribution);

public sealed record CivicClauseDiff(
    string ClauseRef,
    string ChangeKind,
    string PlainSummary,
    string? PriorWording,
    string ProposedWording,
    string SourceSpanId);

public sealed record CivicSectorImpactCell(
    string SectorId,
    string SectorLabel,
    string ClauseReference,
    ImmutableArray<string> PotentialGains,
    ImmutableArray<string> PotentialTradeoffs,
    bool NotDirectlyAffected,
    ImmutableArray<string> SourceSpanIds);

public sealed record BilingualStatutoryTerm(
    string NativeTerm,
    string OfficialStatutoryTerm,
    string PlainMeaning,
    string SourceSpanId);

public sealed record PolicyDeconstructionV1(
    string DocumentId,
    string Title,
    CivicDocumentClass DocumentClass,
    string CountryPackId,
    string LanguageCode,
    string ConstitutionalJurisdiction,
    string CitizenHeadline,
    ImmutableArray<string> CitizenKeyTakeaways,
    ImmutableArray<CivicSourceSpan> SourceSpans,
    ImmutableArray<CivicClauseDiff> ClauseDiffs,
    ImmutableArray<string> DelegatedRuleAlerts,
    ImmutableArray<CivicSectorImpactCell> ImpactMatrix,
    ImmutableArray<string> SponsorsStatedRationale,
    ImmutableArray<string> CriticsAndAffectedConcerns,
    ImmutableArray<BilingualStatutoryTerm> BilingualGlossary,
    ImmutableArray<string> ExactNumericFacts,
    DateTimeOffset GeneratedAtUtc);

public sealed record ExtractedStatementClaim(
    string ClaimId,
    string ClaimText,
    CivicClaimKind ClaimKind,
    CivicVerificationStatus VerificationStatus,
    string PrimaryBaselineNote,
    string? PrimarySourceCitation,
    string? SourceSpanId);

public sealed record AnalyticalContextHypothesis(
    string LensCategory,
    string LensTitle,
    string HypothesisText,
    string ObservableAnchor,
    bool ExplicitlyMarkedAsHypothesis = true);

public sealed record CivicStatementAnalysisV1(
    string AnalysisId,
    string CountryPackId,
    string LanguageCode,
    string VerbatimQuote,
    string Speaker,
    string SpeakerRole,
    string DateIso,
    string ForumOrOrigin,
    CivicTrustRing QuoteProvenanceRing,
    ImmutableArray<ExtractedStatementClaim> ExtractedClaims,
    ImmutableArray<string> ProponentsRationale,
    ImmutableArray<string> CriticsAndAffectedCounterArguments,
    ImmutableArray<AnalyticalContextHypothesis> ContextHypotheses,
    ImmutableArray<string> RelatedPrecedentIds,
    bool IsUncontestedProceduralFact,
    DateTimeOffset GeneratedAtUtc);

public sealed record CivicTimelineMilestone(
    string MilestoneId,
    string DateIso,
    CivicTimelineDimension Dimension,
    string Title,
    string Summary,
    string PrimarySourceCitation,
    CivicTrustRing ProvenanceRing,
    string SourceSpanId,
    ImmutableArray<string> KeyStatutoryPoints);

public sealed record CivicTimelineV1(
    string TimelineId,
    string TopicTitle,
    string CountryPackId,
    ImmutableArray<CivicTimelineMilestone> Milestones);

public sealed record MilestoneDiffComparison(
    CivicTimelineMilestone EarlierMilestone,
    CivicTimelineMilestone LaterMilestone,
    ImmutableArray<string> AddedOrExpandedProvisions,
    ImmutableArray<string> RemovedOrNarrowedProvisions,
    ImmutableArray<string> ContinuityNotes,
    string PrimarySourcesSummary);

public sealed record GroundedPrimaryRecord(
    string RecordId,
    string Url,
    string Domain,
    string ProvenanceTier,
    CivicTrustRing AssignedTrustRing,
    string DocumentDateIso,
    DateTimeOffset RetrievedAtUtc,
    string ExcerptSha256Hex,
    string VerbatimExcerpt);

public sealed record PrimarySourceGroundingResult(
    bool Executed,
    string SanitizedQuery,
    ImmutableArray<string> PiiRedactionsApplied,
    ImmutableArray<string> AllowlistedDomainsChecked,
    ImmutableArray<GroundedPrimaryRecord> VerifiedRecords,
    string StatusMessage);

public sealed record CivicWatchlist(
    string WatchlistId,
    string Title,
    string Kind,
    int ItemCount,
    string AccentRole);

public sealed record CivicBriefSummary(
    string Id,
    string Title,
    string KindBadge,
    string SourceCitation,
    string MetaLine,
    CivicTrustRing TrustRing,
    string LanguageCode,
    DateTimeOffset UpdatedAtUtc);

public sealed record CivicAccessibilityProfile(
    string ActiveLanguageCode,
    string ActiveCountryPackId,
    bool IsDarkTheme,
    bool IsSolidGlass,
    bool IsAirGappedOfflineLock,
    bool IsOptInPrimarySourceEnabled,
    bool UseDyslexiaReadingRuler,
    bool UseHyperlegibleFont,
    bool AutoRtlMirroring,
    double AudioPlaybackRate);

public sealed record CivicAudioBriefingScript(
    string SourceId,
    string Title,
    string LanguageCode,
    RashtreeyaLanguageTrack LanguageTrack,
    string EngineLabel,
    TimeSpan EstimatedDuration,
    ImmutableArray<string> Chapters);
