// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

namespace DareWorldRadio.Services;

public static class ContinentMapper
{
    public const string Europe = "Europe";
    public const string Asia = "Asia";
    public const string Africa = "Africa";
    public const string NorthAmerica = "NorthAmerica";
    public const string SouthAmerica = "SouthAmerica";
    public const string Oceania = "Oceania";
    public const string Other = "Other";

    public static readonly string[] OrderedContinents =
    [
        Europe,
        Asia,
        Africa,
        NorthAmerica,
        SouthAmerica,
        Oceania
    ];

    private static readonly Dictionary<string, string> CountryCodeToContinent = new(StringComparer.OrdinalIgnoreCase)
    {
        // Europe
        ["AD"] = Europe, ["AL"] = Europe, ["AT"] = Europe, ["AX"] = Europe, ["BA"] = Europe,
        ["BE"] = Europe, ["BG"] = Europe, ["BY"] = Europe, ["CH"] = Europe, ["CY"] = Europe,
        ["CZ"] = Europe, ["DE"] = Europe, ["DK"] = Europe, ["EE"] = Europe, ["ES"] = Europe,
        ["FI"] = Europe, ["FO"] = Europe, ["FR"] = Europe, ["GB"] = Europe, ["UK"] = Europe,
        ["GG"] = Europe, ["GI"] = Europe, ["GR"] = Europe, ["HR"] = Europe, ["HU"] = Europe,
        ["IE"] = Europe, ["IM"] = Europe, ["IS"] = Europe, ["IT"] = Europe, ["JE"] = Europe,
        ["LI"] = Europe, ["LT"] = Europe, ["LU"] = Europe, ["LV"] = Europe, ["MC"] = Europe,
        ["MD"] = Europe, ["ME"] = Europe, ["MK"] = Europe, ["MT"] = Europe, ["NL"] = Europe,
        ["NO"] = Europe, ["PL"] = Europe, ["PT"] = Europe, ["RO"] = Europe, ["RS"] = Europe,
        ["RU"] = Europe, ["SE"] = Europe, ["SI"] = Europe, ["SJ"] = Europe, ["SK"] = Europe,
        ["SM"] = Europe, ["UA"] = Europe, ["VA"] = Europe, ["XK"] = Europe,

        // Asia
        ["AE"] = Asia, ["AF"] = Asia, ["AM"] = Asia, ["AZ"] = Asia, ["BD"] = Asia,
        ["BH"] = Asia, ["BN"] = Asia, ["BT"] = Asia, ["CC"] = Asia, ["CN"] = Asia,
        ["CX"] = Asia, ["GE"] = Asia, ["HK"] = Asia, ["ID"] = Asia, ["IL"] = Asia,
        ["IN"] = Asia, ["IO"] = Asia, ["IQ"] = Asia, ["IR"] = Asia, ["JO"] = Asia,
        ["JP"] = Asia, ["KG"] = Asia, ["KH"] = Asia, ["KP"] = Asia, ["KR"] = Asia,
        ["KW"] = Asia, ["KZ"] = Asia, ["LA"] = Asia, ["LB"] = Asia, ["LK"] = Asia,
        ["MM"] = Asia, ["MN"] = Asia, ["MO"] = Asia, ["MV"] = Asia, ["MY"] = Asia,
        ["NP"] = Asia, ["OM"] = Asia, ["PH"] = Asia, ["PK"] = Asia, ["PS"] = Asia,
        ["QA"] = Asia, ["SA"] = Asia, ["SG"] = Asia, ["SY"] = Asia, ["TH"] = Asia,
        ["TJ"] = Asia, ["TL"] = Asia, ["TM"] = Asia, ["TR"] = Asia, ["TW"] = Asia,
        ["UZ"] = Asia, ["VN"] = Asia, ["YE"] = Asia,

        // Africa
        ["AO"] = Africa, ["BF"] = Africa, ["BI"] = Africa, ["BJ"] = Africa, ["BW"] = Africa,
        ["CD"] = Africa, ["CF"] = Africa, ["CG"] = Africa, ["CI"] = Africa, ["CM"] = Africa,
        ["CV"] = Africa, ["DJ"] = Africa, ["DZ"] = Africa, ["EG"] = Africa, ["EH"] = Africa,
        ["ER"] = Africa, ["ET"] = Africa, ["GA"] = Africa, ["GH"] = Africa, ["GM"] = Africa,
        ["GN"] = Africa, ["GQ"] = Africa, ["GW"] = Africa, ["KE"] = Africa, ["KM"] = Africa,
        ["LR"] = Africa, ["LS"] = Africa, ["LY"] = Africa, ["MA"] = Africa, ["MG"] = Africa,
        ["ML"] = Africa, ["MR"] = Africa, ["MU"] = Africa, ["MW"] = Africa, ["MZ"] = Africa,
        ["NA"] = Africa, ["NE"] = Africa, ["NG"] = Africa, ["RE"] = Africa, ["RW"] = Africa,
        ["SC"] = Africa, ["SD"] = Africa, ["SH"] = Africa, ["SL"] = Africa, ["SN"] = Africa,
        ["SO"] = Africa, ["SS"] = Africa, ["ST"] = Africa, ["SZ"] = Africa, ["TD"] = Africa,
        ["TG"] = Africa, ["TN"] = Africa, ["TZ"] = Africa, ["UG"] = Africa, ["YT"] = Africa,
        ["ZA"] = Africa, ["ZM"] = Africa, ["ZW"] = Africa,

        // North America (including Central America & Caribbean)
        ["AG"] = NorthAmerica, ["AI"] = NorthAmerica, ["AW"] = NorthAmerica, ["BB"] = NorthAmerica,
        ["BL"] = NorthAmerica, ["BM"] = NorthAmerica, ["BQ"] = NorthAmerica, ["BS"] = NorthAmerica,
        ["BZ"] = NorthAmerica, ["CA"] = NorthAmerica, ["CR"] = NorthAmerica, ["CU"] = NorthAmerica,
        ["CW"] = NorthAmerica, ["DM"] = NorthAmerica, ["DO"] = NorthAmerica, ["GD"] = NorthAmerica,
        ["GL"] = NorthAmerica, ["GP"] = NorthAmerica, ["GT"] = NorthAmerica, ["HN"] = NorthAmerica,
        ["HT"] = NorthAmerica, ["JM"] = NorthAmerica, ["KN"] = NorthAmerica, ["KY"] = NorthAmerica,
        ["LC"] = NorthAmerica, ["MF"] = NorthAmerica, ["MQ"] = NorthAmerica, ["MS"] = NorthAmerica,
        ["MX"] = NorthAmerica, ["NI"] = NorthAmerica, ["PA"] = NorthAmerica, ["PM"] = NorthAmerica,
        ["PR"] = NorthAmerica, ["SV"] = NorthAmerica, ["SX"] = NorthAmerica, ["TC"] = NorthAmerica,
        ["TT"] = NorthAmerica, ["US"] = NorthAmerica, ["VC"] = NorthAmerica, ["VG"] = NorthAmerica,
        ["VI"] = NorthAmerica,

        // South America
        ["AR"] = SouthAmerica, ["BO"] = SouthAmerica, ["BR"] = SouthAmerica, ["CL"] = SouthAmerica,
        ["CO"] = SouthAmerica, ["EC"] = SouthAmerica, ["FK"] = SouthAmerica, ["GF"] = SouthAmerica,
        ["GY"] = SouthAmerica, ["PE"] = SouthAmerica, ["PY"] = SouthAmerica, ["SR"] = SouthAmerica,
        ["UY"] = SouthAmerica, ["VE"] = SouthAmerica,

        // Australia and Oceania
        ["AS"] = Oceania, ["AU"] = Oceania, ["CK"] = Oceania, ["FJ"] = Oceania, ["FM"] = Oceania,
        ["GU"] = Oceania, ["KI"] = Oceania, ["MH"] = Oceania, ["MP"] = Oceania, ["NC"] = Oceania,
        ["NF"] = Oceania, ["NR"] = Oceania, ["NU"] = Oceania, ["NZ"] = Oceania, ["PF"] = Oceania,
        ["PG"] = Oceania, ["PN"] = Oceania, ["PW"] = Oceania, ["SB"] = Oceania, ["TK"] = Oceania,
        ["TO"] = Oceania, ["TV"] = Oceania, ["UM"] = Oceania, ["VU"] = Oceania, ["WF"] = Oceania,
        ["WS"] = Oceania
    };

    public static string ResolveContinent(string? countryCode, string? countryName = null)
    {
        if (!string.IsNullOrWhiteSpace(countryCode))
        {
            var code = countryCode.Trim().ToUpperInvariant();
            if (CountryCodeToContinent.TryGetValue(code, out var continent))
            {
                return continent;
            }
        }

        if (!string.IsNullOrWhiteSpace(countryName))
        {
            var lower = countryName.Trim().ToLowerInvariant();
            if (lower.Contains("serbia") || lower.Contains("srbija") || lower.Contains("croatia") ||
                lower.Contains("hrvatska") || lower.Contains("bosnia") || lower.Contains("bosna") ||
                lower.Contains("montenegro") || lower.Contains("crna gora") ||
                lower.Contains("macedonia") || lower.Contains("makedonija") ||
                lower.Contains("slovenia") || lower.Contains("slovenija") ||
                lower.Contains("germany") || lower.Contains("france") ||
                lower.Contains("united kingdom") || lower.Contains("italy") || lower.Contains("spain") ||
                lower.Contains("poland") || lower.Contains("russia") || lower.Contains("sweden") ||
                lower.Contains("norway") || lower.Contains("netherlands") || lower.Contains("greece") ||
                lower.Contains("austria") || lower.Contains("switzerland"))
                return Europe;

            if (lower.Contains("united states") || lower.Contains("canada") || lower.Contains("mexico"))
                return NorthAmerica;

            if (lower.Contains("brazil") || lower.Contains("argentina") || lower.Contains("chile") ||
                lower.Contains("colombia") || lower.Contains("peru"))
                return SouthAmerica;

            if (lower.Contains("australia") || lower.Contains("new zealand"))
                return Oceania;

            if (lower.Contains("japan") || lower.Contains("china") || lower.Contains("india") ||
                lower.Contains("korea") || lower.Contains("turkey") || lower.Contains("thailand"))
                return Asia;

            if (lower.Contains("egypt") || lower.Contains("south africa") || lower.Contains("nigeria") ||
                lower.Contains("kenya") || lower.Contains("morocco"))
                return Africa;
        }

        return Other;
    }

    public static string GetLocalizationKey(string continentCode) => continentCode switch
    {
        Europe => "Continent_Europe",
        Asia => "Continent_Asia",
        Africa => "Continent_Africa",
        NorthAmerica => "Continent_NorthAmerica",
        SouthAmerica => "Continent_SouthAmerica",
        Oceania => "Continent_Oceania",
        _ => "Continent_Other"
    };
}
