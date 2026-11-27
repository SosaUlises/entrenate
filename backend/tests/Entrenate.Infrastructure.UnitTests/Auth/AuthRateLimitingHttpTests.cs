using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Entrenate.Api.Configuration;
using Entrenate.Api.Controllers;
using Entrenate.Api.ExceptionHandling;
using Entrenate.Api.Services;
using Entrenate.Application;
using Entrenate.Application.Auth.DTOs;
using Entrenate.Application.Common.Interfaces;
using Entrenate.Application.Common.Settings;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Xunit;

namespace Entrenate.Infrastructure.UnitTests.Auth;

public sealed class AuthRateLimitingHttpTests
{
    private static readonly string SigningKey = Guid.NewGuid().ToString("N");
    private const string LoginPath = "/api/auth/login";
    private const string ForgotPath = "/api/auth/forgot-password";
    private const string ChangePath = "/api/auth/change-password";
    private const string KnownEmail = "known@example.test";
    private static readonly object LoginBody = new { email = KnownEmail, password = "Testing123" };

    [Fact]
    public async Task LoginExhaustsOnlyItsOwnPolicyAndRecoversAfterTheWindow()
    {
        await using var host = await StartAsync(new Dictionary<string, string?>
        {
            ["AuthRateLimiting:Login:PermitLimit"] = "2",
            ["AuthRateLimiting:Login:WindowSeconds"] = "2"
        });

        Assert.Equal(HttpStatusCode.OK, (await host.Client.PostAsJsonAsync(LoginPath, LoginBody)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await host.Client.PostAsJsonAsync(LoginPath, LoginBody)).StatusCode);
        using var rejected = await host.Client.PostAsJsonAsync(LoginPath, LoginBody);
        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
        Assert.Equal("application/problem+json", rejected.Content.Headers.ContentType?.MediaType);
        Assert.NotNull(rejected.Headers.RetryAfter?.Delta);
        var problem = await rejected.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal(429, problem?.Status);
        Assert.Equal("Demasiados intentos", problem?.Title);
        Assert.Equal(2, host.Identity.LoginCount);
        Assert.Equal(HttpStatusCode.OK,
            (await host.Client.PostAsJsonAsync(ForgotPath, new { email = KnownEmail })).StatusCode);

        var wait = Stopwatch.StartNew();
        while (wait.Elapsed < TimeSpan.FromSeconds(8))
        {
            await Task.Delay(100);
            using var retry = await host.Client.PostAsJsonAsync(LoginPath, LoginBody);
            if (retry.StatusCode == HttpStatusCode.OK)
                break;
            Assert.Equal(HttpStatusCode.TooManyRequests, retry.StatusCode);
        }
        Assert.Equal(3, host.Identity.LoginCount);
    }

    [Fact]
    public async Task IgnoresUntrustedForwardingAndInvalidSignaturesButSeparatesSignedClients()
    {
        await using var host = await StartAsync(new Dictionary<string, string?>
        {
            ["ReverseProxy:KnownProxies:0"] = "127.0.0.2",
            ["AuthRateLimiting:ClientIpSigningKey"] = SigningKey
        });

        Assert.Equal(HttpStatusCode.OK, await LoginAsync(host.Client));
        Assert.Equal(HttpStatusCode.TooManyRequests,
            await LoginAsync(host.Client, forwardedIp: "192.0.2.1"));
        Assert.Equal(HttpStatusCode.TooManyRequests,
            await LoginAsync(host.Client, signedClient: Sign("192.0.2.2", path: ForgotPath)));
        Assert.Equal(HttpStatusCode.TooManyRequests,
            await LoginAsync(host.Client, signedClient: Sign("192.0.2.2").Replace("192.0.2.2", "192.0.2.3")));
        Assert.Equal(HttpStatusCode.TooManyRequests,
            await LoginAsync(host.Client, signedClient: Sign("192.0.2.2", ageSeconds: 120)));
        Assert.Equal(HttpStatusCode.OK,
            await LoginAsync(host.Client, signedClient: Sign("192.0.2.2")));
        Assert.Equal(HttpStatusCode.OK,
            await LoginAsync(host.Client, signedClient: Sign("192.0.2.3")));
        Assert.Equal(HttpStatusCode.TooManyRequests,
            await LoginAsync(host.Client, signedClient: Sign("192.0.2.2")));
        Assert.Equal(HttpStatusCode.OK,
            await LoginAsync(host.Client, signedClient: Sign("2001:db8::1")));
        Assert.Equal(HttpStatusCode.TooManyRequests,
            await LoginAsync(host.Client, signedClient: Sign("2001:db8::2")));
        Assert.Equal(4, host.Identity.LoginCount);
    }

    [Fact]
    public async Task RegisterAndResetEachHaveTheirOwnBudget()
    {
        await using var host = await StartAsync(new Dictionary<string, string?>
        {
            ["AuthRateLimiting:Register:PermitLimit"] = "1",
            ["AuthRateLimiting:ResetPassword:PermitLimit"] = "1"
        });

        const string registerPath = "/api/auth/register";
        var register = new { nombre = "Tester", email = KnownEmail, password = "Testing123" };
        Assert.Equal(HttpStatusCode.OK, (await host.Client.PostAsJsonAsync(registerPath, register)).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await host.Client.PostAsJsonAsync(registerPath, register)).StatusCode);

        const string resetPath = "/api/auth/reset-password";
        var reset = new { email = KnownEmail, token = "test-token", newPassword = "Testing456" };
        Assert.Equal(HttpStatusCode.OK, (await host.Client.PostAsJsonAsync(resetPath, reset)).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await host.Client.PostAsJsonAsync(resetPath, reset)).StatusCode);
        Assert.Equal(1, host.Identity.RegisterCount);
        Assert.Equal(1, host.Identity.ResetCount);
    }

    [Fact]
    public async Task RecognizesForwardingFromAnExplicitlyTrustedPeer()
    {
        await using var host = await StartAsync(new Dictionary<string, string?>
        {
            ["ReverseProxy:KnownProxies:0"] = "127.0.0.1"
        });

        Assert.Equal(HttpStatusCode.OK, await LoginAsync(host.Client, forwardedIp: "192.0.2.1"));
        Assert.Equal(HttpStatusCode.OK, await LoginAsync(host.Client, forwardedIp: "192.0.2.2"));
        Assert.Equal(HttpStatusCode.TooManyRequests,
            await LoginAsync(host.Client, forwardedIp: "192.0.2.3, 192.0.2.1"));
    }

    [Fact]
    public async Task ChangePasswordPartitionsByAuthenticatedUserOnSharedIp()
    {
        await using var host = await StartAsync();

        Assert.Equal(HttpStatusCode.Unauthorized, await ChangePasswordAsync(host.Client, null));
        Assert.Equal(HttpStatusCode.NoContent, await ChangePasswordAsync(host.Client, "test-user-a"));
        Assert.Equal(HttpStatusCode.TooManyRequests, await ChangePasswordAsync(host.Client, "test-user-a"));
        Assert.Equal(HttpStatusCode.NoContent, await ChangePasswordAsync(host.Client, "test-user-b"));
        Assert.Equal(2, host.Identity.ChangeCount);
    }

    [Fact]
    public async Task ForgotPasswordPreservesGenericResponseAndRejectsBeforeEmailWork()
    {
        await using var host = await StartAsync(new Dictionary<string, string?>
        {
            ["AuthRateLimiting:ForgotPassword:PermitLimit"] = "3"
        });

        using var unknown = await host.Client.PostAsJsonAsync(ForgotPath, new { email = "unknown@example.test" });
        using var known = await host.Client.PostAsJsonAsync(ForgotPath, new { email = KnownEmail });
        using var deliveryFailure = await host.Client.PostAsJsonAsync(ForgotPath, new { email = "delivery-error@example.test" });
        using var rejected = await host.Client.PostAsJsonAsync(ForgotPath, new { email = KnownEmail });

        Assert.Equal(HttpStatusCode.OK, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.OK, known.StatusCode);
        Assert.Equal(HttpStatusCode.OK, deliveryFailure.StatusCode);
        Assert.Equal(await unknown.Content.ReadAsStringAsync(), await known.Content.ReadAsStringAsync());
        Assert.Equal(await unknown.Content.ReadAsStringAsync(), await deliveryFailure.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
        Assert.Equal(3, host.Identity.ResetTokenCount);
        Assert.Equal(2, host.Email.SendCount);
    }

    private static async Task<HttpStatusCode> LoginAsync(
        HttpClient client, string? forwardedIp = null, string? signedClient = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, LoginPath) { Content = JsonContent.Create(LoginBody) };
        if (forwardedIp is not null)
            request.Headers.Add("X-Forwarded-For", forwardedIp);
        if (signedClient is not null)
            request.Headers.Add("X-Entrenate-Auth-Client", signedClient);
        using var response = await client.SendAsync(request);
        return response.StatusCode;
    }

    private static async Task<HttpStatusCode> ChangePasswordAsync(HttpClient client, string? identity)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, ChangePath)
        {
            Content = JsonContent.Create(new { currentPassword = "Testing123", newPassword = "Testing456" })
        };
        if (identity is not null)
            request.Headers.Add("X-Test-Identity", identity);
        using var response = await client.SendAsync(request);
        return response.StatusCode;
    }

    private static string Sign(string address, string path = LoginPath, int ageSeconds = 0)
    {
        var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds() - ageSeconds;
        var signature = HMACSHA256.HashData(Encoding.UTF8.GetBytes(SigningKey),
            Encoding.UTF8.GetBytes($"{timestamp}\nPOST\n{path}\n{address}"));
        return $"{address};{timestamp};{Convert.ToHexString(signature)}";
    }

    private static async Task<TestHost> StartAsync(Dictionary<string, string?>? overrides = null)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseKestrel(options => options.Listen(IPAddress.Loopback, 0));
        builder.Configuration["AuthRateLimiting:Login:PermitLimit"] = "1";
        builder.Configuration["AuthRateLimiting:ChangePassword:PermitLimit"] = "1";
        foreach (var (key, value) in overrides ?? [])
            builder.Configuration[key] = value;

        var identity = new TestIdentity();
        var email = new TestEmail();
        builder.Services.AddSingleton<IIdentityService>(identity);
        builder.Services.AddSingleton<IEmailService>(email);
        builder.Services.AddSingleton<ITokenService, TestTokens>();
        builder.Services.Configure<FrontendSettings>(options => options.BaseUrl = "https://frontend.example.test");
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped<ICurrentUserService, CurrentUserService>();
        builder.Services.AddApplication();
        builder.Services.AddTrustedForwarding(builder.Configuration);
        builder.Services.AddAuthRateLimiting(builder.Configuration);
        builder.Services.AddControllers().AddApplicationPart(typeof(AuthController).Assembly);
        builder.Services.AddAuthentication("test").AddScheme<AuthenticationSchemeOptions, TestAuthentication>("test", _ => { });
        builder.Services.AddAuthorization();
        builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
        builder.Services.AddProblemDetails();

        var app = builder.Build();
        app.UseExceptionHandler();
        app.UseForwardedHeaders();
        app.UseRouting();
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseRateLimiter();
        app.MapControllers();
        await app.StartAsync();
        return new TestHost(app, new HttpClient { BaseAddress = new Uri(app.Urls.Single()) }, identity, email);
    }

    private sealed record TestHost(WebApplication App, HttpClient Client, TestIdentity Identity, TestEmail Email)
        : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            Client.Dispose();
            await App.DisposeAsync();
        }
    }

    private sealed class TestAuthentication(
        IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue("X-Test-Identity", out var identity))
                return Task.FromResult(AuthenticateResult.NoResult());

            var principal = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, identity.ToString())], Scheme.Name));
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name)));
        }
    }

    private sealed class TestIdentity : IIdentityService
    {
        public int LoginCount { get; private set; }
        public int ResetTokenCount { get; private set; }
        public int ChangeCount { get; private set; }
        public int RegisterCount { get; private set; }
        public int ResetCount { get; private set; }

        public Task<string?> ValidateCredentialsAsync(string email, string password, CancellationToken cancellationToken)
        {
            LoginCount++;
            return Task.FromResult<string?>("test-user");
        }

        public Task<string?> GeneratePasswordResetTokenAsync(string email, CancellationToken cancellationToken)
        {
            ResetTokenCount++;
            return Task.FromResult(email == "unknown@example.test" ? null : "test-token");
        }

        public Task ChangePasswordAsync(string userId, string currentPassword, string newPassword, CancellationToken cancellationToken)
        {
            ChangeCount++;
            return Task.CompletedTask;
        }

        public Task<string> CreateUserAsync(string nombre, string email, string password, CancellationToken cancellationToken)
        {
            RegisterCount++;
            return Task.FromResult("test-user");
        }

        public Task<CurrentUserDto?> GetUserByIdAsync(string userId, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task ResetPasswordAsync(string email, string token, string newPassword, CancellationToken cancellationToken)
        {
            ResetCount++;
            return Task.CompletedTask;
        }
    }

    private sealed class TestEmail : IEmailService
    {
        public int SendCount { get; private set; }

        public Task SendAsync(string toEmail, string subject, string htmlBody, CancellationToken cancellationToken)
        {
            SendCount++;
            return toEmail == "delivery-error@example.test"
                ? Task.FromException(new HttpRequestException("Simulated delivery failure."))
                : Task.CompletedTask;
        }
    }

    private sealed class TestTokens : ITokenService
    {
        public string GenerateToken(string userId, string email) => "test-token";
    }
}
