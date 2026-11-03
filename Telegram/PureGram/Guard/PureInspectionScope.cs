//
// Copyright (c) PureGram Desktop Team 2026
// Distributed under GNU GPL v3.0
//

#nullable enable

using System;
using System.Threading;

namespace Telegram.PureGram.Guard
{
    /// <summary>
    /// Thread-safe, asynchronous execution-context scope that permits internal AI harvesters
    /// to fetch messages and thumbnails under a strict 15-second maximum safety timeout.
    /// Eliminates global bypass windows and prevents UI ViewModel message leakage.
    /// </summary>
    public sealed class PureInspectionScope : IDisposable
    {
        public const int DEFAULT_TIMEOUT_MS = 15000;
        public const int MAX_TIMEOUT_MS = 15000; // Hard safety cap

        private sealed class ScopeState
        {
            public long CanonicalId { get; }
            public long ExpirationUtcMs { get; }

            public ScopeState(long canonicalId, long expirationUtcMs)
            {
                CanonicalId = canonicalId;
                ExpirationUtcMs = expirationUtcMs;
            }

            public bool IsValid(long canonicalId)
            {
                return CanonicalId == canonicalId && DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() < ExpirationUtcMs;
            }
        }

        private static readonly AsyncLocal<ScopeState?> _currentScope = new();
        private readonly ScopeState? _previousScope;
        private bool _disposed;

        private PureInspectionScope(long canonicalId, int durationMs)
        {
            var clampedDuration = Math.Clamp(durationMs, 1000, MAX_TIMEOUT_MS);
            var expiration = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + clampedDuration;
            _previousScope = _currentScope.Value;
            _currentScope.Value = new ScopeState(canonicalId, expiration);
        }

        /// <summary>
        /// Begins an active inspection scope for the specified canonical entity ID.
        /// Must be used with using pattern to guarantee disposal.
        /// </summary>
        public static PureInspectionScope Begin(long canonicalId, int durationMs = DEFAULT_TIMEOUT_MS)
        {
            return new PureInspectionScope(canonicalId, durationMs);
        }

        /// <summary>
        /// Verifies whether the calling async execution context is actively authorized
        /// to query TDLib on behalf of the AI Harvester for the given canonical ID.
        /// </summary>
        public static bool IsActive(long canonicalId)
        {
            if (canonicalId == 0)
            {
                return false;
            }

            var state = _currentScope.Value;
            if (state == null)
            {
                return false;
            }

            if (DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() >= state.ExpirationUtcMs)
            {
                _currentScope.Value = null;
                return false;
            }

            return state.CanonicalId == canonicalId;
        }

        /// <summary>
        /// Returns the canonical ID currently authorized in this execution context, or 0 if none.
        /// </summary>
        public static long CurrentAuthorizedId
        {
            get
            {
                var state = _currentScope.Value;
                if (state != null && state.ExpirationUtcMs > DateTimeOffset.UtcNow.ToUnixTimeMilliseconds())
                {
                    return state.CanonicalId;
                }

                return 0;
            }
        }

        public void Dispose()
        {
            if (!_disposed)
            {
                _disposed = true;
                _currentScope.Value = _previousScope;
            }
        }
    }
}
