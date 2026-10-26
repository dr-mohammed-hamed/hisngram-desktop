//
// Copyright (c) PureGram Desktop Team 2026
// Distributed under GNU GPL v3.0
//

#nullable enable

using System;
using System.Collections.Generic;

namespace Telegram.PureGram.Cloud
{
    /// <summary>
    /// Utility for normalizing Telegram chat/channel IDs and public usernames
    /// across TDLib protocols, UI navigation, and Cloudflare D1 policies.
    /// </summary>
    public static class PureIdNormalizer
    {
        private const long ChannelPrefixOffset = 1000000000000L;

        /// <summary>
        /// Normalizes a username by trimming whitespace, stripping any leading '@',
        /// and converting to lowercase invariant culture.
        /// </summary>
        /// <param name="username">Raw username or handle.</param>
        /// <returns>Canonical username without '@', or empty string if null/empty.</returns>
        public static string NormalizeUsername(string? username)
        {
            if (string.IsNullOrWhiteSpace(username))
            {
                return string.Empty;
            }

            var trimmed = username.Trim();
            if (trimmed.StartsWith("@", StringComparison.Ordinal))
            {
                trimmed = trimmed.Substring(1);
            }

            return trimmed.Trim().ToLowerInvariant();
        }

        /// <summary>
        /// Converts any Telegram channel, supergroup, or basic chat ID to its canonical TDLib/D1 format.
        /// In TDLib: canonical channels and supergroups have negative IDs prefixed with -100 (e.g. -100xxxxxxxxxx).
        /// </summary>
        /// <param name="id">Raw numeric ID.</param>
        /// <param name="isChannel">True if the peer is known to be a channel or supergroup.</param>
        /// <returns>Canonical ID format matching Cloudflare D1 rules.</returns>
        public static long ToCanonicalChannelId(long id, bool isChannel = true)
        {
            if (id == 0)
            {
                return 0L;
            }

            if (id < 0)
            {
                var idStr = id.ToString();
                if (idStr.StartsWith("-100", StringComparison.Ordinal))
                {
                    return id;
                }

                return isChannel ? (-ChannelPrefixOffset + id) : id;
            }

            // id > 0
            return isChannel ? (-ChannelPrefixOffset - id) : -id;
        }

        /// <summary>
        /// Returns all possible lookup keys (string representations of IDs, stripped IDs, and usernames)
        /// to query in memory or local cache tables.
        /// </summary>
        /// <param name="chatId">Telegram chat ID.</param>
        /// <param name="username">Optional public username.</param>
        /// <returns>Sequence of candidate lookup keys.</returns>
        public static IEnumerable<string> GetLookupKeys(long chatId, string? username = null)
        {
            var yielded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // 1. Direct chatId representation
            if (chatId != 0)
            {
                var chatIdStr = chatId.ToString();
                if (yielded.Add(chatIdStr))
                {
                    yield return chatIdStr;
                }

                // 2. If chatId starts with "-100": stripped positive ID
                if (chatId != long.MinValue && chatIdStr.StartsWith("-100", StringComparison.Ordinal))
                {
                    var positiveStripped = Math.Abs(chatId) - ChannelPrefixOffset;
                    if (positiveStripped > 0)
                    {
                        var strippedStr = positiveStripped.ToString();
                        if (yielded.Add(strippedStr))
                        {
                            yield return strippedStr;
                        }
                    }
                }
            }

            // 3. Normalized username
            if (!string.IsNullOrWhiteSpace(username))
            {
                var normalized = NormalizeUsername(username);
                if (!string.IsNullOrEmpty(normalized) && yielded.Add(normalized))
                {
                    yield return normalized;
                }

                // 4. If original username had '@': also without '@'
                if (username.Contains("@"))
                {
                    var stripped = username.Replace("@", string.Empty).Trim().ToLowerInvariant();
                    if (!string.IsNullOrEmpty(stripped) && yielded.Add(stripped))
                    {
                        yield return stripped;
                    }
                }
            }
        }
    }
}
