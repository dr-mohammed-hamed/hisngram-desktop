//
// Copyright (c) PureGram Desktop Team 2026
// Distributed under GNU GPL v3.0
//

using System;
using System.Net.Http;

namespace Telegram.PureGram.Cloud
{
    /// <summary>
    /// Provides a single, shared, thread-safe HttpClient instance across all cloud drivers
    /// preventing socket exhaustion and connection churn across UWP and Windows Desktop.
    /// </summary>
    public static class SharedCloudHttp
    {
        private static readonly Lazy<HttpClient> _lazyClient = new(() =>
        {
            var handler = new HttpClientHandler
            {
                AutomaticDecompression = System.Net.DecompressionMethods.GZip | System.Net.DecompressionMethods.Deflate
            };

            var client = new HttpClient(handler)
            {
                Timeout = TimeSpan.FromSeconds(30)
            };

            client.DefaultRequestHeaders.UserAgent.ParseAdd("PureGram-Desktop/1.0");
            return client;
        });

        public static HttpClient Client => _lazyClient.Value;
    }
}
