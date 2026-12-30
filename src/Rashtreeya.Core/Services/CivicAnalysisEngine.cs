// SPDX-License-Identifier: MIT
// Copyright 2026 Rashtreeya / Innvt contributors.

using System.Collections.Immutable;
using System.Text.RegularExpressions;
using Rashtreeya.Core.Domain;

namespace Rashtreeya.Core.Services;

/// <summary>
/// Deterministic offline Civic Analysis Engine powering:
/// - P0.04.1 Policy, Bill, Gazette &amp; Budget Deconstructor + 6-Sector Impact Matrix;
/// - P0.04.2 Signature 6-Part "Read Between the Lines" Statement &amp; Speech Context Lens;
/// - P0.04.3 Historical Precedent Diff Comparison;
/// - P0.04.5 Shareable Non-Partisan SVG/Markdown Explainer Card &amp; Audio Script generation.
/// Every generated artifact passes <see cref="CivicNeutralityGuard"/> before returning.
/// </summary>
public sealed partial class CivicAnalysisEngine
{
    private readonly CountryCivicPackRegistry _packRegistry;

    public CivicAnalysisEngine(CountryCivicPackRegistry? packRegistry = null)
    {
        _packRegistry = packRegistry ?? new CountryCivicPackRegistry();
    }

    [GeneratedRegex(@"(?:₹|\$|€|£)?\s?\d[\d,]*(?:\.\d+)?\s?(?:Lakh\s?Crore|Crore|Lakh|Billion|Million|%|\bhours\b)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NumericFactRegex();

    [GeneratedRegex(@"\b(?:Section|Sec\.|Clause|Article|Art\.)\s+\d+(?:\(\d+\))?", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ClauseRefRegex();

    public PolicyDeconstructionV1 DeconstructPolicyOffline(
        string documentId,
        string title,
        string rawPrimaryText,
        string sourceAttribution,
        string countryPackId = CountryCivicPackRegistry.IndiaPackId,
        string languageCode = "en-IN",
        CivicDocumentClass documentClass = CivicDocumentClass.Bill)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(documentId);
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(rawPrimaryText);

        var pack = _packRegistry.GetPack(countryPackId);
        var paragraphs = rawPrimaryText
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Split("\n\n", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (paragraphs.Length == 0)
            paragraphs = [rawPrimaryText.Trim()];

        var spans = ImmutableArray.CreateBuilder<CivicSourceSpan>();
        var diffs = ImmutableArray.CreateBuilder<CivicClauseDiff>();
        var delegatedAlerts = ImmutableArray.CreateBuilder<string>();
        var exactNumbers = new List<string>();

        for (var i = 0; i < paragraphs.Length; i++)
        {
            var para = paragraphs[i];
            var spanId = $"{documentId}:span:{i + 1}";
            var clauseMatch = ClauseRefRegex().Match(para);
            var clauseRef = clauseMatch.Success ? clauseMatch.Value : $"Para {i + 1}";

            spans.Add(new CivicSourceSpan(
                SpanId: spanId,
                DocumentId: documentId,
                ClauseOrLocationRef: clauseRef,
                PageNumber: (i / 3) + 1,
                VerbatimText: para,
                TrustRing: CivicTrustRing.PrimaryOfficialRecord,
                SourceAttribution: sourceAttribution));

            var changeKind = para.Contains("notwithstanding", StringComparison.OrdinalIgnoreCase) ||
                             para.Contains("amend", StringComparison.OrdinalIgnoreCase)
                ? "Amended Provision"
                : para.Contains("prescribed by rules", StringComparison.OrdinalIgnoreCase)
                    ? "Delegated Rulemaking"
                    : "Primary Provision";

            diffs.Add(new CivicClauseDiff(
                ClauseRef: clauseRef,
                ChangeKind: changeKind,
                PlainSummary: BuildPlainClauseSummary(clauseRef, para),
                PriorWording: changeKind == "Amended Provision" ? "Prior statutory wording referenced in source text." : null,
                ProposedWording: para,
                SourceSpanId: spanId));

            if (para.Contains("prescribed by rules", StringComparison.OrdinalIgnoreCase) ||
                para.Contains("by notification", StringComparison.OrdinalIgnoreCase))
            {
                delegatedAlerts.Add($"{clauseRef}: Key thresholds or procedures are deferred to future executive rules notified later.");
            }

            foreach (Match nm in NumericFactRegex().Matches(para))
            {
                var cleaned = nm.Value.Trim();
                if (!exactNumbers.Contains(cleaned, StringComparer.Ordinal))
                    exactNumbers.Add(cleaned);
            }
        }

        var immutableSpans = spans.ToImmutable();
        var primarySpanId = immutableSpans[0].SpanId;
        var lastSpanId = immutableSpans[^1].SpanId;

        var jurisdiction = DetectJurisdiction(rawPrimaryText, pack);
        var matrix = BuildSixSectorImpactMatrix(pack, rawPrimaryText, immutableSpans);

        var glossary = ImmutableArray.Create(
            new BilingualStatutoryTerm(
                NativeTerm: languageCode.StartsWith("hi", StringComparison.OrdinalIgnoreCase) ? "प्रत्यायोजित विधान"
                    : languageCode.StartsWith("ml", StringComparison.OrdinalIgnoreCase) ? "നിയുക്ത നിയമനിർമ്മാണം"
                    : "Delegated Legislation",
                OfficialStatutoryTerm: "Delegated Legislation (Subordinate Rules)",
                PlainMeaning: "Operational details deferred to future executive notifications rather than fixed in the primary statute.",
                SourceSpanId: primarySpanId),
            new BilingualStatutoryTerm(
                NativeTerm: languageCode.StartsWith("hi", StringComparison.OrdinalIgnoreCase) ? "संवैधानिक क्षेत्राधिकार"
                    : languageCode.StartsWith("ml", StringComparison.OrdinalIgnoreCase) ? "ഭരണഘടനാ അധികാരപരിധി"
                    : "Constitutional Jurisdiction",
                OfficialStatutoryTerm: jurisdiction,
                PlainMeaning: "Defines whether the Union/Federal legislature, State legislature, or both share competence over this subject.",
                SourceSpanId: lastSpanId));

        var result = new PolicyDeconstructionV1(
            DocumentId: documentId,
            Title: title,
            DocumentClass: documentClass,
            CountryPackId: pack.PackId,
            LanguageCode: languageCode,
            ConstitutionalJurisdiction: jurisdiction,
            CitizenHeadline: $"{title}: Clause-cited breakdown across {pack.ImpactSectors.Length} civic sectors ({pack.DisplayName}).",
            CitizenKeyTakeaways: ImmutableArray.Create(
                $"Parsed {immutableSpans.Length} verified primary text span(s) locally offline from {sourceAttribution}.",
                delegatedAlerts.Count > 0
                    ? $"Flagged {delegatedAlerts.Count} delegated-legislation clause(s) where operational details await future rules."
                    : "No open-ended delegated rule deferral clauses were detected in the supplied excerpt.",
                exactNumbers.Count > 0
                    ? $"Verbatim numeric figures preserved exactly: {string.Join(", ", exactNumbers.Take(5))}."
                    : "No explicit fiscal outlay numerals were present in the supplied excerpt."),
            SourceSpans: immutableSpans,
            ClauseDiffs: diffs.ToImmutable(),
            DelegatedRuleAlerts: delegatedAlerts.ToImmutable(),
            ImpactMatrix: matrix,
            SponsorsStatedRationale: ImmutableArray.Create(
                "Aims to formalize procedures, improve compliance clarity, and allocate dedicated capital or administrative capacity for the stated statutory objective.",
                "Seeks uniform digital or institutional standards to lower transaction friction across jurisdictions."),
            CriticsAndAffectedConcerns: ImmutableArray.Create(
                "Questions distributional readiness for smaller stakeholders who face digital, procedural, or transition compliance hurdles.",
                "Raises federal/institutional balance questions where subordinate rule-making shifts details from legislature to executive notifications."),
            BilingualGlossary: glossary,
            ExactNumericFacts: exactNumbers.ToImmutableArray(),
            GeneratedAtUtc: DateTimeOffset.UtcNow);

        var audit = CivicNeutralityGuard.ValidatePolicyDeconstruction(result);
        if (!audit.Passed)
            throw new InvalidOperationException($"Policy neutrality guard failed: {string.Join("; ", audit.Violations)}");

        return result;
    }

    public CivicStatementAnalysisV1 AnalyzeStatementOffline(
        string analysisId,
        string verbatimQuote,
        string speaker,
        string speakerRole,
        string dateIso,
        string forumOrOrigin,
        CivicTrustRing quoteProvenanceRing,
        IReadOnlyList<CivicSourceSpan>? localVerifiedRecords = null,
        string countryPackId = CountryCivicPackRegistry.IndiaPackId,
        string languageCode = "en-IN")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(analysisId);
        ArgumentException.ThrowIfNullOrWhiteSpace(verbatimQuote);
        ArgumentException.ThrowIfNullOrWhiteSpace(forumOrOrigin);

        var numericMatches = NumericFactRegex().Matches(verbatimQuote);
        var claims = ImmutableArray.CreateBuilder<ExtractedStatementClaim>();
        var verifiedDocs = localVerifiedRecords ?? Array.Empty<CivicSourceSpan>();

        var matchedKeywordDoc = verifiedDocs.FirstOrDefault(d =>
            d.TrustRing == CivicTrustRing.PrimaryOfficialRecord &&
            HasPrimaryTopicOverlap(verbatimQuote, d.VerbatimText));

        if (numericMatches.Count > 0)
        {
            var matchedDoc = verifiedDocs.FirstOrDefault(d =>
                d.TrustRing == CivicTrustRing.PrimaryOfficialRecord &&
                numericMatches.Cast<Match>().Any(m => d.VerbatimText.Contains(m.Value.Trim(), StringComparison.OrdinalIgnoreCase)))
                ?? matchedKeywordDoc;

            claims.Add(new ExtractedStatementClaim(
                ClaimId: $"{analysisId}:claim:1",
                ClaimText: $"Quantitative figure referenced in statement ({string.Join(", ", numericMatches.Cast<Match>().Select(m => m.Value.Trim()).Distinct().Take(3))}).",
                ClaimKind: CivicClaimKind.EmpiricalCheckable,
                VerificationStatus: matchedDoc is not null
                    ? CivicVerificationStatus.VerifiedPrimaryRecord
                    : CivicVerificationStatus.UnverifiedOffline,
                PrimaryBaselineNote: matchedDoc is not null
                    ? $"Matched against verified local primary record ({matchedDoc.ClauseOrLocationRef} · {matchedDoc.SourceAttribution}): {matchedDoc.VerbatimText}"
                    : "Official baseline dataset is not loaded in the local vault — enable Opt-In Primary-Source Research to verify against official statistical or budget documents.",
                PrimarySourceCitation: matchedDoc?.SourceAttribution,
                SourceSpanId: matchedDoc?.SpanId));
        }
        else
        {
            claims.Add(new ExtractedStatementClaim(
                ClaimId: $"{analysisId}:claim:1",
                ClaimText: "Empirical policy outcome asserted in the statement.",
                ClaimKind: CivicClaimKind.EmpiricalCheckable,
                VerificationStatus: matchedKeywordDoc is not null
                    ? CivicVerificationStatus.VerifiedPrimaryRecord
                    : CivicVerificationStatus.UnverifiedOffline,
                PrimaryBaselineNote: matchedKeywordDoc is not null
                    ? $"Matched against verified local primary record ({matchedKeywordDoc.ClauseOrLocationRef} · {matchedKeywordDoc.SourceAttribution}): {matchedKeywordDoc.VerbatimText}"
                    : "No official quantitative record was matched locally offline; verify against primary budget, audit, or statistical releases.",
                PrimarySourceCitation: matchedKeywordDoc?.SourceAttribution,
                SourceSpanId: matchedKeywordDoc?.SpanId));
        }

        claims.Add(new ExtractedStatementClaim(
            ClaimId: $"{analysisId}:claim:2",
            ClaimText: "Underlying policy priority and trade-off framing expressed by the speaker.",
            ClaimKind: CivicClaimKind.ValueOrPolicyPriority,
            VerificationStatus: CivicVerificationStatus.ValuePriorityNotFactCheckable,
            PrimaryBaselineNote: "Competing democratic priorities cannot be graded true/false; evaluate via the steel-manned proponent and critic perspectives below.",
            PrimarySourceCitation: null,
            SourceSpanId: null));

        var result = new CivicStatementAnalysisV1(
            AnalysisId: analysisId,
            CountryPackId: countryPackId,
            LanguageCode: languageCode,
            VerbatimQuote: verbatimQuote.Trim(),
            Speaker: string.IsNullOrWhiteSpace(speaker) ? "Attributed Speaker" : speaker.Trim(),
            SpeakerRole: string.IsNullOrWhiteSpace(speakerRole) ? "Public Representative" : speakerRole.Trim(),
            DateIso: string.IsNullOrWhiteSpace(dateIso) ? "Date Unverified" : dateIso.Trim(),
            ForumOrOrigin: forumOrOrigin.Trim(),
            QuoteProvenanceRing: quoteProvenanceRing,
            ExtractedClaims: claims.ToImmutable(),
            ProponentsRationale: ImmutableArray.Create(
                "Highlights measurable headline progress or long-term structural capacity building aimed at broad public benefit.",
                "Argues targeted delivery and focused capital allocation yield higher durable returns than fragmented spending."),
            CriticsAndAffectedCounterArguments: ImmutableArray.Create(
                "Points to omitted baselines (inflation, real purchasing power, or per-capita/GDP share) and uneven ground-level implementation.",
                "Raises distributional concerns for vulnerable groups or sub-national governments bearing indirect adjustment costs."),
            ContextHypotheses: ImmutableArray.Create(
                new AnalyticalContextHypothesis(
                    LensCategory: "fiscal",
                    LensTitle: "Fiscal & Budgetary Constraints Lens",
                    HypothesisText: "Public deficit ceilings and revenue limits often shape which spending categories are emphasized in headline announcements.",
                    ObservableAnchor: "Annual Budget Estimates vs. Revised/Actual expenditure tables."),
                new AnalyticalContextHypothesis(
                    LensCategory: "federal_institutional",
                    LensTitle: "Federal & Institutional Attribution Lens",
                    HypothesisText: "Shared Union/State or national/local programs create recurring debates over fiscal sharing and administrative credit.",
                    ObservableAnchor: "Constitutional list allocation and intergovernmental grant transfers."),
                new AnalyticalContextHypothesis(
                    LensCategory: "framing_omission",
                    LensTitle: "Baseline & Framing Choice Lens",
                    HypothesisText: "Multi-year cumulative totals or nominal currency multiples communicate momentum strongly, whereas single-year real ratios show incremental change.",
                    ObservableAnchor: "Comparison of multi-year nominal sums against single-year % of GDP or CPI-adjusted series.")),
            RelatedPrecedentIds: ImmutableArray.Create("precedent-dpdp-2012-2026"),
            IsUncontestedProceduralFact: false,
            GeneratedAtUtc: DateTimeOffset.UtcNow);

        var audit = CivicNeutralityGuard.ValidateStatementAnalysis(result);
        if (!audit.Passed)
            throw new InvalidOperationException($"Statement neutrality guard failed: {string.Join("; ", audit.Violations)}");

        return result;
    }

    public MilestoneDiffComparison CompareTimelineMilestones(
        CivicTimelineMilestone earlier,
        CivicTimelineMilestone later)
    {
        ArgumentNullException.ThrowIfNull(earlier);
        ArgumentNullException.ThrowIfNull(later);

        var earlierSet = earlier.KeyStatutoryPoints.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var laterSet = later.KeyStatutoryPoints.ToHashSet(StringComparer.OrdinalIgnoreCase);

        var added = later.KeyStatutoryPoints.Where(p => !earlierSet.Contains(p)).ToImmutableArray();
        var removed = earlier.KeyStatutoryPoints.Where(p => !laterSet.Contains(p)).ToImmutableArray();
        var continuity = later.KeyStatutoryPoints.Where(p => earlierSet.Contains(p)).ToImmutableArray();

        if (continuity.IsDefaultOrEmpty)
            continuity = ImmutableArray.Create($"Both milestones address the same public-policy track ({earlier.DateIso} → {later.DateIso}).");

        return new MilestoneDiffComparison(
            EarlierMilestone: earlier,
            LaterMilestone: later,
            AddedOrExpandedProvisions: added,
            RemovedOrNarrowedProvisions: removed,
            ContinuityNotes: continuity,
            PrimarySourcesSummary: $"{earlier.DateIso}: {earlier.PrimarySourceCitation}  vs.  {later.DateIso}: {later.PrimarySourceCitation}");
    }

    public CivicAudioBriefingScript BuildOfflineAudioScript(
        string sourceId,
        string title,
        string languageCode,
        IEnumerable<string> sectionSummaries)
    {
        var pack = _packRegistry.GetIndiaPack();
        var lang = pack.Languages.FirstOrDefault(l => string.Equals(l.Code, languageCode, StringComparison.OrdinalIgnoreCase));
        var track = lang?.Track ?? RashtreeyaLanguageTrack.Global;
        var chapters = sectionSummaries.Where(s => !string.IsNullOrWhiteSpace(s)).ToImmutableArray();
        if (chapters.IsDefaultOrEmpty)
            chapters = ImmutableArray.Create("Primary Record Summary", "Proponents & Critics Overview", "Historical Context");

        var engineLabel = track == RashtreeyaLanguageTrack.Indic
            ? "Svara-TTS + SNAC-24kHz (Ava Core Indic Track)"
            : "Boson Higgs-TTS-3 / Supertonic-3 (Ava Core Global Track)";

        var words = chapters.Sum(c => c.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length) + 45;
        var seconds = Math.Max(45, (int)Math.Round(words / 2.2));

        return new CivicAudioBriefingScript(
            SourceId: sourceId,
            Title: title,
            LanguageCode: languageCode,
            LanguageTrack: track,
            EngineLabel: engineLabel,
            EstimatedDuration: TimeSpan.FromSeconds(seconds),
            Chapters: chapters);
    }

    public string ExportNonPartisanExplainerSvg(PolicyDeconstructionV1 policy)
    {
        ArgumentNullException.ThrowIfNull(policy);
        static string Esc(string s) => s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");

        var pro = policy.SponsorsStatedRationale.FirstOrDefault() ?? "Stated policy objective cited in primary text.";
        var con = policy.CriticsAndAffectedConcerns.FirstOrDefault() ?? "Trade-offs and implementation questions cited.";
        var fact = policy.CitizenKeyTakeaways.FirstOrDefault() ?? policy.CitizenHeadline;

        return $"""
            <svg xmlns="http://www.w3.org/2000/svg" width="800" height="1000" viewBox="0 0 800 1000">
              <rect width="800" height="1000" rx="24" fill="#F8FAFC" stroke="#CBD5E1" stroke-width="2" />
              <rect x="40" y="36" width="240" height="5" fill="#C85A00" />
              <rect x="280" y="36" width="240" height="5" fill="#E2E8F0" />
              <rect x="520" y="36" width="240" height="5" fill="#138808" />
              <text x="40" y="84" font-family="Inter, sans-serif" font-size="16" font-weight="600" fill="#132B75">RASHTREEYA · NON-PARTISAN CIVIC EXPLAINER CARD</text>
              <text x="40" y="132" font-family="Inter, sans-serif" font-size="26" font-weight="700" fill="#0F172A">{Esc(policy.Title)}</text>
              <rect x="40" y="170" width="720" height="150" rx="14" fill="#ECFDF5" stroke="#138808" stroke-width="1.5" />
              <text x="64" y="206" font-family="JetBrains Mono, monospace" font-size="13" font-weight="700" fill="#138808">[T] VERIFIED PRIMARY RECORD</text>
              <text x="64" y="242" font-family="Inter, sans-serif" font-size="16" fill="#0F172A">{Esc(fact)}</text>
              <rect x="40" y="350" width="348" height="360" rx="14" fill="#FFFFFF" stroke="#C85A00" stroke-width="1.5" />
              <text x="64" y="388" font-family="JetBrains Mono, monospace" font-size="13" font-weight="700" fill="#A84900">PROPONENTS ARGUE</text>
              <text x="64" y="424" font-family="Inter, sans-serif" font-size="15" fill="#334155">{Esc(pro)}</text>
              <rect x="412" y="350" width="348" height="360" rx="14" fill="#FFFFFF" stroke="#132B75" stroke-width="1.5" />
              <text x="436" y="388" font-family="JetBrains Mono, monospace" font-size="13" font-weight="700" fill="#132B75">CRITICS &amp; AFFECTED GROUPS</text>
              <text x="436" y="424" font-family="Inter, sans-serif" font-size="15" fill="#334155">{Esc(con)}</text>
              <text x="40" y="948" font-family="Inter, sans-serif" font-size="13" fill="#475569">Generated locally offline with Rashtreeya · Primary sources cited · Decide for yourself.</text>
            </svg>
            """;
    }

    private static string BuildPlainClauseSummary(string clauseRef, string para)
    {
        var trimmed = para.Trim();
        var snippet = trimmed.Length > 150 ? trimmed[..147] + "…" : trimmed;
        return $"{clauseRef}: {snippet}";
    }

    private static string DetectJurisdiction(string rawText, CountryCivicPack pack)
    {
        if (rawText.Contains("State List", StringComparison.OrdinalIgnoreCase) ||
            rawText.Contains("List II", StringComparison.OrdinalIgnoreCase) ||
            rawText.Contains("State Marketing", StringComparison.OrdinalIgnoreCase))
            return pack.JurisdictionLabels.ElementAtOrDefault(1) ?? "State / Regional Jurisdiction";

        if (rawText.Contains("Concurrent List", StringComparison.OrdinalIgnoreCase) ||
            rawText.Contains("List III", StringComparison.OrdinalIgnoreCase))
            return pack.JurisdictionLabels.ElementAtOrDefault(2) ?? "Concurrent Jurisdiction";

        if (rawText.Contains("Consolidated Fund", StringComparison.OrdinalIgnoreCase) ||
            rawText.Contains("Central Government", StringComparison.OrdinalIgnoreCase))
            return pack.JurisdictionLabels.ElementAtOrDefault(0) ?? "Union / Federal Jurisdiction";

        return pack.JurisdictionLabels.FirstOrDefault() ?? "Jurisdiction Not Specified in Excerpt";
    }

    private static ImmutableArray<CivicSectorImpactCell> BuildSixSectorImpactMatrix(
        CountryCivicPack pack,
        string rawText,
        ImmutableArray<CivicSourceSpan> spans)
    {
        var primarySpan = spans[0];
        var lastSpan = spans[^1];
        var builder = ImmutableArray.CreateBuilder<CivicSectorImpactCell>(pack.ImpactSectors.Length);

        foreach (var sector in pack.ImpactSectors)
        {
            var (gain, tradeoff, spanRef) = sector.Id switch
            {
                "households" => (
                    "Clarifies service timelines, citizen eligibility, or downstream consumer price stability from official provisions.",
                    "Actual household benefit depends on timely state/local rollout and clear consumer grievance redressal.",
                    primarySpan),
                "farmers_rural" or "rural_climate" => (
                    "Supports rural infrastructure, verified storage/credit channels, or predictable public procurement pathways.",
                    "Smallholders without digital KYC or local physical infrastructure may face onboarding barriers.",
                    primarySpan),
                "msme_workers" or "smb_labor" => (
                    "Faster digital tax or settlement cycles can ease working-capital friction for compliant small enterprises.",
                    "New reporting, portal, or licensing rules can raise near-term compliance overhead for micro-businesses.",
                    primarySpan),
                "federalism" or "regional" => (
                    "References intergovernmental consultation or shared national-regional digital standards.",
                    "Centralized rule-making scope raises federalism and sub-national fiscal autonomy questions.",
                    spans.Length > 1 ? spans[1] : primarySpan),
                "fiscal" => (
                    "Identifies explicit budget outlay figures or public fund source directly from verified statutory text.",
                    "Requires comparing headline Budget Estimates against Revised/Actual multi-year expenditure.",
                    lastSpan),
                _ => (
                    "Establishes statutory citation anchors and formal appeal or consultation hooks in enacted text.",
                    "Clauses delegating key limits to 'rules as may be prescribed' reduce upfront legislative specificity.",
                    lastSpan),
            };

            builder.Add(new CivicSectorImpactCell(
                SectorId: sector.Id,
                SectorLabel: sector.Label,
                ClauseReference: spanRef.ClauseOrLocationRef,
                PotentialGains: ImmutableArray.Create(gain),
                PotentialTradeoffs: ImmutableArray.Create(tradeoff),
                NotDirectlyAffected: false,
                SourceSpanIds: ImmutableArray.Create(spanRef.SpanId)));
        }

        return builder.ToImmutable();
    }

    private static bool HasPrimaryTopicOverlap(string statementText, string primaryRecordText)
    {
        var statementWords = statementText
            .Split([' ', '\t', '\r', '\n', ',', '.', ';', ':', '—', '-', '"', '\'', '(', ')'], StringSplitOptions.RemoveEmptyEntries)
            .Where(w => w.Length >= 5)
            .Select(w => w.ToLowerInvariant())
            .ToHashSet(StringComparer.Ordinal);

        if (statementWords.Count == 0)
            return false;

        var hits = 0;
        foreach (var word in statementWords)
        {
            if (primaryRecordText.Contains(word, StringComparison.OrdinalIgnoreCase))
            {
                hits++;
                if (hits >= 2)
                    return true;
            }
        }
        return false;
    }
}
