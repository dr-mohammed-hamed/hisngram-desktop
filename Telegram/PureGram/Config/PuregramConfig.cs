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
        private string _cloudflareUrl = (Constants.CloudflareUrl ?? PuregramConstants.DEFAULT_CLOUDFLARE_URL).TrimEnd('/');
        private string _supabaseUrl = (Constants.SupabaseUrl ?? PuregramConstants.DEFAULT_SUPABASE_URL).TrimEnd('/');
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
                try
                {
                    var configPath = System.IO.Path.Combine(AppPaths.LocalPath, "puregram_key.cfg");
                    if (System.IO.File.Exists(configPath))
                    {
                        using (var stream = new System.IO.FileStream(configPath, System.IO.FileMode.Open, System.IO.FileAccess.Read, System.IO.FileShare.ReadWrite))
                        using (var reader = new System.IO.StreamReader(stream, System.Text.Encoding.UTF8))
                        {
                            var fileKey = reader.ReadToEnd()?.Trim();
                            if (!string.IsNullOrWhiteSpace(fileKey))
                            {
                                return fileKey;
                            }
                        }
                    }
                }
                catch { }
            }

            return Constants.CloudKey ?? string.Empty;
        }

        /// <summary>
        /// Base URL for the Cloudflare Guard API.
        /// </summary>
        public string CloudflareUrl
        {
            get { lock (_lock) { return _cloudflareUrl; } }
            set { lock (_lock) { _cloudflareUrl = string.IsNullOrWhiteSpace(value) ? (Constants.CloudflareUrl ?? PuregramConstants.DEFAULT_CLOUDFLARE_URL).TrimEnd('/') : value.TrimEnd('/'); } }
        }

        /// <summary>
        /// Base URL for the Supabase fallback API.
        /// </summary>
        public string SupabaseUrl
        {
            get { lock (_lock) { return _supabaseUrl; } }
            set { lock (_lock) { _supabaseUrl = string.IsNullOrWhiteSpace(value) ? (Constants.SupabaseUrl ?? PuregramConstants.DEFAULT_SUPABASE_URL).TrimEnd('/') : value.TrimEnd('/'); } }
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
                        // Unpackaged fallback: persist to local config file in AppPaths.LocalPath
                        try
                        {
                            var localPath = AppPaths.LocalPath;
                            if (!System.IO.Directory.Exists(localPath))
                            {
                                System.IO.Directory.CreateDirectory(localPath);
                            }

                            var configPath = System.IO.Path.Combine(localPath, "puregram_key.cfg");
                            var tempPath = configPath + ".tmp";
                            using (var stream = new System.IO.FileStream(tempPath, System.IO.FileMode.Create, System.IO.FileAccess.Write, System.IO.FileShare.ReadWrite))
                            using (var writer = new System.IO.StreamWriter(stream, System.Text.Encoding.UTF8))
                            {
                                writer.Write(_cloudKey);
                            }

                            System.IO.File.Copy(tempPath, configPath, true);
                            try { System.IO.File.Delete(tempPath); } catch { }
                        }
                        catch { }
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
