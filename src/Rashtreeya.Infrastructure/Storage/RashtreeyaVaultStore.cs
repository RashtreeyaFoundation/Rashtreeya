// SPDX-License-Identifier: MIT
// Copyright 2026 Rashtreeya / Innvt contributors.

using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Rashtreeya.Core.Contracts;
using Rashtreeya.Core.Domain;

namespace Rashtreeya.Infrastructure.Storage;

/// <summary>
/// Local-first AES-256 SQLCipher encrypted Civic Vault persisting policy deconstructions,
/// 6-part statement analyses, Unicode/Indic FTS5 full-text search index, and accessibility preferences.
/// </summary>
public sealed class RashtreeyaVaultStore : IRashtreeyaVaultStore
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly string _databasePath;
    private readonly string _hexKey;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private bool _schemaReady;

    public RashtreeyaVaultStore(string databasePath, string passphrase)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(passphrase);

        _databasePath = Path.GetFullPath(databasePath);
        var keyBytes = SHA256.HashData(Encoding.UTF8.GetBytes($"rashtreeya-civic-vault-v1:{passphrase}"));
        _hexKey = Convert.ToHexString(keyBytes);
    }

    public string DatabasePath => _databasePath;

    public async Task InitializeAsync(CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            RashtreeyaSqlCipherRuntime.EnsureInitialized();
            var dir = Path.GetDirectoryName(_databasePath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            await using var conn = await OpenEncryptedConnectionAsync(ct).ConfigureAwait(false);
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                CREATE TABLE IF NOT EXISTS civic_policies (
                    document_id TEXT PRIMARY KEY NOT NULL,
                    title TEXT NOT NULL,
                    language_code TEXT NOT NULL,
                    country_pack_id TEXT NOT NULL,
                    updated_at_utc TEXT NOT NULL,
                    payload_json TEXT NOT NULL
                );

                CREATE TABLE IF NOT EXISTS civic_statements (
                    analysis_id TEXT PRIMARY KEY NOT NULL,
                    speaker TEXT NOT NULL,
                    language_code TEXT NOT NULL,
                    quote_ring INTEGER NOT NULL,
                    updated_at_utc TEXT NOT NULL,
                    payload_json TEXT NOT NULL
                );

                CREATE TABLE IF NOT EXISTS civic_brief_index (
                    brief_id TEXT PRIMARY KEY NOT NULL,
                    title TEXT NOT NULL,
                    kind_badge TEXT NOT NULL,
                    source_citation TEXT NOT NULL,
                    meta_line TEXT NOT NULL,
                    trust_ring INTEGER NOT NULL,
                    language_code TEXT NOT NULL,
                    updated_at_utc TEXT NOT NULL
                );

                CREATE VIRTUAL TABLE IF NOT EXISTS civic_briefs_fts USING fts5(
                    brief_id UNINDEXED,
                    title,
                    kind_badge,
                    body_text
                );

                CREATE TABLE IF NOT EXISTS civic_settings (
                    setting_key TEXT PRIMARY KEY NOT NULL,
                    payload_json TEXT NOT NULL
                );
                """;
            await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
            _schemaReady = true;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task UpsertPolicyAsync(PolicyDeconstructionV1 policy, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(policy);
        await EnsureReadyAsync(ct).ConfigureAwait(false);

        var json = JsonSerializer.Serialize(policy, JsonOptions);
        var citation = policy.SourceSpans.FirstOrDefault()?.SourceAttribution ?? "Local Primary Document";
        var meta = $"{policy.ImpactMatrix.Length} sectors mapped · {policy.DelegatedRuleAlerts.Length} rule alerts · {policy.LanguageCode}";
        var ftsBody = $"{policy.CitizenHeadline} {string.Join(' ', policy.CitizenKeyTakeaways)} {string.Join(' ', policy.ExactNumericFacts)}";

        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await using var conn = await OpenEncryptedConnectionAsync(ct).ConfigureAwait(false);
            await using var tx = (SqliteTransaction)await conn.BeginTransactionAsync(ct).ConfigureAwait(false);

            await using (var cmd = conn.CreateCommand())
            {
                cmd.Transaction = tx;
                cmd.CommandText = """
                    INSERT INTO civic_policies (document_id, title, language_code, country_pack_id, updated_at_utc, payload_json)
                    VALUES ($id, $title, $lang, $pack, $ts, $json)
                    ON CONFLICT(document_id) DO UPDATE SET
                        title = excluded.title,
                        language_code = excluded.language_code,
                        country_pack_id = excluded.country_pack_id,
                        updated_at_utc = excluded.updated_at_utc,
                        payload_json = excluded.payload_json;
                    """;
                cmd.Parameters.AddWithValue("$id", policy.DocumentId);
                cmd.Parameters.AddWithValue("$title", policy.Title);
                cmd.Parameters.AddWithValue("$lang", policy.LanguageCode);
                cmd.Parameters.AddWithValue("$pack", policy.CountryPackId);
                cmd.Parameters.AddWithValue("$ts", policy.GeneratedAtUtc.ToString("O"));
                cmd.Parameters.AddWithValue("$json", json);
                await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
            }

            await UpsertBriefIndexCoreAsync(
                conn, tx, policy.DocumentId, policy.Title, "BILL DECONSTRUCTOR", citation, meta,
                CivicTrustRing.PrimaryOfficialRecord, policy.LanguageCode, policy.GeneratedAtUtc, ftsBody, ct).ConfigureAwait(false);

            await tx.CommitAsync(ct).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task UpsertStatementAsync(CivicStatementAnalysisV1 statement, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(statement);
        await EnsureReadyAsync(ct).ConfigureAwait(false);

        var json = JsonSerializer.Serialize(statement, JsonOptions);
        var title = $"{statement.Speaker} · {statement.ForumOrOrigin}";
        var meta = $"Claims: {statement.ExtractedClaims.Length} · Proponents ({statement.ProponentsRationale.Length}) · Critics ({statement.CriticsAndAffectedCounterArguments.Length})";
        var ftsBody = $"{statement.VerbatimQuote} {string.Join(' ', statement.ProponentsRationale)} {string.Join(' ', statement.CriticsAndAffectedCounterArguments)}";

        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await using var conn = await OpenEncryptedConnectionAsync(ct).ConfigureAwait(false);
            await using var tx = (SqliteTransaction)await conn.BeginTransactionAsync(ct).ConfigureAwait(false);

            await using (var cmd = conn.CreateCommand())
            {
                cmd.Transaction = tx;
                cmd.CommandText = """
                    INSERT INTO civic_statements (analysis_id, speaker, language_code, quote_ring, updated_at_utc, payload_json)
                    VALUES ($id, $speaker, $lang, $ring, $ts, $json)
                    ON CONFLICT(analysis_id) DO UPDATE SET
                        speaker = excluded.speaker,
                        language_code = excluded.language_code,
                        quote_ring = excluded.quote_ring,
                        updated_at_utc = excluded.updated_at_utc,
                        payload_json = excluded.payload_json;
                    """;
                cmd.Parameters.AddWithValue("$id", statement.AnalysisId);
                cmd.Parameters.AddWithValue("$speaker", statement.Speaker);
                cmd.Parameters.AddWithValue("$lang", statement.LanguageCode);
                cmd.Parameters.AddWithValue("$ring", (int)statement.QuoteProvenanceRing);
                cmd.Parameters.AddWithValue("$ts", statement.GeneratedAtUtc.ToString("O"));
                cmd.Parameters.AddWithValue("$json", json);
                await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
            }

            await UpsertBriefIndexCoreAsync(
                conn, tx, statement.AnalysisId, title, "STATEMENT LENS", statement.ForumOrOrigin, meta,
                statement.QuoteProvenanceRing, statement.LanguageCode, statement.GeneratedAtUtc, ftsBody, ct).ConfigureAwait(false);

            await tx.CommitAsync(ct).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<ImmutableArray<CivicBriefSummary>> SearchBriefsAsync(string query, int limit = 25, CancellationToken ct = default)
    {
        await EnsureReadyAsync(ct).ConfigureAwait(false);
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await using var conn = await OpenEncryptedConnectionAsync(ct).ConfigureAwait(false);
            await using var cmd = conn.CreateCommand();

            if (string.IsNullOrWhiteSpace(query))
            {
                cmd.CommandText = """
                    SELECT brief_id, title, kind_badge, source_citation, meta_line, trust_ring, language_code, updated_at_utc
                    FROM civic_brief_index
                    ORDER BY updated_at_utc DESC
                    LIMIT $limit;
                    """;
                cmd.Parameters.AddWithValue("$limit", Math.Clamp(limit, 1, 100));
            }
            else
            {
                var terms = query
                    .Split([' ', '\t', '\r', '\n', '"', '\''], StringSplitOptions.RemoveEmptyEntries)
                    .Select(t => $"\"{t.Replace("\"", string.Empty, StringComparison.Ordinal)}\"*");
                var matchExpr = string.Join(" OR ", terms);
                cmd.CommandText = """
                    SELECT i.brief_id, i.title, i.kind_badge, i.source_citation, i.meta_line, i.trust_ring, i.language_code, i.updated_at_utc
                    FROM civic_briefs_fts f
                    JOIN civic_brief_index i ON i.brief_id = f.brief_id
                    WHERE civic_briefs_fts MATCH $q
                    ORDER BY bm25(civic_briefs_fts)
                    LIMIT $limit;
                    """;
                cmd.Parameters.AddWithValue("$q", matchExpr);
                cmd.Parameters.AddWithValue("$limit", Math.Clamp(limit, 1, 100));
            }

            var results = ImmutableArray.CreateBuilder<CivicBriefSummary>();
            await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
            while (await reader.ReadAsync(ct).ConfigureAwait(false))
            {
                results.Add(new CivicBriefSummary(
                    Id: reader.GetString(0),
                    Title: reader.GetString(1),
                    KindBadge: reader.GetString(2),
                    SourceCitation: reader.GetString(3),
                    MetaLine: reader.GetString(4),
                    TrustRing: (CivicTrustRing)reader.GetInt32(5),
                    LanguageCode: reader.GetString(6),
                    UpdatedAtUtc: DateTimeOffset.Parse(reader.GetString(7))));
            }
            return results.ToImmutable();
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<PolicyDeconstructionV1?> GetPolicyAsync(string documentId, CancellationToken ct = default)
    {
        await EnsureReadyAsync(ct).ConfigureAwait(false);
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await using var conn = await OpenEncryptedConnectionAsync(ct).ConfigureAwait(false);
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT payload_json FROM civic_policies WHERE document_id = $id;";
            cmd.Parameters.AddWithValue("$id", documentId);
            var json = await cmd.ExecuteScalarAsync(ct).ConfigureAwait(false) as string;
            return json is null ? null : JsonSerializer.Deserialize<PolicyDeconstructionV1>(json, JsonOptions);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<CivicStatementAnalysisV1?> GetStatementAsync(string analysisId, CancellationToken ct = default)
    {
        await EnsureReadyAsync(ct).ConfigureAwait(false);
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await using var conn = await OpenEncryptedConnectionAsync(ct).ConfigureAwait(false);
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT payload_json FROM civic_statements WHERE analysis_id = $id;";
            cmd.Parameters.AddWithValue("$id", analysisId);
            var json = await cmd.ExecuteScalarAsync(ct).ConfigureAwait(false) as string;
            return json is null ? null : JsonSerializer.Deserialize<CivicStatementAnalysisV1>(json, JsonOptions);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<ImmutableArray<PolicyDeconstructionV1>> ListAllPoliciesAsync(CancellationToken ct = default)
    {
        await EnsureReadyAsync(ct).ConfigureAwait(false);
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await using var conn = await OpenEncryptedConnectionAsync(ct).ConfigureAwait(false);
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT payload_json FROM civic_policies ORDER BY updated_at_utc DESC, document_id ASC;";
            var builder = ImmutableArray.CreateBuilder<PolicyDeconstructionV1>();
            await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
            while (await reader.ReadAsync(ct).ConfigureAwait(false))
            {
                var item = JsonSerializer.Deserialize<PolicyDeconstructionV1>(reader.GetString(0), JsonOptions);
                if (item is not null)
                    builder.Add(item);
            }
            return builder.ToImmutable();
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<ImmutableArray<CivicStatementAnalysisV1>> ListAllStatementsAsync(CancellationToken ct = default)
    {
        await EnsureReadyAsync(ct).ConfigureAwait(false);
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await using var conn = await OpenEncryptedConnectionAsync(ct).ConfigureAwait(false);
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT payload_json FROM civic_statements ORDER BY updated_at_utc DESC, analysis_id ASC;";
            var builder = ImmutableArray.CreateBuilder<CivicStatementAnalysisV1>();
            await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
            while (await reader.ReadAsync(ct).ConfigureAwait(false))
            {
                var item = JsonSerializer.Deserialize<CivicStatementAnalysisV1>(reader.GetString(0), JsonOptions);
                if (item is not null)
                    builder.Add(item);
            }
            return builder.ToImmutable();
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task SaveAccessibilityProfileAsync(CivicAccessibilityProfile profile, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(profile);
        await EnsureReadyAsync(ct).ConfigureAwait(false);
        var json = JsonSerializer.Serialize(profile, JsonOptions);

        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await using var conn = await OpenEncryptedConnectionAsync(ct).ConfigureAwait(false);
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                INSERT INTO civic_settings (setting_key, payload_json)
                VALUES ('accessibility_profile', $json)
                ON CONFLICT(setting_key) DO UPDATE SET payload_json = excluded.payload_json;
                """;
            cmd.Parameters.AddWithValue("$json", json);
            await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<CivicAccessibilityProfile?> LoadAccessibilityProfileAsync(CancellationToken ct = default)
    {
        await EnsureReadyAsync(ct).ConfigureAwait(false);
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await using var conn = await OpenEncryptedConnectionAsync(ct).ConfigureAwait(false);
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT payload_json FROM civic_settings WHERE setting_key = 'accessibility_profile';";
            var json = await cmd.ExecuteScalarAsync(ct).ConfigureAwait(false) as string;
            return json is null ? null : JsonSerializer.Deserialize<CivicAccessibilityProfile>(json, JsonOptions);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task EnsureReadyAsync(CancellationToken ct)
    {
        if (!_schemaReady)
            await InitializeAsync(ct).ConfigureAwait(false);
    }

    private async Task<SqliteConnection> OpenEncryptedConnectionAsync(CancellationToken ct)
    {
        var csb = new SqliteConnectionStringBuilder
        {
            DataSource = _databasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = false,
        };
        var conn = new SqliteConnection(csb.ToString());
        await conn.OpenAsync(ct).ConfigureAwait(false);

        await using (var keyCmd = conn.CreateCommand())
        {
            keyCmd.CommandText = $"PRAGMA key = \"x'{_hexKey}'\"; PRAGMA cipher_memory_security = ON;";
            await keyCmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        }

        // Verify valid key immediately (throws SqliteException on wrong passphrase).
        await using (var checkCmd = conn.CreateCommand())
        {
            checkCmd.CommandText = "SELECT count(*) FROM sqlite_master;";
            _ = await checkCmd.ExecuteScalarAsync(ct).ConfigureAwait(false);
        }

        return conn;
    }

    private static async Task UpsertBriefIndexCoreAsync(
        SqliteConnection conn,
        SqliteTransaction tx,
        string id,
        string title,
        string kindBadge,
        string citation,
        string meta,
        CivicTrustRing trustRing,
        string languageCode,
        DateTimeOffset updatedAtUtc,
        string ftsBody,
        CancellationToken ct)
    {
        await using (var cmd = conn.CreateCommand())
        {
            cmd.Transaction = tx;
            cmd.CommandText = """
                INSERT INTO civic_brief_index (brief_id, title, kind_badge, source_citation, meta_line, trust_ring, language_code, updated_at_utc)
                VALUES ($id, $title, $kind, $cite, $meta, $ring, $lang, $ts)
                ON CONFLICT(brief_id) DO UPDATE SET
                    title = excluded.title,
                    kind_badge = excluded.kind_badge,
                    source_citation = excluded.source_citation,
                    meta_line = excluded.meta_line,
                    trust_ring = excluded.trust_ring,
                    language_code = excluded.language_code,
                    updated_at_utc = excluded.updated_at_utc;
                """;
            cmd.Parameters.AddWithValue("$id", id);
            cmd.Parameters.AddWithValue("$title", title);
            cmd.Parameters.AddWithValue("$kind", kindBadge);
            cmd.Parameters.AddWithValue("$cite", citation);
            cmd.Parameters.AddWithValue("$meta", meta);
            cmd.Parameters.AddWithValue("$ring", (int)trustRing);
            cmd.Parameters.AddWithValue("$lang", languageCode);
            cmd.Parameters.AddWithValue("$ts", updatedAtUtc.ToString("O"));
            await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        }

        await using (var delCmd = conn.CreateCommand())
        {
            delCmd.Transaction = tx;
            delCmd.CommandText = "DELETE FROM civic_briefs_fts WHERE brief_id = $id;";
            delCmd.Parameters.AddWithValue("$id", id);
            await delCmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        }

        await using (var insCmd = conn.CreateCommand())
        {
            insCmd.Transaction = tx;
            insCmd.CommandText = "INSERT INTO civic_briefs_fts (brief_id, title, kind_badge, body_text) VALUES ($id, $title, $kind, $body);";
            insCmd.Parameters.AddWithValue("$id", id);
            insCmd.Parameters.AddWithValue("$title", title);
            insCmd.Parameters.AddWithValue("$kind", kindBadge);
            insCmd.Parameters.AddWithValue("$body", ftsBody);
            await insCmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        }
    }
}
