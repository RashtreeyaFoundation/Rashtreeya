// SPDX-License-Identifier: MIT
// Copyright 2026 Rashtreeya / Innvt contributors.

using System.Collections.Immutable;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Rashtreeya.Core.Domain;

namespace Rashtreeya.Core.Services;

public sealed record PiiRedactionPreview(
    string SanitizedQuery,
    ImmutableArray<string> RedactedCategories);

/// <summary>
/// Fail-closed Opt-In Primary-Source Research &amp; Provenance Grounding service (P0.04.4):
/// - Strictly OFF by default (zero outbound calls in offline/air-gap mode);
/// - Enforces explicit two-step user consent + System-1 PII redaction preview;
/// - Enforces HTTPS-only + SSRF/loopback/RFC1918/metadata-IP blocking;
/// - Restricts queries to verified official &amp; non-partisan allowlisted domains from the active Country Civic Pack.
/// </summary>
public sealed partial class OptInPrimarySourceGroundingService
{
    private readonly CountryCivicPackRegistry _packRegistry;
    private readonly HttpClient? _httpClient;

    public OptInPrimarySourceGroundingService(
        CountryCivicPackRegistry? packRegistry = null,
        HttpClient? httpClient = null)
    {
        _packRegistry = packRegistry ?? new CountryCivicPackRegistry();
        _httpClient = httpClient;
    }

    [GeneratedRegex(@"[a-zA-Z0-9._%+\-]+@[a-zA-Z0-9.\-]+\.[a-zA-Z]{2,}", RegexOptions.CultureInvariant)]
    private static partial Regex EmailRegex();

    [GeneratedRegex(@"(?:\+91[\-\s]?)?[6-9]\d{9}\b", RegexOptions.CultureInvariant)]
    private static partial Regex IndianPhoneRegex();

    [GeneratedRegex(@"\b\d{4}[\s\-]?\d{4}[\s\-]?\d{4}\b", RegexOptions.CultureInvariant)]
    private static partial Regex AadhaarLikeRegex();

    [GeneratedRegex(@"\b[A-Z]{5}\d{4}[A-Z]\b", RegexOptions.CultureInvariant)]
    private static partial Regex PanLikeRegex();

    public PiiRedactionPreview PreviewRedactedQuery(string rawQuery)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rawQuery);
        var sanitized = rawQuery.Trim();
        var redacted = ImmutableArray.CreateBuilder<string>();

        if (EmailRegex().IsMatch(sanitized))
        {
            sanitized = EmailRegex().Replace(sanitized, "[REDACTED_EMAIL]");
            redacted.Add("email");
        }
        if (AadhaarLikeRegex().IsMatch(sanitized))
        {
            sanitized = AadhaarLikeRegex().Replace(sanitized, "[REDACTED_ID]");
            redacted.Add("national_id");
        }
        if (IndianPhoneRegex().IsMatch(sanitized))
        {
            sanitized = IndianPhoneRegex().Replace(sanitized, "[REDACTED_PHONE]");
            redacted.Add("phone");
        }
        if (PanLikeRegex().IsMatch(sanitized))
        {
            sanitized = PanLikeRegex().Replace(sanitized, "[REDACTED_TAX_ID]");
            redacted.Add("tax_id");
        }

        return new PiiRedactionPreview(sanitized, redacted.ToImmutable());
    }

    public bool IsAllowlistedOfficialUrl(Uri uri, string countryPackId, out string provenanceTier, out CivicTrustRing trustRing)
    {
        provenanceTier = "Rejected";
        trustRing = CivicTrustRing.CommentaryOrDraft;

        if (!IsSafePublicHttpsUri(uri))
            return false;

        var host = uri.Host.ToLowerInvariant();
        var allow = _packRegistry.GetPack(countryPackId).PrimarySourceAllowlist;

        if (MatchesDomainList(host, allow.Tier1Statutory))
        {
            provenanceTier = "T1_Statutory";
            trustRing = CivicTrustRing.PrimaryOfficialRecord;
            return true;
        }
        if (MatchesDomainList(host, allow.Tier1Fiscal))
        {
            provenanceTier = "T1_Fiscal";
            trustRing = CivicTrustRing.PrimaryOfficialRecord;
            return true;
        }
        if (MatchesDomainList(host, allow.Tier1Judicial))
        {
            provenanceTier = "T1_Judicial";
            trustRing = CivicTrustRing.PrimaryOfficialRecord;
            return true;
        }
        if (MatchesDomainList(host, allow.Tier1Executive))
        {
            provenanceTier = "T1_ExecutiveRelease";
            trustRing = CivicTrustRing.PrimaryOfficialRecord;
            return true;
        }
        if (MatchesDomainList(host, allow.Tier2NonPartisanResearch))
        {
            provenanceTier = "T2_NonPartisanResearch";
            trustRing = CivicTrustRing.PrimaryOfficialRecord;
            return true;
        }

        return false;
    }

    public static bool IsSafePublicHttpsUri(Uri? uri)
    {
        if (uri is null || !uri.IsAbsoluteUri)
            return false;

        if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            return false;

        var host = uri.Host;
        if (string.IsNullOrWhiteSpace(host) ||
            string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase) ||
            host.EndsWith(".local", StringComparison.OrdinalIgnoreCase) ||
            host.EndsWith(".internal", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (IPAddress.TryParse(host, out var ip))
        {
            if (IsPrivateOrReservedIp(ip))
                return false;
            // Disallow bare public IP literals for official civic portals as well.
            return false;
        }

        return host.Contains('.', StringComparison.Ordinal);
    }

    public async Task<PrimarySourceGroundingResult> VerifyOfficialUrlAsync(
        string rawQuery,
        Uri candidateUrl,
        bool isOptInEnabled,
        bool isAirGapped,
        bool explicitUserConsentConfirmed,
        string countryPackId = CountryCivicPackRegistry.IndiaPackId,
        CancellationToken ct = default)
    {
        var preview = PreviewRedactedQuery(rawQuery);
        var pack = _packRegistry.GetPack(countryPackId);
        var domains = pack.PrimarySourceAllowlist.AllAllowlistedDomains().ToImmutableArray();

        if (isAirGapped || !isOptInEnabled || !explicitUserConsentConfirmed)
        {
            return new PrimarySourceGroundingResult(
                Executed: false,
                SanitizedQuery: preview.SanitizedQuery,
                PiiRedactionsApplied: preview.RedactedCategories,
                AllowlistedDomainsChecked: domains,
                VerifiedRecords: ImmutableArray<GroundedPrimaryRecord>.Empty,
                StatusMessage: "Blocked fail-closed: Opt-In Primary-Source Research is OFF or Air-Gap Lock is enabled. Zero network calls made.");
        }

        if (!IsAllowlistedOfficialUrl(candidateUrl, countryPackId, out var tier, out var trustRing))
        {
            return new PrimarySourceGroundingResult(
                Executed: false,
                SanitizedQuery: preview.SanitizedQuery,
                PiiRedactionsApplied: preview.RedactedCategories,
                AllowlistedDomainsChecked: domains,
                VerifiedRecords: ImmutableArray<GroundedPrimaryRecord>.Empty,
                StatusMessage: $"Blocked by HTTPS/SSRF/Allowlist guard: '{candidateUrl}' is not an allowlisted official primary-source domain for pack '{countryPackId}'.");
        }

        if (_httpClient is null)
        {
            return new PrimarySourceGroundingResult(
                Executed: false,
                SanitizedQuery: preview.SanitizedQuery,
                PiiRedactionsApplied: preview.RedactedCategories,
                AllowlistedDomainsChecked: domains,
                VerifiedRecords: ImmutableArray<GroundedPrimaryRecord>.Empty,
                StatusMessage: "No HTTP transport configured (offline sandbox). Query sanitized and domain validated cleanly.");
        }

        using var req = new HttpRequestMessage(HttpMethod.Get, candidateUrl);
        using var resp = await _httpClient.SendAsync(req, ct).ConfigureAwait(false);
        resp.EnsureSuccessStatusCode();

        var body = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        var excerpt = body.Length > 1200 ? body[..1200] : body;
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(excerpt))).ToLowerInvariant();

        var record = new GroundedPrimaryRecord(
            RecordId: $"ground:{hash[..12]}",
            Url: candidateUrl.AbsoluteUri,
            Domain: candidateUrl.Host.ToLowerInvariant(),
            ProvenanceTier: tier,
            AssignedTrustRing: trustRing,
            DocumentDateIso: DateTimeOffset.UtcNow.ToString("yyyy-MM-dd"),
            RetrievedAtUtc: DateTimeOffset.UtcNow,
            ExcerptSha256Hex: hash,
            VerbatimExcerpt: excerpt.Trim());

        return new PrimarySourceGroundingResult(
            Executed: true,
            SanitizedQuery: preview.SanitizedQuery,
            PiiRedactionsApplied: preview.RedactedCategories,
            AllowlistedDomainsChecked: domains,
            VerifiedRecords: ImmutableArray.Create(record),
            StatusMessage: $"Verified {tier} primary record fetched from {record.Domain} (SHA-256: {hash[..12]}).");
    }

    private static bool MatchesDomainList(string host, ImmutableArray<string> allowlist)
    {
        for (var i = 0; i < allowlist.Length; i++)
        {
            var domain = allowlist[i].ToLowerInvariant();
            if (string.Equals(host, domain, StringComparison.Ordinal) ||
                host.EndsWith("." + domain, StringComparison.Ordinal))
            {
                return true;
            }
        }
        return false;
    }

    private static bool IsPrivateOrReservedIp(IPAddress ip)
    {
        if (IPAddress.IsLoopback(ip))
            return true;
        if (ip.AddressFamily == AddressFamily.InterNetworkV6)
            return ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal || ip.IsIPv6UniqueLocal;

        var b = ip.GetAddressBytes();
        return b[0] == 10 ||
               b[0] == 127 ||
               (b[0] == 172 && b[1] is >= 16 and <= 31) ||
               (b[0] == 192 && b[1] == 168) ||
               (b[0] == 169 && b[1] == 254) ||
               b[0] == 0;
    }
}
