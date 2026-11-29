using System;
using System.Collections.Concurrent;
using Entrenate.Application.Common.Interfaces;

namespace Entrenate.Infrastructure.Coach.LiveCoach
{
    public sealed class MemoryLiveCoachResponseCache(TimeProvider? timeProvider = null) : ILiveCoachResponseCache
    {
        private sealed record CachedEntry(string Text, DateTimeOffset ExpiresAtUtc);

        private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;
        private readonly ConcurrentDictionary<(string UserId, Guid ResponseId), CachedEntry> _cache = new();

        public void Set(string userId, Guid responseId, string text, TimeSpan ttl)
        {
            var expiresAtUtc = _timeProvider.GetUtcNow().Add(ttl);
            _cache[(userId, responseId)] = new CachedEntry(text, expiresAtUtc);
            PruneExpired(_timeProvider.GetUtcNow());
        }

        public bool TryGet(string userId, Guid responseId, out string? text)
        {
            text = null;
            var key = (userId, responseId);
            if (_cache.TryGetValue(key, out var entry))
            {
                if (_timeProvider.GetUtcNow() <= entry.ExpiresAtUtc)
                {
                    text = entry.Text;
                    return true;
                }

                _cache.TryRemove(new KeyValuePair<(string, Guid), CachedEntry>(key, entry));
            }

            return false;
        }

        internal void PruneExpired(DateTimeOffset now)
        {
            foreach (var kvp in _cache)
            {
                if (now > kvp.Value.ExpiresAtUtc)
                {
                    _cache.TryRemove(kvp);
                }
            }
        }
    }
}

