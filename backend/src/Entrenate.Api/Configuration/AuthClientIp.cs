using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;

namespace Entrenate.Api.Configuration
{
    internal sealed class AuthClientIp(IOptions<AuthRateLimitSettings> settings)
    {
        private const string ClientIpHeader = "X-Entrenate-Auth-Client";
        private const int SignatureLifetimeSeconds = 60;
        private readonly byte[]? _signingKey = settings.Value.ClientIpSigningKey is { } key
            ? Encoding.UTF8.GetBytes(key)
            : null;

        public string GetPartition(HttpContext context)
        {
            var address = ReadSignedAddress(context.Request) ?? context.Connection.RemoteIpAddress;
            if (address is null)
                return "ip:unknown";

            if (address.IsIPv4MappedToIPv6)
                address = address.MapToIPv4();

            if (address.AddressFamily == AddressFamily.InterNetworkV6)
            {
                var bytes = address.GetAddressBytes();
                Array.Clear(bytes, 8, 8);
                return $"ip:{new IPAddress(bytes)}/64";
            }

            return $"ip:{address}";
        }

        private IPAddress? ReadSignedAddress(HttpRequest request)
        {
            if (_signingKey is null || !request.Headers.TryGetValue(ClientIpHeader, out var values) ||
                values.Count != 1 || values[0] is not { Length: <= 160 } value)
                return null;

            var parts = value.Split(';');
            var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            if (parts.Length != 3 || parts[2].Length != 64 ||
                !long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var timestamp) ||
                timestamp < now - SignatureLifetimeSeconds || timestamp > now + SignatureLifetimeSeconds ||
                parts[0].Contains('%') || !IPAddress.TryParse(parts[0], out var address))
                return null;

            var payload = Encoding.UTF8.GetBytes($"{parts[1]}\n{request.Method}\n{request.Path}\n{parts[0]}");
            var expected = HMACSHA256.HashData(_signingKey, payload);
            Span<byte> signature = stackalloc byte[32];
            return Convert.FromHexString(parts[2], signature, out _, out _) == System.Buffers.OperationStatus.Done &&
                CryptographicOperations.FixedTimeEquals(signature, expected)
                ? address
                : null;
        }
    }
}
