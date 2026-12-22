// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using DareWorldRadio.Models;

namespace DareWorldRadio.Services;

/// <summary>
/// Reorganizes the existing Countries menu so the logical "XYU" group appears first
/// (with Serbia, Montenegro, Bosnia and Herzegovina, Slovenia, North Macedonia, Croatia in exact fixed order)
/// followed by all remaining countries of the world sorted alphabetically without repeating the 6 XYU countries.
/// </summary>
public static class CountryMenuOrganizer
{
    public const string XyuGroupKey = "__XYU__";
    public const string XyuGroupDisplayName = "XYU";
    public const string BalkanGroupKey = "__BALKAN__";

    /// <summary>
    /// Required exact order inside the XYU group:
    /// 1. Serbia, 2. Montenegro, 3. Bosnia and Herzegovina, 4. Slovenia, 5. North Macedonia, 6. Croatia.
    /// </summary>
    public static readonly string[] OrderedXyuCountryCodes =
    [
        "RS",
        "ME",
        "BA",
        "SI",
        "MK",
        "HR"
    ];

    /// <summary>
    /// All Balkan countries shown in the dedicated XY / Balkan card:
    /// the 6 Ex-YU countries in exact order followed by Albania, Bulgaria, Greece, and Romania.
    /// </summary>
    public static readonly string[] OrderedBalkanCountryCodes =
    [
        "RS",
        "ME",
        "BA",
        "SI",
        "MK",
        "HR",
        "AL",
        "BG",
        "GR",
        "RO"
    ];

    private static readonly HashSet<string> XyuCodeSet = new(OrderedXyuCountryCodes, StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> BalkanCodeSet = new(OrderedBalkanCountryCodes, StringComparer.OrdinalIgnoreCase);

    public static bool IsXyuCountryCode(string? countryCode) =>
        !string.IsNullOrWhiteSpace(countryCode) && XyuCodeSet.Contains(countryCode.Trim());

    public static bool IsBalkanCountryCode(string? countryCode) =>
        !string.IsNullOrWhiteSpace(countryCode) && BalkanCodeSet.Contains(countryCode.Trim());

    public static bool IsXyuGroup(FacetCount? facet) =>
        facet is not null && string.Equals(facet.Key, XyuGroupKey, StringComparison.OrdinalIgnoreCase);

    public static bool IsBalkanGroup(FacetCount? facet) =>
        facet is not null && string.Equals(facet.Key, BalkanGroupKey, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Builds the primary Countries menu list:
    /// - First entry: "XYU" logical group (count = total stations across the 6 XYU countries).
    /// - Remaining entries: all other countries of the world sorted alphabetically by localized DisplayName,
    ///   strictly excluding the 6 XYU countries so they never repeat in the main list.
    /// </summary>
    public static List<FacetCount> BuildPrimaryCountriesMenu(IReadOnlyList<FacetCount> allCountries)
    {
        var xyuTotal = 0;
        var rest = new List<FacetCount>(allCountries.Count);

        foreach (var item in allCountries)
        {
            var cc = CountryLocalizationService.NormalizeCountryCode(item.CountryCode, item.Key);
            if (IsXyuCountryCode(cc))
            {
                xyuTotal += item.Count;
            }
            else
            {
                rest.Add(item);
            }
        }

        rest.Sort((a, b) => StringComparer.CurrentCultureIgnoreCase.Compare(a.DisplayName, b.DisplayName));

        var result = new List<FacetCount>(rest.Count + 1);
        if (xyuTotal > 0 || allCountries.Count > 0)
        {
            result.Add(new FacetCount
            {
                Key = XyuGroupKey,
                CountryCode = string.Empty,
                DisplayName = XyuGroupDisplayName,
                Count = xyuTotal
            });
        }
        result.AddRange(rest);
        return result;
    }

    /// <summary>
    /// Builds the ordered 6-country list shown when "XYU" is selected:
    /// 1. Srbija (RS), 2. Crna Gora (ME), 3. Bosna i Hercegovina (BA),
    /// 4. Slovenija (SI), 5. Severna Makedonija (MK), 6. Hrvatska (HR).
    /// </summary>
    public static List<FacetCount> BuildXyuSubCountries(IReadOnlyList<FacetCount> allCountries)
    {
        var byCode = new Dictionary<string, FacetCount>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in allCountries)
        {
            var cc = CountryLocalizationService.NormalizeCountryCode(item.CountryCode, item.Key);
            if (!IsXyuCountryCode(cc)) continue;

            if (byCode.TryGetValue(cc, out var existing))
            {
                existing.Count += item.Count;
            }
            else
            {
                byCode[cc] = new FacetCount
                {
                    Key = item.Key,
                    CountryCode = cc,
                    DisplayName = item.DisplayName,
                    Count = item.Count
                };
            }
        }

        var ordered = new List<FacetCount>(OrderedXyuCountryCodes.Length);
        foreach (var code in OrderedXyuCountryCodes)
        {
            if (byCode.TryGetValue(code, out var facet))
            {
                ordered.Add(facet);
            }
            else
            {
                var localized = CountryLocalizationService.GetLocalizedCountryName(code, code);
                ordered.Add(new FacetCount
                {
                    Key = localized,
                    CountryCode = code,
                    DisplayName = localized,
                    Count = 0
                });
            }
        }
        return ordered;
    }

    /// <summary>
    /// Builds the ordered list of all Balkan countries for the dedicated XY / Balkan card:
    /// Serbia, Montenegro, Bosnia and Herzegovina, Slovenia, North Macedonia, Croatia,
    /// Albania, Bulgaria, Greece, and Romania.
    /// </summary>
    public static List<FacetCount> BuildBalkanCountries(IReadOnlyList<FacetCount> allCountries)
    {
        var byCode = new Dictionary<string, FacetCount>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in allCountries)
        {
            var cc = CountryLocalizationService.NormalizeCountryCode(item.CountryCode, item.Key);
            if (!IsBalkanCountryCode(cc)) continue;

            if (byCode.TryGetValue(cc, out var existing))
            {
                existing.Count += item.Count;
            }
            else
            {
                byCode[cc] = new FacetCount
                {
                    Key = item.Key,
                    CountryCode = cc,
                    DisplayName = item.DisplayName,
                    Count = item.Count
                };
            }
        }

        var ordered = new List<FacetCount>(OrderedBalkanCountryCodes.Length);
        foreach (var code in OrderedBalkanCountryCodes)
        {
            if (byCode.TryGetValue(code, out var facet))
            {
                ordered.Add(facet);
            }
            else
            {
                var localized = CountryLocalizationService.GetLocalizedCountryName(code, code);
                ordered.Add(new FacetCount
                {
                    Key = localized,
                    CountryCode = code,
                    DisplayName = localized,
                    Count = 0
                });
            }
        }
        return ordered;
    }
}
