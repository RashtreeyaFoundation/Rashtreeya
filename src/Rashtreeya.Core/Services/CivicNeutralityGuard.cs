// SPDX-License-Identifier: MIT
// Copyright 2026 Rashtreeya / Innvt contributors.

using System.Collections.Immutable;
using System.Text.RegularExpressions;
using Rashtreeya.Core.Domain;

namespace Rashtreeya.Core.Services;

public sealed record CivicNeutralityAuditResult(
    bool Passed,
    ImmutableArray<string> Violations);

/// <summary>
/// Deterministic automated editorial-integrity guard enforcing Rashtreeya's Non-Partisan Charter:
/// - Zero party/candidate voting directives or endorsements;
/// - Zero fabricated partisan bias scores or politician rankings;
/// - Zero unattributed mind-reading certainty assertions;
/// - Mandatory source-span attribution;
/// - Balanced steel-manned proponents and critics slots on every contested statement or policy.
/// </summary>
public static partial class CivicNeutralityGuard
{
    private static readonly string[] ProhibitedEditorialPatterns =
    [
        "vote for ",
        "must vote against",
        "defeat party",
        "endorse this party",
        "endorse candidate",
        "bias score:",
        "partisan rating:",
        "honesty rating:",
        "trust index:",
        "politician rank #",
        "their true secret motive is",
        "purely to deceive voters",
        "anti-national agenda",
        "corrupt regime",
        "undisputed masterstroke",
    ];

    [GeneratedRegex(@"\b(left|right|pro|anti)\s*[-–]?\s*bias\s*[:=]?\s*\d{1,3}\s*%", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex FabricatedBiasPercentRegex();

    public static CivicNeutralityAuditResult ValidateStatementAnalysis(CivicStatementAnalysisV1 analysis)
    {
        ArgumentNullException.ThrowIfNull(analysis);
        var violations = ImmutableArray.CreateBuilder<string>();

        if (string.IsNullOrWhiteSpace(analysis.VerbatimQuote))
            violations.Add("Statement analysis must include a verbatim quote.");

        if (string.IsNullOrWhiteSpace(analysis.ForumOrOrigin))
            violations.Add("Statement analysis must declare quote origin/forum provenance.");

        if (analysis.ExtractedClaims.IsDefaultOrEmpty)
            violations.Add("Statement analysis must extract at least one checkable claim or value priority.");

        if (!analysis.IsUncontestedProceduralFact)
        {
            if (analysis.ProponentsRationale.IsDefaultOrEmpty || analysis.ProponentsRationale.Length < 2)
                violations.Add("Contested statement analysis must include at least 2 steel-manned proponent arguments.");

            if (analysis.CriticsAndAffectedCounterArguments.IsDefaultOrEmpty || analysis.CriticsAndAffectedCounterArguments.Length < 2)
                violations.Add("Contested statement analysis must include at least 2 steel-manned critic/affected-group counter-arguments.");

            if (analysis.ContextHypotheses.IsDefaultOrEmpty || analysis.ContextHypotheses.Length < 2)
                violations.Add("Contested statement analysis must present at least 2 transparent analytical context lenses.");
        }

        foreach (var hyp in analysis.ContextHypotheses)
        {
            if (!hyp.ExplicitlyMarkedAsHypothesis)
                violations.Add($"Context lens '{hyp.LensTitle}' must be explicitly flagged as a hypothesis, not proven motive.");
            ScanText(hyp.HypothesisText, $"ContextHypothesis:{hyp.LensTitle}", violations);
        }

        foreach (var claim in analysis.ExtractedClaims)
        {
            if (claim.VerificationStatus == CivicVerificationStatus.VerifiedPrimaryRecord &&
                string.IsNullOrWhiteSpace(claim.PrimarySourceCitation))
            {
                violations.Add($"Verified claim '{claim.ClaimId}' must carry an explicit primary source citation.");
            }
            if (claim.ClaimKind == CivicClaimKind.ValueOrPolicyPriority &&
                claim.VerificationStatus == CivicVerificationStatus.ContradictsPrimaryRecord)
            {
                violations.Add($"Value priority '{claim.ClaimId}' cannot be marked factually false/contradicted.");
            }
            ScanText(claim.PrimaryBaselineNote, $"Claim:{claim.ClaimId}", violations);
        }

        foreach (var p in analysis.ProponentsRationale)
            ScanText(p, "ProponentsRationale", violations);
        foreach (var c in analysis.CriticsAndAffectedCounterArguments)
            ScanText(c, "CriticsCounterArguments", violations);

        return new CivicNeutralityAuditResult(violations.Count == 0, violations.ToImmutable());
    }

    public static CivicNeutralityAuditResult ValidatePolicyDeconstruction(PolicyDeconstructionV1 policy)
    {
        ArgumentNullException.ThrowIfNull(policy);
        var violations = ImmutableArray.CreateBuilder<string>();

        if (policy.SourceSpans.IsDefaultOrEmpty)
            violations.Add("Policy deconstruction must anchor to at least one primary SourceSpan.");

        var knownSpans = policy.SourceSpans.Select(s => s.SpanId).ToHashSet(StringComparer.Ordinal);

        if (policy.ImpactMatrix.IsDefaultOrEmpty || policy.ImpactMatrix.Length < 6)
            violations.Add("Policy deconstruction must populate the 6-sector Impact Matrix.");

        foreach (var cell in policy.ImpactMatrix)
        {
            if (!cell.NotDirectlyAffected)
            {
                if (cell.PotentialGains.IsDefaultOrEmpty || cell.PotentialTradeoffs.IsDefaultOrEmpty)
                    violations.Add($"Impact sector '{cell.SectorLabel}' must include both potential gains and potential trade-offs (or mark NotDirectlyAffected).");
                if (cell.SourceSpanIds.IsDefaultOrEmpty || cell.SourceSpanIds.Any(id => !knownSpans.Contains(id)))
                    violations.Add($"Impact sector '{cell.SectorLabel}' has missing or dangling SourceSpan attribution.");
            }

            foreach (var g in cell.PotentialGains) ScanText(g, $"ImpactGain:{cell.SectorId}", violations);
            foreach (var t in cell.PotentialTradeoffs) ScanText(t, $"ImpactTradeoff:{cell.SectorId}", violations);
        }

        if (policy.SponsorsStatedRationale.IsDefaultOrEmpty)
            violations.Add("Policy deconstruction must state sponsors' rationale from Objects & Reasons.");
        if (policy.CriticsAndAffectedConcerns.IsDefaultOrEmpty)
            violations.Add("Policy deconstruction must state critics' and affected groups' concerns.");

        ScanText(policy.CitizenHeadline, "CitizenHeadline", violations);
        foreach (var tk in policy.CitizenKeyTakeaways) ScanText(tk, "CitizenKeyTakeaway", violations);
        foreach (var s in policy.SponsorsStatedRationale) ScanText(s, "SponsorsRationale", violations);
        foreach (var c in policy.CriticsAndAffectedConcerns) ScanText(c, "CriticsConcerns", violations);

        return new CivicNeutralityAuditResult(violations.Count == 0, violations.ToImmutable());
    }

    public static CivicNeutralityAuditResult AuditFreeText(string text, string fieldName = "Output")
    {
        var violations = ImmutableArray.CreateBuilder<string>();
        ScanText(text ?? string.Empty, fieldName, violations);
        return new CivicNeutralityAuditResult(violations.Count == 0, violations.ToImmutable());
    }

    private static void ScanText(string text, string context, ImmutableArray<string>.Builder violations)
    {
        if (string.IsNullOrWhiteSpace(text))
            return;

        var lower = text.ToLowerInvariant();
        foreach (var banned in ProhibitedEditorialPatterns)
        {
            if (lower.Contains(banned, StringComparison.Ordinal))
                violations.Add($"Neutrality violation in {context}: prohibited partisan/mind-reading phrase '{banned.Trim()}'.");
        }

        if (FabricatedBiasPercentRegex().IsMatch(text))
            violations.Add($"Neutrality violation in {context}: fabricated numeric partisan bias percentage is prohibited.");
    }
}
