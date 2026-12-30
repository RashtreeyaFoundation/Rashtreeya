// SPDX-License-Identifier: MIT
// Copyright 2026 Rashtreeya / Innvt contributors.

using System.Collections.Immutable;
using System.Reflection;
using System.Text.Json;
using Rashtreeya.Core.Domain;

namespace Rashtreeya.Core.Services;

/// <summary>
/// Loads declarative Country Civic Packs (<c>rashtreeya.country-pack.v1</c>) from embedded resources
/// or external JSON files so core domain logic stays 100% country-agnostic while India Pack v1
/// ships ready with all 22 Eighth Schedule Indian languages + English.
/// </summary>
public sealed class CountryCivicPackRegistry
{
    public const string ExpectedSchema = "rashtreeya.country-pack.v1";
    public const string IndiaPackId = "in-union-states-v1";
    public const string GlobalTemplatePackId = "global-parliamentary-template-v1";

    private readonly Dictionary<string, CountryCivicPack> _packs = new(StringComparer.OrdinalIgnoreCase);

    public CountryCivicPackRegistry()
    {
        LoadEmbeddedPacks();
    }

    public IReadOnlyCollection<CountryCivicPack> AllPacks => _packs.Values;

    public CountryCivicPack GetPack(string packId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(packId);
        if (_packs.TryGetValue(packId.Trim(), out var pack))
            return pack;
        throw new KeyNotFoundException($"Country Civic Pack '{packId}' is not registered.");
    }

    public CountryCivicPack GetIndiaPack() => GetPack(IndiaPackId);

    public CountryCivicPack GetGlobalTemplatePack() => GetPack(GlobalTemplatePackId);

    public CountryCivicPack RegisterFromJson(string json)
    {
        var pack = ParsePackJson(json);
        _packs[pack.PackId] = pack;
        return pack;
    }

    public static CountryCivicPack ParsePackJson(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        var schema = RequireString(root, "schema");
        if (!string.Equals(schema, ExpectedSchema, StringComparison.Ordinal))
            throw new InvalidDataException($"Unsupported Country Civic Pack schema '{schema}'. Expected '{ExpectedSchema}'.");

        var packId = RequireString(root, "packId");
        var countryCode = RequireString(root, "countryCode");
        var displayName = RequireString(root, "displayName");
        var description = RequireString(root, "description");
        var currencySymbol = RequireString(root, "currencySymbol");
        var largeUnits = ReadStringArray(root, "largeNumberUnits");
        var jurisdictions = ReadStringArray(root, "jurisdictionLabels");
        var stages = ReadStringArray(root, "legislativeStages");

        var langs = ImmutableArray.CreateBuilder<CivicLanguageDescriptor>();
        if (root.TryGetProperty("languages", out var langArr) && langArr.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in langArr.EnumerateArray())
            {
                var trackStr = item.TryGetProperty("track", out var tEl) ? tEl.GetString() : "global";
                var track = string.Equals(trackStr, "indic", StringComparison.OrdinalIgnoreCase)
                    ? RashtreeyaLanguageTrack.Indic
                    : RashtreeyaLanguageTrack.Global;
                langs.Add(new CivicLanguageDescriptor(
                    Code: RequireString(item, "code"),
                    EnglishName: RequireString(item, "englishName"),
                    NativeName: RequireString(item, "nativeName"),
                    IsRtl: item.TryGetProperty("isRtl", out var rtlEl) && rtlEl.GetBoolean(),
                    Track: track));
            }
        }

        if (langs.Count == 0)
            throw new InvalidDataException($"Country Civic Pack '{packId}' must declare at least one language.");

        var sectors = ImmutableArray.CreateBuilder<CivicImpactSectorDefinition>();
        if (root.TryGetProperty("impactSectors", out var secArr) && secArr.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in secArr.EnumerateArray())
            {
                sectors.Add(new CivicImpactSectorDefinition(
                    Id: RequireString(item, "id"),
                    Label: RequireString(item, "label")));
            }
        }

        if (sectors.Count < 4)
            throw new InvalidDataException($"Country Civic Pack '{packId}' must declare at least 4 impact sectors.");

        if (!root.TryGetProperty("primarySourceAllowlist", out var allowEl) || allowEl.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException($"Country Civic Pack '{packId}' must declare primarySourceAllowlist.");

        var allowlist = new CountryPrimarySourceAllowlist(
            Tier1Statutory: ReadStringArray(allowEl, "tier1Statutory"),
            Tier1Fiscal: ReadStringArray(allowEl, "tier1Fiscal"),
            Tier1Judicial: ReadStringArray(allowEl, "tier1Judicial"),
            Tier1Executive: ReadStringArray(allowEl, "tier1Executive"),
            Tier2NonPartisanResearch: ReadStringArray(allowEl, "tier2NonPartisanResearch"));

        return new CountryCivicPack(
            Schema: schema,
            PackId: packId,
            CountryCode: countryCode,
            DisplayName: displayName,
            Description: description,
            CurrencySymbol: currencySymbol,
            LargeNumberUnits: largeUnits,
            Languages: langs.ToImmutable(),
            JurisdictionLabels: jurisdictions,
            LegislativeStages: stages,
            ImpactSectors: sectors.ToImmutable(),
            PrimarySourceAllowlist: allowlist);
    }

    private void LoadEmbeddedPacks()
    {
        var assembly = Assembly.GetExecutingAssembly();
        foreach (var resourceName in assembly.GetManifestResourceNames())
        {
            if (!resourceName.StartsWith("Rashtreeya.Core.Packs.", StringComparison.Ordinal) ||
                !resourceName.EndsWith(".json", StringComparison.Ordinal))
            {
                continue;
            }

            using var stream = assembly.GetManifestResourceStream(resourceName);
            if (stream is null)
                continue;

            using var reader = new StreamReader(stream);
            var json = reader.ReadToEnd();
            var pack = ParsePackJson(json);
            _packs[pack.PackId] = pack;
        }
    }

    private static string RequireString(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out var el) || el.ValueKind != JsonValueKind.String)
            throw new InvalidDataException($"Missing required string property '{name}'.");
        var value = el.GetString();
        if (string.IsNullOrWhiteSpace(value))
            throw new InvalidDataException($"Property '{name}' must not be empty.");
        return value;
    }

    private static ImmutableArray<string> ReadStringArray(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out var el) || el.ValueKind != JsonValueKind.Array)
            return ImmutableArray<string>.Empty;

        var builder = ImmutableArray.CreateBuilder<string>();
        foreach (var item in el.EnumerateArray())
        {
            var s = item.GetString();
            if (!string.IsNullOrWhiteSpace(s))
                builder.Add(s.Trim());
        }
        return builder.ToImmutable();
    }
}
