// SPDX-License-Identifier: MIT
// Copyright 2026 Rashtreeya / Innvt contributors.

using System.Collections.Immutable;

namespace Rashtreeya.Core.Services;

/// <summary>
/// Strictly read-only real-world constitutional &amp; statutory reference concept conforming to
/// <c>Innvt.CivicConcepts.v1</c>. Consumed directly inside Rashtreeya's Quick Search and
/// one-way <c>rashtreeya://concept/&lt;slug&gt;</c> deep-link receiver with zero game-state coupling.
/// </summary>
public sealed record CivicConceptReference(
    string Slug,
    string ConstitutionalAnchor,
    string TitleEn,
    string TitleMl,
    string TitleHi,
    string SummaryEn,
    string SummaryMl,
    string SummaryHi,
    ImmutableArray<string> PrimarySourceUrls,
    string RelatedSectionId)
{
    public string GetLocalizedTitle(string? languageCode) =>
        NormalizeLanguagePrefix(languageCode) switch
        {
            "ml" => TitleMl,
            "hi" => TitleHi,
            _ => TitleEn,
        };

    public string GetLocalizedSummary(string? languageCode) =>
        NormalizeLanguagePrefix(languageCode) switch
        {
            "ml" => SummaryMl,
            "hi" => SummaryHi,
            _ => SummaryEn,
        };

    private static string NormalizeLanguagePrefix(string? languageCode)
    {
        if (string.IsNullOrWhiteSpace(languageCode))
            return "en";
        var trimmed = languageCode.Trim().ToLowerInvariant();
        var dash = trimmed.IndexOf('-', StringComparison.Ordinal);
        return dash > 0 ? trimmed[..dash] : trimmed;
    }
}

/// <summary>
/// Bundled read-only offline registry of all 16 canonical <c>Innvt.CivicConcepts.v1</c>
/// constitutional reference entries (India Union &amp; States v1).
/// Zero write-back, zero partisan commentary, strictly primary-source anchored.
/// </summary>
public sealed class CivicConceptCodexRegistry
{
    public const string CanonicalSchema = "Innvt.CivicConcepts.v1";

    private readonly ImmutableArray<CivicConceptReference> _concepts;
    private readonly Dictionary<string, CivicConceptReference> _bySlug;

    public CivicConceptCodexRegistry()
    {
        _concepts = BuildCanonicalConcepts();
        _bySlug = _concepts.ToDictionary(c => c.Slug, StringComparer.OrdinalIgnoreCase);
    }

    public ImmutableArray<CivicConceptReference> AllConcepts => _concepts;

    public bool TryGetBySlug(string? slug, out CivicConceptReference? concept)
    {
        concept = null;
        if (string.IsNullOrWhiteSpace(slug))
            return false;
        return _bySlug.TryGetValue(slug.Trim(), out concept);
    }

    public ImmutableArray<CivicConceptReference> Search(string? query, int maxResults = 8)
    {
        if (string.IsNullOrWhiteSpace(query))
            return _concepts.Take(Math.Max(1, maxResults)).ToImmutableArray();

        var q = query.Trim();
        return _concepts
            .Where(c =>
                c.Slug.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                c.ConstitutionalAnchor.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                c.TitleEn.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                c.TitleHi.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                c.TitleMl.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                c.SummaryEn.Contains(q, StringComparison.OrdinalIgnoreCase))
            .Take(Math.Max(1, maxResults))
            .ToImmutableArray();
    }

    private static ImmutableArray<CivicConceptReference> BuildCanonicalConcepts() =>
    [
        new(
            Slug: "minister-of-state-independent-vs-attached",
            ConstitutionalAnchor: "Constitution of India, Articles 74–75 & Transaction of Business Rules",
            TitleEn: "Minister of State: Attached vs. Independent Charge",
            TitleMl: "സഹമന്ത്രി: അറ്റാച്ച്ഡ് vs സ്വതന്ത്ര ചുമതല",
            TitleHi: "राज्य मंत्री: संबद्ध बनाम स्वतंत्र प्रभार",
            SummaryEn: "A Minister of State (Independent Charge) heads a ministry directly without reporting to a Cabinet Minister, whereas an attached MoS assists a Cabinet Minister with delegated portfolios.",
            SummaryMl: "സ്വതന്ത്ര ചുമതലയുള്ള സഹമന്ത്രി കാബിനറ്റ് മന്ത്രിക്ക് കീഴിലല്ലാതെ മന്ത്രാലയം നയിക്കുന്നു; അറ്റാച്ച്ഡ് സഹമന്ത്രി കാബിനറ്റ് മന്ത്രിയെ സഹായിക്കുന്നു.",
            SummaryHi: "स्वतंत्र प्रभार वाले राज्य मंत्री सीधे मंत्रालय का नेतृत्व करते हैं, जबकि संबद्ध राज्य मंत्री कैबिनेट मंत्री के साथ दायित्व निभाते हैं।",
            PrimarySourceUrls: ["https://indiacode.nic.in/", "https://cabsec.gov.in/"],
            RelatedSectionId: "precedents"),
        new(
            Slug: "finance-commission-horizontal-devolution",
            ConstitutionalAnchor: "Constitution of India, Articles 270 & 280",
            TitleEn: "Finance Commission & Horizontal Tax Devolution",
            TitleMl: "ധനകാര്യ കമ്മീഷനും നികുതി വിഭജനവും",
            TitleHi: "वित्त आयोग और क्षैतिज कर हस्तांतरण",
            SummaryEn: "Constituted every five years under Article 280 to recommend how net Union tax proceeds are shared vertically between Union and States and horizontally among States.",
            SummaryMl: "കേന്ദ്ര നികുതി വരുമാനം കേന്ദ്രവും സംസ്ഥാനങ്ങളും തമ്മിലും സംസ്ഥാനങ്ങൾക്കിടയിലും പങ്കിടാൻ ഓരോ 5 വർഷത്തിലും ആർട്ടിക്കിൾ 280 പ്രകാരം രൂപീകരിക്കുന്ന ഭരണഘടനാ സമിതി.",
            SummaryHi: "अनुच्छेद 280 के तहत प्रत्येक 5 वर्ष में गठित संवैधानिक वित्त आयोग संघ और राज्यों के बीच शुद्ध कर राजस्व के बंटवारे की सिफारिश करता है।",
            PrimarySourceUrls: ["https://fincomindia.nic.in/", "https://indiacode.nic.in/"],
            RelatedSectionId: "policy"),
        new(
            Slug: "cesses-surcharges-vs-divisible-pool",
            ConstitutionalAnchor: "Constitution of India, Article 271",
            TitleEn: "Cesses & Surcharges vs. Divisible Tax Pool",
            TitleMl: "സെസ്സുകളും സർചാർജുകളും vs വിഭജന നികുതി ശേഖരം",
            TitleHi: "उपकर और अधिभार बनाम विभाज्य कर पूल",
            SummaryEn: "Under Article 271, Parliament may levy cesses and surcharges for specific Union purposes; unlike regular Union taxes, these proceeds are excluded from the divisible pool shared with States.",
            SummaryMl: "ആർട്ടിക്കിൾ 271 പ്രകാരം പാർലമെന്റിന് ചുമത്തുന്ന സെസ്സുകളും സർചാർജുകളും സംസ്ഥാനങ്ങളുമായി പങ്കിടുന്ന വിഭജന നികുതി ശേഖരത്തിൽ ഉൾപ്പെടുന്നില്ല.",
            SummaryHi: "अनुच्छेद 271 के अंतर्गत संसद द्वारा लगाए गए उपकर और अधिभार राज्यों के साथ साझा किए जाने वाले विभाज्य कर पूल से बाहर रहते हैं।",
            PrimarySourceUrls: ["https://indiacode.nic.in/", "https://cag.gov.in/"],
            RelatedSectionId: "policy"),
        new(
            Slug: "seventh-schedule-union-state-concurrent-lists",
            ConstitutionalAnchor: "Constitution of India, Article 246 & Seventh Schedule",
            TitleEn: "Seventh Schedule: Union, State & Concurrent Lists",
            TitleMl: "ഏഴാം പട്ടിക: യൂണിയൻ, സംസ്ഥാന, കൺകറന്റ് ലിസ്റ്റുകൾ",
            TitleHi: "सातवीं अनुसूची: संघ, राज्य और समवर्ती सूचियाँ",
            SummaryEn: "Divides legislative jurisdiction between Parliament (Union List), State Legislatures (State List), and shared domains (Concurrent List where Union law prevails on conflict).",
            SummaryMl: "പാർലമെന്റിനും സംസ്ഥാന നിയമസഭകൾക്കും ഇടയിലുള്ള നിയമനിർമ്മാണ അധികാരങ്ങൾ യൂണിയൻ, സംസ്ഥാന, കൺകറന്റ് ലിസ്റ്റുകളായി വിഭജിക്കുന്നു.",
            SummaryHi: "संसद (संघ सूची), राज्य विधानमंडलों (राज्य सूची) और साझा विषयों (समवर्ती सूची) के बीच विधायी अधिकारों का विभाजन करती है।",
            PrimarySourceUrls: ["https://indiacode.nic.in/", "https://prsindia.org/"],
            RelatedSectionId: "policy"),
        new(
            Slug: "money-bill-vs-ordinary-bill",
            ConstitutionalAnchor: "Constitution of India, Articles 109 & 110",
            TitleEn: "Money Bill vs. Ordinary Bill",
            TitleMl: "മണി ബിൽ vs സാധാരണ ബിൽ",
            TitleHi: "धन विधेयक बनाम साधारण विधेयक",
            SummaryEn: "An Ordinary Bill requires passage in both Houses; a Money Bill certified under Article 110 can only originate in the Lower House and the Upper House cannot reject or amend it beyond 14 days.",
            SummaryMl: "സാധാരണ ബിൽ ഇരുസഭകളും പാസാക്കണം; ആർട്ടിക്കിൾ 110 പ്രകാരമുള്ള മണി ബിൽ ലോക്‌സഭയിൽ മാത്രം അവതരിപ്പിക്കുകയും രാജ്യസഭയ്ക്ക് 14 ദിവസത്തിനപ്പുറം തടയാനാകാതെ വരികയും ചെയ്യുന്നു.",
            SummaryHi: "साधारण विधेयक दोनों सदनों से पारित होना आवश्यक है; अनुच्छेद 110 के तहत प्रमाणित धन विधेयक पर राज्य सभा केवल 14 दिन तक सिफारिश कर सकती है।",
            PrimarySourceUrls: ["https://sansad.in/", "https://prsindia.org/"],
            RelatedSectionId: "policy"),
        new(
            Slug: "anti-defection-tenth-schedule",
            ConstitutionalAnchor: "Constitution of India, Tenth Schedule (52nd & 91st Amendments)",
            TitleEn: "Anti-Defection Law (Tenth Schedule)",
            TitleMl: "കൂറുമാറ്റ നിരോധന നിയമം (പത്താം പട്ടിക)",
            TitleHi: "दल-बदल विरोधी कानून (दसवीं अनुसूची)",
            SummaryEn: "Disqualifies legislators who voluntarily give up party membership or vote contrary to the party whip, with merger exceptions requiring at least two-thirds of legislative party members.",
            SummaryMl: "പാർട്ടി വിപ്പ് ലംഘിച്ച് വോട്ട് ചെയ്യുന്നതോ അംഗത്വം ഉപേക്ഷിക്കുന്നതോ ആയ അംഗങ്ങളെ അയോഗ്യരാക്കുന്നു; മൂന്നിൽ രണ്ട് അംഗങ്ങളുടെ ലയനത്തിന് മാത്രം ഇളവുണ്ട്.",
            SummaryHi: "पार्टी व्हिप के विरुद्ध मतदान करने या सदस्यता छोड़ने पर अयोग्यता का प्रावधान है; विलय के लिए कम से कम दो-तिहाई सदस्यों की सहमति आवश्यक है।",
            PrimarySourceUrls: ["https://indiacode.nic.in/", "https://prsindia.org/"],
            RelatedSectionId: "precedents"),
        new(
            Slug: "no-confidence-motion-floor-test",
            ConstitutionalAnchor: "Constitution of India, Article 75(3)",
            TitleEn: "No-Confidence Motion & Parliamentary Floor Test",
            TitleMl: "അവിശ്വാസ പ്രമേയവും സഭാ ഭൂരിപക്ഷ പരിശോധനയും",
            TitleHi: "अविश्वास प्रस्ताव और सदन शक्ति परीक्षण",
            SummaryEn: "The Council of Ministers is collectively responsible to the directly elected Lower House; losing a floor vote obligates the government to resign.",
            SummaryMl: "മന്ത്രിസഭ തിരഞ്ഞെടുക്കപ്പെട്ട ലോക്‌സഭയോട് കൂട്ടായി ഉത്തരവാദിയാണ്; സഭയിൽ ഭൂരിപക്ഷം നഷ്ടപ്പെട്ടാൽ സർക്കാർ രാജിവെക്കേണ്ടതുണ്ട്.",
            SummaryHi: "मंत्रिपरिषद सामूहिक रूप से लोक सभा के प्रति उत्तरदायी है; सदन में बहुमत खोने पर सरकार को त्यागपत्र देना पड़ता है।",
            PrimarySourceUrls: ["https://sansad.in/", "https://indiacode.nic.in/"],
            RelatedSectionId: "lens"),
        new(
            Slug: "parliamentary-question-hour-accountability",
            ConstitutionalAnchor: "Lok Sabha Rules of Procedure (Rules 32–54)",
            TitleEn: "Parliamentary Question Hour & Ministerial Accountability",
            TitleMl: "പാർലമെന്റ് ചോദ്യോത്തര വേളയും മന്ത്രിമാരുടെ ഉത്തരവാദിത്തവും",
            TitleHi: "संसदीय प्रश्नकाल और मंत्रिस्तरीय जवाबदेही",
            SummaryEn: "The opening hour of parliamentary sittings where MPs put Starred (oral) and Unstarred (written) questions directly to Ministers on public administration and policy outcomes.",
            SummaryMl: "ഭരണനടപടികളെയും നയഫലങ്ങളെയും കുറിച്ച് എംപിമാർ മന്ത്രിമാരോട് നേരിട്ട് വാക്കാലുള്ളതും എഴുതിയതുമായ ചോദ്യങ്ങൾ ചോദിക്കുന്ന സഭയുടെ ആദ്യ മണിക്കൂർ.",
            SummaryHi: "संसद की बैठक का पहला घंटा जिसमें सांसद मंत्रियों से प्रशासन और नीति परिणामों पर तारांकित और अतारांकित प्रश्न पूछते हैं।",
            PrimarySourceUrls: ["https://sansad.in/", "https://prsindia.org/"],
            RelatedSectionId: "lens"),
        new(
            Slug: "cag-audit-vs-judicial-verdict",
            ConstitutionalAnchor: "Constitution of India, Articles 148–151",
            TitleEn: "CAG Audit Estimates vs. Judicial Verdicts",
            TitleMl: "സി.എ.ജി ഓഡിറ്റ് റിപ്പോർട്ടുകൾ vs കോടതി വിധികൾ",
            TitleHi: "सीएजी ऑडिट रिपोर्ट बनाम न्यायिक निर्णय",
            SummaryEn: "The Comptroller and Auditor General audits public expenditure and procedural compliance for Parliament; criminal culpability is adjudicated separately by independent courts.",
            SummaryMl: "പൊതുചെലവുകളും നടപടിക്രമങ്ങളും പാർലമെന്റിനായി സി.എ.ജി ഓഡിറ്റ് ചെയ്യുന്നു; കുറ്റകൃത്യ ഉത്തരവാദിത്തം സ്വതന്ത്ര കോടതികളാണ് വിധിക്കുന്നത്.",
            SummaryHi: "नियंत्रक एवं महालेखा परीक्षक संसद के लिए सार्वजनिक व्यय का ऑडिट करते हैं, जबकि आपराधिक दोषसिद्धि का निर्णय स्वतंत्र न्यायालय करते हैं।",
            PrimarySourceUrls: ["https://cag.gov.in/", "https://sci.gov.in/"],
            RelatedSectionId: "precedents"),
        new(
            Slug: "frbm-fiscal-deficit-and-debt-to-gsdp",
            ConstitutionalAnchor: "FRBM Act 2003 & Constitution Article 293",
            TitleEn: "FRBM Fiscal Deficit Targets & State Borrowing (Art. 293)",
            TitleMl: "എഫ്.ആർ.ബി.എം ധനക്കമ്മി ലക്ഷ്യങ്ങളും സംസ്ഥാന കടമെടുപ്പും",
            TitleHi: "एफआरबीएम राजकोषीय घाटा और राज्य उधारी (अनुच्छेद 293)",
            SummaryEn: "Establishes fiscal discipline targets for deficits and debt-to-GDP while Article 293 requires Union consent for State borrowing when a State owes debt to the Union.",
            SummaryMl: "ധനക്കമ്മി, പൊതുകടം എന്നിവയ്ക്ക് പരിധി നിശ്ചയിക്കുന്നു; കേന്ദ്രത്തോട് കടബാധ്യതയുള്ള സംസ്ഥാനങ്ങൾക്ക് കടമെടുക്കാൻ ആർട്ടിക്കിൾ 293 പ്രകാരം കേന്ദ്രാനുമതി ആവശ്യമാണ്.",
            SummaryHi: "राजकोषीय घाटे और ऋण-जीडीपी अनुपात के लक्ष्य तय करता है; अनुच्छेद 293 के तहत केंद्र से ऋण होने पर राज्यों को उधारी हेतु सहमति लेनी होती है।",
            PrimarySourceUrls: ["https://indiabudget.gov.in/", "https://rbi.org.in/"],
            RelatedSectionId: "policy"),
        new(
            Slug: "gst-council-cooperative-federalism",
            ConstitutionalAnchor: "Constitution of India, Article 279A",
            TitleEn: "GST Council & Cooperative Federalism",
            TitleMl: "ജി.എസ്.ടി കൗൺസിലും സഹകരണ ഫെഡറലിസവും",
            TitleHi: "जीएसटी परिषद और सहकारी संघवाद",
            SummaryEn: "Joint Union-State constitutional forum deciding GST rates and exemptions by a 3/4 weighted majority (Union holds 1/3 weight; all States collectively hold 2/3 weight).",
            SummaryMl: "ജി.എസ്.ടി നിരക്കുകളും ഇളവുകളും തീരുമാനിക്കുന്ന കേന്ദ്ര-സംസ്ഥാന സംയുക്ത സമിതി; കേന്ദ്രത്തിന് 1/3 വോട്ടും സംസ്ഥാനങ്ങൾക്ക് 2/3 വോട്ടും ഭാരമുണ്ട്.",
            SummaryHi: "जीएसटी दरें और छूट तय करने वाला संघ-राज्य मंच जहाँ तीन-चौथाई भारित बहुमत (केंद्र 1/3, राज्य 2/3) से निर्णय होता है।",
            PrimarySourceUrls: ["https://gstcouncil.gov.in/", "https://indiacode.nic.in/"],
            RelatedSectionId: "policy"),
        new(
            Slug: "central-bank-autonomy-monetary-policy",
            ConstitutionalAnchor: "Reserve Bank of India Act 1934 (Section 7 & MPC)",
            TitleEn: "Central Bank Autonomy & Monetary Stability",
            TitleMl: "കേന്ദ്ര ബാങ്ക് സ്വയംഭരണവും പണനയ സ്ഥിരതയും",
            TitleHi: "केंद्रीय बैंक स्वायत्तता और मौद्रिक स्थिरता",
            SummaryEn: "Balances independent inflation targeting and financial regulation by the central bank against statutory government consultation powers in exceptional public interest.",
            SummaryMl: "പണപ്പെരുപ്പ നിയന്ത്രണത്തിനുള്ള കേന്ദ്ര ബാങ്കിന്റെ സ്വയംഭരണവും അസാധാരണ സാഹചര്യങ്ങളിലെ സർക്കാർ കൂടിയാലോചന അധികാരവും തമ്മിലുള്ള സന്തുലിതാവസ്ഥ.",
            SummaryHi: "मुद्रास्फीति नियंत्रण के लिए केंद्रीय बैंक की स्वायत्तता और विशेष जनहित में सरकार के परामर्श अधिकार के बीच संतुलन।",
            PrimarySourceUrls: ["https://rbi.org.in/", "https://indiacode.nic.in/"],
            RelatedSectionId: "lens"),
        new(
            Slug: "right-to-information-transparency",
            ConstitutionalAnchor: "Right to Information Act 2005 & Article 19(1)(a)",
            TitleEn: "Right to Information (RTI) & Public Accountability",
            TitleMl: "വിവരാവകാശ നിയമവും (RTI) പൊതു ഉത്തരവാദിത്തവും",
            TitleHi: "सूचना का अधिकार (RTI) और सार्वजनिक जवाबदेही",
            SummaryEn: "Empowers citizens to request official government records, contract audits, and decision files within statutory timelines to deter administrative opacity.",
            SummaryMl: "സർക്കാർ രേഖകളും കരാർ വിവരങ്ങളും നിശ്ചിത സമയത്തിനുള്ളിൽ ആവശ്യപ്പെടാൻ പൗരന്മാർക്ക് അധികാരം നൽകുന്ന സുതാര്യതാ നിയമം.",
            SummaryHi: "नागरिकों को निर्धारित समय-सीमा में सरकारी अभिलेख, अनुबंध और निर्णय फाइलें प्राप्त करने का अधिकार देता है।",
            PrimarySourceUrls: ["https://indiacode.nic.in/", "https://cic.gov.in/"],
            RelatedSectionId: "precedents"),
        new(
            Slug: "grama-sabha-local-self-governance",
            ConstitutionalAnchor: "73rd & 74th Constitutional Amendments (Articles 243A–243ZG)",
            TitleEn: "Grama Sabha & Local Self-Governance",
            TitleMl: "ഗ്രാമസഭയും തദ്ദേശ സ്വയംഭരണവും",
            TitleHi: "ग्राम सभा और स्थानीय स्वशासन",
            SummaryEn: "Constitutional third tier of democracy enabling every registered voter in a village or ward to deliberate directly on local budgets, beneficiary lists, and public works.",
            SummaryMl: "ഗ്രാമത്തിലെയോ വാർഡിലെയോ എല്ലാ വോട്ടർമാർക്കും പ്രാദേശിക ബജറ്റുകളിലും വികസന പദ്ധതികളിലും നേരിട്ട് പങ്കെടുക്കാനുള്ള ഭരണഘടനാ വേദി.",
            SummaryHi: "लोकतंत्र का तीसरा संवैधानिक स्तर जहाँ प्रत्येक पंजीकृत मतदाता स्थानीय बजट और जनकार्यों पर प्रत्यक्ष विचार-विमर्श कर सकता है।",
            PrimarySourceUrls: ["https://indiacode.nic.in/", "https://panchayat.gov.in/"],
            RelatedSectionId: "precedents"),
        new(
            Slug: "internal-party-democracy-omov-recall",
            ConstitutionalAnchor: "Representation of the People Act 1951 (Section 29A) & Comparative Party Law",
            TitleEn: "Internal Party Democracy, OMOV & Recall Safeguards",
            TitleMl: "ആഭ്യന്തര പാർട്ടി ജനാധിപത്യം, OMOV, റീകോൾ സംവിധാനങ്ങൾ",
            TitleHi: "आंतरिक दल लोकतंत्र, OMOV और वापसी सुरक्षा उपाय",
            SummaryEn: "Examines how political parties strengthen internal legitimacy via verified One-Member-One-Vote elections, merit filters, independent election authorities, and recall rules.",
            SummaryMl: "പരിശോധിച്ച അംഗങ്ങളുടെ നേരിട്ടുള്ള വോട്ടിംഗ് (OMOV), മെറിറ്റ് മാനദണ്ഡങ്ങൾ, സ്വതന്ത്ര തിരഞ്ഞെടുപ്പ് സമിതി എന്നിവയിലൂടെ പാർട്ടി ജനാധിപത്യം ശക്തിപ്പെടുത്തൽ.",
            SummaryHi: "सत्यापित एक-सदस्य-एक-मत चुनाव, योग्यता मानदंड, स्वतंत्र चुनाव प्राधिकरण और रीकॉल नियमों से दल के भीतर लोकतंत्र मजबूत करने की प्रणाली।",
            PrimarySourceUrls: ["https://eci.gov.in/", "https://lawcommissionofindia.nic.in/"],
            RelatedSectionId: "lens"),
        new(
            Slug: "electoral-finance-disclosure-article-19",
            ConstitutionalAnchor: "Constitution Article 19(1)(a) & Supreme Court Electoral Disclosure Doctrine",
            TitleEn: "Electoral Finance Transparency & Voter Right to Know",
            TitleMl: "തിരഞ്ഞെടുപ്പ് ഫണ്ട് സുതാര്യതയും വോട്ടറുടെ അറിയാനുള്ള അവകാശവും",
            TitleHi: "चुनावी वित्त पारदर्शिता और मतदाता का जानने का अधिकार",
            SummaryEn: "Constitutional jurisprudence affirming that voters have a fundamental right under Article 19(1)(a) to know major political funding sources to guard against quid pro quo capture.",
            SummaryMl: "വലിയ രാഷ്ട്രീയ സംഭാവനകളുടെ ഉറവിടം അറിയാനുള്ള വോട്ടർമാരുടെ അവകാശം ആർട്ടിക്കിൾ 19(1)(a) പ്രകാരം മൗലികമാണെന്ന് വ്യക്തമാക്കുന്ന ഭരണഘടനാ തത്വം.",
            SummaryHi: "अनुच्छेद 19(1)(a) के तहत मतदाताओं को बड़े राजनीतिक चंदे के स्रोतों की जानकारी पाने का मौलिक अधिकार सुनिश्चित करने वाला संवैधानिक सिद्धांत।",
            PrimarySourceUrls: ["https://sci.gov.in/", "https://eci.gov.in/"],
            RelatedSectionId: "precedents"),
    ];
}
