// SPDX-License-Identifier: MIT
// Copyright 2026 Rashtreeya / Innvt contributors.

using System.Text.RegularExpressions;

namespace Rashtreeya.Core.Services;

/// <summary>
/// Validated read-only <c>rashtreeya://concept/&lt;slug&gt;</c> deep-link request.
/// Strictly carries zero mutable payload or external game state.
/// </summary>
public sealed record CivicConceptDeepLinkRequest(
    string RawUri,
    string Slug,
    string? NormalizedLanguageCode,
    string? ReferrerTag,
    string Schema);

/// <summary>
/// Read-only resolution pairing a validated deep-link request with its verified constitutional reference.
/// </summary>
public sealed record CivicConceptDeepLinkResolution(
    CivicConceptDeepLinkRequest Request,
    CivicConceptReference Concept);

/// <summary>
/// Fail-closed one-way epistemic firewall for <c>rashtreeya://concept/&lt;slug&gt;</c> deep-links
/// (aligned 1:1 with <c>Innvt.CivicConcepts.v1</c> / <c>MOS-P4-03</c>).
///
/// Security &amp; Epistemic Separation Guarantees:
/// - ONLY accepts <c>rashtreeya://concept/&lt;slug&gt;</c> with a single lowercase kebab-case slug.
/// - ONLY permits read-only query keys: <c>lang</c>, <c>ref</c>, <c>schema</c>.
/// - Fail-closed rejection of any write, vault, ingest, MemKernel, fictional state, or path-traversal URI.
/// - Zero writes to Rashtreeya's SQLCipher vault or MemKernel (<c>[U]</c>/<c>[T]</c>/<c>[A]</c>).
/// </summary>
public static partial class RashtreeyaDeepLinkRouter
{
    public const string Scheme = "rashtreeya";
    public const string ConceptHost = "concept";
    public const int MaxUriLength = 1024;
    public const int MaxSlugLength = 96;

    private static readonly HashSet<string> AllowedQueryKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "lang",
        "ref",
        "schema",
    };

    private static readonly HashSet<string> AllowedReferrers = new(StringComparer.OrdinalIgnoreCase)
    {
        "ministersofstate",
        "innvt",
        "rashtreeya",
        "codex",
    };

    [GeneratedRegex("^[a-z0-9]+(?:-[a-z0-9]+)*$", RegexOptions.CultureInvariant)]
    private static partial Regex ValidSlugRegex();

    [GeneratedRegex("^[a-zA-Z]{2,3}(?:-[a-zA-Z0-9]{2,8})*$", RegexOptions.CultureInvariant)]
    private static partial Regex ValidLanguageTagRegex();

    public static bool TryParse(
        string? rawUri,
        out CivicConceptDeepLinkRequest? request,
        out string? refusalReason)
    {
        request = null;
        refusalReason = null;

        if (string.IsNullOrWhiteSpace(rawUri))
        {
            refusalReason = "epistemic_firewall_blocked: Deep-link URI is empty.";
            return false;
        }

        var trimmed = rawUri.Trim();
        if (trimmed.Length > MaxUriLength)
        {
            refusalReason = $"epistemic_firewall_blocked: Deep-link URI exceeds {MaxUriLength} characters.";
            return false;
        }

        for (var i = 0; i < trimmed.Length; i++)
        {
            if (char.IsControl(trimmed[i]))
            {
                refusalReason = "epistemic_firewall_blocked: Deep-link URI contains control characters.";
                return false;
            }
        }

        if (trimmed.Contains("..", StringComparison.Ordinal) ||
            trimmed.Contains("%2e", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Contains("%2f", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Contains('\\', StringComparison.Ordinal))
        {
            refusalReason = "epistemic_firewall_blocked: Path traversal or encoded separator sequences are forbidden.";
            return false;
        }

        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri))
        {
            refusalReason = "epistemic_firewall_blocked: Malformed deep-link URI.";
            return false;
        }

        if (!string.Equals(uri.Scheme, Scheme, StringComparison.OrdinalIgnoreCase))
        {
            refusalReason = $"epistemic_firewall_blocked: Disallowed URI scheme '{uri.Scheme}' (only '{Scheme}://' allowed).";
            return false;
        }

        if (!string.IsNullOrEmpty(uri.UserInfo) || uri.Port != -1)
        {
            refusalReason = "epistemic_firewall_blocked: Deep-link URI must not carry userinfo or port.";
            return false;
        }

        if (!string.Equals(uri.Host, ConceptHost, StringComparison.OrdinalIgnoreCase))
        {
            refusalReason = $"epistemic_firewall_blocked: Disallowed deep-link route '{uri.Host}' (only read-only 'rashtreeya://concept/<slug>' permitted).";
            return false;
        }

        if (!string.IsNullOrEmpty(uri.Fragment))
        {
            refusalReason = "epistemic_firewall_blocked: URI fragments are not allowed on concept deep-links.";
            return false;
        }

        var rawPath = uri.AbsolutePath.Trim('/');
        if (string.IsNullOrWhiteSpace(rawPath) ||
            rawPath.Contains('/', StringComparison.Ordinal) ||
            rawPath.Contains("..", StringComparison.Ordinal) ||
            rawPath.Length > MaxSlugLength ||
            !ValidSlugRegex().IsMatch(rawPath))
        {
            refusalReason = $"epistemic_firewall_blocked: Invalid concept slug '{rawPath}' (must be single lowercase kebab-case slug).";
            return false;
        }

        string? normalizedLang = null;
        string? referrerTag = null;
        string schema = CivicConceptCodexRegistry.CanonicalSchema;

        if (!string.IsNullOrEmpty(uri.Query))
        {
            var querySpan = uri.Query.TrimStart('?');
            if (!string.IsNullOrWhiteSpace(querySpan))
            {
                var pairs = querySpan.Split('&', StringSplitOptions.RemoveEmptyEntries);
                if (pairs.Length > 6)
                {
                    refusalReason = "epistemic_firewall_blocked: Too many query parameters.";
                    return false;
                }

                foreach (var pair in pairs)
                {
                    var eq = pair.IndexOf('=', StringComparison.Ordinal);
                    var key = Uri.UnescapeDataString(eq >= 0 ? pair[..eq] : pair).Trim();
                    var val = eq >= 0 ? Uri.UnescapeDataString(pair[(eq + 1)..]).Trim() : string.Empty;

                    if (!AllowedQueryKeys.Contains(key))
                    {
                        refusalReason = $"epistemic_firewall_blocked: Disallowed query parameter '{key}' (only read-only lang, ref, schema allowed).";
                        return false;
                    }

                    if (string.Equals(key, "lang", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!ValidLanguageTagRegex().IsMatch(val))
                        {
                            refusalReason = $"epistemic_firewall_blocked: Invalid BCP-47 lang parameter '{val}'.";
                            return false;
                        }
                        normalizedLang = NormalizeLanguageCode(val);
                    }
                    else if (string.Equals(key, "schema", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!string.Equals(val, CivicConceptCodexRegistry.CanonicalSchema, StringComparison.Ordinal))
                        {
                            refusalReason = $"epistemic_firewall_blocked: Unsupported deep-link schema '{val}' (expected '{CivicConceptCodexRegistry.CanonicalSchema}').";
                            return false;
                        }
                        schema = val;
                    }
                    else if (string.Equals(key, "ref", StringComparison.OrdinalIgnoreCase))
                    {
                        if (string.IsNullOrWhiteSpace(val) || !AllowedReferrers.Contains(val))
                        {
                            refusalReason = $"epistemic_firewall_blocked: Unrecognized referrer tag '{val}'.";
                            return false;
                        }
                        referrerTag = val.ToLowerInvariant();
                    }
                }
            }
        }

        request = new CivicConceptDeepLinkRequest(
            RawUri: trimmed,
            Slug: rawPath,
            NormalizedLanguageCode: normalizedLang,
            ReferrerTag: referrerTag,
            Schema: schema);
        return true;
    }

    public static bool TryResolve(
        string? rawUri,
        CivicConceptCodexRegistry registry,
        out CivicConceptDeepLinkResolution? resolution,
        out string? refusalReason)
    {
        ArgumentNullException.ThrowIfNull(registry);
        resolution = null;

        if (!TryParse(rawUri, out var request, out refusalReason) || request is null)
            return false;

        if (!registry.TryGetBySlug(request.Slug, out var concept) || concept is null)
        {
            refusalReason = $"concept_not_found: Constitutional concept '{request.Slug}' is not registered in {CivicConceptCodexRegistry.CanonicalSchema}.";
            return false;
        }

        resolution = new CivicConceptDeepLinkResolution(request, concept);
        refusalReason = null;
        return true;
    }

    public static string NormalizeLanguageCode(string rawLang)
    {
        var lower = rawLang.Trim().ToLowerInvariant();
        return lower switch
        {
            "en" => "en-IN",
            "hi" => "hi-IN",
            "ml" => "ml-IN",
            "ur" => "ur-IN",
            "ta" => "ta-IN",
            "te" => "te-IN",
            "kn" => "kn-IN",
            "bn" => "bn-IN",
            "mr" => "mr-IN",
            "gu" => "gu-IN",
            "pa" => "pa-IN",
            "or" => "or-IN",
            "as" => "as-IN",
            "ks" => "ks-IN",
            "sd" => "sd-IN",
            _ => rawLang.Trim(),
        };
    }
}
