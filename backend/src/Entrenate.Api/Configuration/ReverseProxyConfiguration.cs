using System.Net;
using Microsoft.AspNetCore.HttpOverrides;
using ProxyNetwork = Microsoft.AspNetCore.HttpOverrides.IPNetwork;

namespace Entrenate.Api.Configuration
{
    public static class ReverseProxyConfiguration
    {
        public static IServiceCollection AddTrustedForwarding(
            this IServiceCollection services, IConfiguration configuration)
        {
            var section = configuration.GetSection("ReverseProxy");
            var proxies = section.GetSection("KnownProxies").Get<string[]>() ?? [];
            var networks = section.GetSection("KnownNetworks").Get<string[]>() ?? [];
            var forwardLimit = section.GetValue("ForwardLimit", 1);
            if (forwardLimit is < 1 or > 5)
                throw new InvalidOperationException("ReverseProxy:ForwardLimit must be between 1 and 5.");

            return services.Configure<ForwardedHeadersOptions>(options =>
            {
                options.KnownProxies.Clear();
                options.KnownNetworks.Clear();
                foreach (var proxy in proxies)
                {
                    if (!IPAddress.TryParse(proxy, out var address))
                        throw new InvalidOperationException("ReverseProxy:KnownProxies requires IP addresses.");
                    options.KnownProxies.Add(address);
                }
                foreach (var network in networks)
                {
                    if (!ProxyNetwork.TryParse(network, out var range) || range.PrefixLength == 0)
                        throw new InvalidOperationException("ReverseProxy:KnownNetworks requires explicit CIDR ranges.");
                    options.KnownNetworks.Add(range);
                }

                // An empty allowlist with forwarding enabled trusts every peer.
                options.ForwardedHeaders = proxies.Length == 0 && networks.Length == 0
                    ? ForwardedHeaders.None
                    : ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
                options.ForwardLimit = forwardLimit;
            });
        }
    }
}
