//
// Copyright (c) PureGram Desktop Team 2026
// Distributed under GNU GPL v3.0
//

#nullable enable

using System;
using System.Text.RegularExpressions;

namespace Telegram.PureGram.Resources
{
    /// <summary>
    /// Normalizes legacy Unigram/PureGram brand names in dynamic TDLib language pack strings
    /// to HisnGram (حصن جرام for Arabic) without altering Telegram product names or URLs.
    /// </summary>
    public static class PureBrandNormalizer
    {
        private const string BrandEnglish = "HisnGram";
        private const string BrandArabic = "حصن جرام";

        private static readonly string[] ArabicLegacyVariants =
        {
            "يوني جرام",
            "يونيجرام",
            "يوني غرام",
            "يونيغرام",
            "بيور جرام",
            "بيورجرام",
            "بيور غرام",
            "بيورغرام"
        };

        private static readonly Regex LatinBrandRegex = new Regex(
            @"(https?://\S+)|\b(?:pure\s*gram|uni\s*gram)\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

        /// <summary>
        /// Normalizes a localized string value for the given key and language code.
        /// </summary>
        public static string Normalize(string key, string value, string? languageCode)
        {
            if (string.Equals(key, "AppName", StringComparison.Ordinal)
                || string.Equals(key, "AppDisplayName", StringComparison.Ordinal))
            {
                return IsArabic(languageCode) ? BrandArabic : BrandEnglish;
            }

            if (string.IsNullOrEmpty(value))
            {
                return value ?? string.Empty;
            }

            if (!ContainsAnyBrandToken(value))
            {
                return value;
            }

            string result = value;

            foreach (string variant in ArabicLegacyVariants)
            {
                if (result.IndexOf(variant, StringComparison.Ordinal) >= 0)
                {
                    result = result.Replace(variant, BrandArabic);
                }
            }

            string targetBrand = IsArabic(languageCode) ? BrandArabic : BrandEnglish;
            result = LatinBrandRegex.Replace(
                result,
                match => match.Groups[1].Success ? match.Value : targetBrand);

            return result;
        }

        private static bool IsArabic(string? languageCode)
        {
            return !string.IsNullOrEmpty(languageCode)
                && languageCode.StartsWith("ar", StringComparison.OrdinalIgnoreCase);
        }

        private static bool ContainsAnyBrandToken(string value)
        {
            return value.IndexOf("unigram", StringComparison.OrdinalIgnoreCase) >= 0
                || value.IndexOf("puregram", StringComparison.OrdinalIgnoreCase) >= 0
                || value.IndexOf("uni gram", StringComparison.OrdinalIgnoreCase) >= 0
                || value.IndexOf("pure gram", StringComparison.OrdinalIgnoreCase) >= 0
                || value.IndexOf("يوني", StringComparison.Ordinal) >= 0
                || value.IndexOf("بيور", StringComparison.Ordinal) >= 0;
        }
    }
}
