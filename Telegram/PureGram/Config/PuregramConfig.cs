//
// Copyright (c) PureGram Desktop Team 2026
// Distributed under GNU GPL v3.0
//

using System;

namespace Telegram.PureGram.Config
{
    /// <summary>
    /// Thread-safe configuration manager for PureGram Guard.
    /// Provides access to endpoint URLs, authentication headers, and runtime preferences.
    /// Supports unpackaged execution by safely falling back to in-memory state.
    /// </summary>
    public sealed class PuregramConfig
    {
        private static readonly Lazy<PuregramConfig> _instance = new(() => new PuregramConfig());

        public static PuregramConfig Instance => _instance.Value;

        private readonly object _lock = new();
        private string _cloudflareUrl = PuregramConstants.DEFAULT_CLOUDFLARE_URL;
        private string _supabaseUrl = PuregramConstants.DEFAULT_SUPABASE_URL;
        private string _cloudKey = LoadInitialCloudKey();
        private string _preferredProvider = "Auto-Gateway";
        private string _preferredModel = "qwen/qwen3.8-27b";

        private PuregramConfig() { }

        private static string LoadInitialCloudKey()
        {
            try
            {
                var settings = Windows.Storage.ApplicationData.Current?.LocalSettings;
                if (settings?.Values?.TryGetValue("Puregram_CloudKey", out var val) == true && val is string str && !string.IsNullOrWhiteSpace(str))
                {
                    return str.Trim();
                }
            }
            catch
            {
                // Unpackaged fallback: ApplicationData.Current throws InvalidOperationException without package identity
            }

            return Constants.CloudKey ?? string.Empty;
        }

        /// <summary>
        /// Base URL for the Cloudflare Guard API.
        /// </summary>
        public string CloudflareUrl
        {
            get { lock (_lock) { return _cloudflareUrl; } }
            set { lock (_lock) { _cloudflareUrl = string.IsNullOrWhiteSpace(value) ? PuregramConstants.DEFAULT_CLOUDFLARE_URL : value.TrimEnd('/'); } }
        }

        /// <summary>
        /// Base URL for the Supabase fallback API.
        /// </summary>
        public string SupabaseUrl
        {
            get { lock (_lock) { return _supabaseUrl; } }
            set { lock (_lock) { _supabaseUrl = string.IsNullOrWhiteSpace(value) ? PuregramConstants.DEFAULT_SUPABASE_URL : value.TrimEnd('/'); } }
        }

        /// <summary>
        /// Bearer authorization key for Cloudflare Worker Gateway.
        /// Persisted to ApplicationData.Current.LocalSettings when packaged, safely kept in memory when unpackaged.
        /// </summary>
        public string CloudKey
        {
            get { lock (_lock) { return _cloudKey; } }
            set
            {
                lock (_lock)
                {
                    _cloudKey = value?.Trim() ?? string.Empty;
                    try
                    {
                        var settings = Windows.Storage.ApplicationData.Current?.LocalSettings;
                        if (settings?.Values != null)
                        {
                            settings.Values["Puregram_CloudKey"] = _cloudKey;
                        }
                    }
                    catch
                    {
                        // Unpackaged fallback: safe in-memory storage without throwing InvalidOperationException
                    }
                }
            }
        }

        /// <summary>
        /// Preferred AI inspection provider.
        /// </summary>
        public string PreferredProvider
        {
            get { lock (_lock) { return _preferredProvider; } }
            set { lock (_lock) { _preferredProvider = string.IsNullOrWhiteSpace(value) ? "Auto-Gateway" : value.Trim(); } }
        }

        /// <summary>
        /// Preferred AI inspection model.
        /// </summary>
        public string PreferredModel
        {
            get { lock (_lock) { return _preferredModel; } }
            set { lock (_lock) { _preferredModel = string.IsNullOrWhiteSpace(value) ? "qwen/qwen3.8-27b" : value.Trim(); } }
        }
    }
}
