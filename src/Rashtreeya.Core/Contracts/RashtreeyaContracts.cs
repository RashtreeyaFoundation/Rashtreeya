// SPDX-License-Identifier: MIT
// Copyright 2026 Rashtreeya / Innvt contributors.

using System.Collections.Immutable;
using Rashtreeya.Core.Domain;

namespace Rashtreeya.Core.Contracts;

public interface IRashtreeyaVaultStore
{
    string DatabasePath { get; }
    Task InitializeAsync(CancellationToken ct = default);
    Task UpsertPolicyAsync(PolicyDeconstructionV1 policy, CancellationToken ct = default);
    Task UpsertStatementAsync(CivicStatementAnalysisV1 statement, CancellationToken ct = default);
    Task<ImmutableArray<CivicBriefSummary>> SearchBriefsAsync(string query, int limit = 25, CancellationToken ct = default);
    Task<PolicyDeconstructionV1?> GetPolicyAsync(string documentId, CancellationToken ct = default);
    Task<CivicStatementAnalysisV1?> GetStatementAsync(string analysisId, CancellationToken ct = default);
    Task<ImmutableArray<PolicyDeconstructionV1>> ListAllPoliciesAsync(CancellationToken ct = default);
    Task<ImmutableArray<CivicStatementAnalysisV1>> ListAllStatementsAsync(CancellationToken ct = default);
    Task SaveAccessibilityProfileAsync(CivicAccessibilityProfile profile, CancellationToken ct = default);
    Task<CivicAccessibilityProfile?> LoadAccessibilityProfileAsync(CancellationToken ct = default);
}

public sealed record RashtreeyaRuntimeStatus(
    bool IsNativeAvaReady,
    bool IsMemKernelNativeActive,
    bool IsOfflineOnlyDefault,
    RashtreeyaLanguageTrack ActiveLanguageTrack,
    string ActiveEngineSummary,
    long MemKernelUsedBytes,
    long MemKernelCapacityBytes,
    bool IsFirecrawlNativeActive = false);
