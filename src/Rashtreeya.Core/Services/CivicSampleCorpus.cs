// SPDX-License-Identifier: MIT
// Copyright 2026 Rashtreeya / Innvt contributors.

using System.Collections.Immutable;
using Rashtreeya.Core.Domain;

namespace Rashtreeya.Core.Services;

/// <summary>
/// Built-in offline canonical Indian &amp; global sample civic corpus (verified public-record structure,
/// strictly non-partisan) matching Rashtreeya's Phase 1 Figma screens (K3eKFABfSvpKiOOY2hy8pc) so first launch
/// demonstrates Bill Deconstruction, Statement Lens, Historical Precedent Diff, and RTL Urdu completely offline.
/// </summary>
public static class CivicSampleCorpus
{
    public const string SampleFinanceBillRawText = """
        Section 14(2): Notwithstanding anything contained in sub-section (1), inter-state electronic warehouse receipts registered under the notified digital ledger shall qualify for unified GST settlement within 48 hours of verified delivery.

        Section 18(1): The Central Government may, by notification in the Official Gazette and in consultation with the State Marketing Boards, prescribe threshold turnover limits and dispute redressal procedures as may be prescribed by rules.

        Section 22: Out of the Consolidated Fund, a capital outlay of ₹12,400 Crore (FY 2026–27 BE) is allocated for cold-chain & mandis digitization, compared to ₹9,850 Crore RE in FY 2025–26.
        """;

    public const string SampleLokSabhaQuote =
        "Our infrastructure allocation has tripled since 2019 while rural livelihoods remain fully protected — proving that high capital expenditure is the fastest path to inclusive growth.";

    public static CivicSourceSpan CreateSampleBudgetPrimarySpan() => new(
        SpanId: "budget-fy27:span:1",
        DocumentId: "union-budget-fy27",
        ClauseOrLocationRef: "Budget At-a-Glance · Demand No. 87",
        PageNumber: 4,
        VerbatimText: "Central Capital Expenditure rose from ₹3.36 Lakh Crore (FY20 Actual) to ₹11.21 Lakh Crore (FY26 BE, 3.2% of GDP); MGNREGA allocation stands at ₹86,000 Crore BE.",
        TrustRing: CivicTrustRing.PrimaryOfficialRecord,
        SourceAttribution: "indiabudget.gov.in · Union Budget At-a-Glance & MoSPI");

    public static CivicTimelineV1 CreateSampleDpdpPrecedentTimeline() => new(
        TimelineId: "precedent-dpdp-2012-2026",
        TopicTitle: "Digital Personal Data Protection & Citizen Privacy Evolution (2012–2026)",
        CountryPackId: CountryCivicPackRegistry.IndiaPackId,
        Milestones: ImmutableArray.Create(
            new CivicTimelineMilestone(
                MilestoneId: "ms-2012",
                DateIso: "2012-10-16",
                Dimension: CivicTimelineDimension.Judicial,
                Title: "Justice A.P. Shah Expert Group Report",
                Summary: "Nine national privacy principles submitted to the Planning Commission.",
                PrimarySourceCitation: "Planning Commission Group of Experts on Privacy (Oct 2012)",
                ProvenanceRing: CivicTrustRing.PrimaryOfficialRecord,
                SourceSpanId: "dpdp:span:1",
                KeyStatutoryPoints: ImmutableArray.Create(
                    "Recommended nine foundational privacy principles including notice, choice, and purpose limitation.")),
            new CivicTimelineMilestone(
                MilestoneId: "ms-2017",
                DateIso: "2017-08-24",
                Dimension: CivicTimelineDimension.Judicial,
                Title: "K.S. Puttaswamy v. Union of India (9-Judge Bench)",
                Summary: "Supreme Court unanimously affirmed Right to Privacy as intrinsic to Article 21.",
                PrimarySourceCitation: "sci.gov.in · (2017) 10 SCC 1",
                ProvenanceRing: CivicTrustRing.PrimaryOfficialRecord,
                SourceSpanId: "dpdp:span:2",
                KeyStatutoryPoints: ImmutableArray.Create(
                    "Established three-part legality, legitimate aim, and proportionality test under Article 21.")),
            new CivicTimelineMilestone(
                MilestoneId: "ms-2019",
                DateIso: "2019-12-11",
                Dimension: CivicTimelineDimension.Legislative,
                Title: "Personal Data Protection Bill → Joint Parliamentary Committee",
                Summary: "Referred to JPC; 81 amendments and 12 recommendations proposed over two years.",
                PrimarySourceCitation: "sansad.in · Bill No. 373 of 2019 · Clauses 17 & 35",
                ProvenanceRing: CivicTrustRing.PrimaryOfficialRecord,
                SourceSpanId: "dpdp:span:3",
                KeyStatutoryPoints: ImmutableArray.Create(
                    "Statutory independent Data Protection Authority with judicial panel selection.",
                    "State exemptions required written recorded reasons subject to proportionality review.",
                    "Strict localization mandate for critical and sensitive personal data categories.")),
            new CivicTimelineMilestone(
                MilestoneId: "ms-2023",
                DateIso: "2023-08-11",
                Dimension: CivicTimelineDimension.Legislative,
                Title: "Digital Personal Data Protection Act, 2023 (No. 22)",
                Summary: "Presidential assent; establishes digital Data Protection Board and consent managers.",
                PrimarySourceCitation: "egazette.gov.in · Act No. 22 of 2023 · Sec 17 & 18",
                ProvenanceRing: CivicTrustRing.PrimaryOfficialRecord,
                SourceSpanId: "dpdp:span:4",
                KeyStatutoryPoints: ImmutableArray.Create(
                    "Adjudicatory Data Protection Board with rule-making retained by Central Government.",
                    "Notified state instrumentalities exempted under Section 17(2) public order/sovereignty grounds.",
                    "Cross-border transfers switched to negative-list model except restricted jurisdictions.")),
            new CivicTimelineMilestone(
                MilestoneId: "ms-2026",
                DateIso: "2026-01-15",
                Dimension: CivicTimelineDimension.PublicRecord,
                Title: "Notified DPDP Subordinate Rules",
                Summary: "Verifiable parental consent, breach notice timelines, and Data Protection Board procedures.",
                PrimarySourceCitation: "egazette.gov.in · MeitY Subordinate Rules Notification",
                ProvenanceRing: CivicTrustRing.PrimaryOfficialRecord,
                SourceSpanId: "dpdp:span:5",
                KeyStatutoryPoints: ImmutableArray.Create(
                    "Operationalizes digital consent managers and breach reporting windows.",
                    "Specifies staggered compliance milestones for significant data fiduciaries."))));

    public static ImmutableArray<CivicWatchlist> CreateDefaultWatchlists() => ImmutableArray.Create(
        new CivicWatchlist("wl-budget-2026", "Union Budget FY 26–27", "policy_topic", 6, "saffron"),
        new CivicWatchlist("wl-kochi", "Constituency · Kochi", "constituency", 4, "navy"),
        new CivicWatchlist("wl-agri-msp", "Agriculture & MSP", "policy_topic", 5, "green"),
        new CivicWatchlist("wl-privacy-ai", "Digital Privacy & AI", "bill_tracker", 3, "navy"));
}
