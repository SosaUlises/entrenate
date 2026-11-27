using System;

namespace Entrenate.Application.Common.Interfaces
{
    public interface ILiveCoachResponseCache
    {
        void Set(string userId, Guid responseId, string text, TimeSpan ttl);

        bool TryGet(string userId, Guid responseId, out string? text);
    }
}

