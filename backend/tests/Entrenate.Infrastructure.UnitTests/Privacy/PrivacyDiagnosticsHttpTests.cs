using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using Entrenate.Api.Configuration;
using Entrenate.Api.Controllers;
using Entrenate.Api.ExceptionHandling;
using Entrenate.Application;
using Entrenate.Application.Common.Exceptions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Entrenate.Infrastructure.UnitTests.Privacy;

public sealed class PrivacyDiagnosticsHttpTests
{
    [Fact]
    public async Task InvalidInputAndUnexpectedProviderFailuresDoNotExposeSensitiveData()
    {
        const string sensitive = "sample-private-value";
        var logs = new CapturingLogProvider();
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseKestrel(options => options.Listen(IPAddress.Loopback, 0));
        builder.Logging.ClearProviders();
        builder.Logging.AddFilter("Microsoft.AspNetCore", LogLevel.Warning);
        builder.Logging.AddProvider(logs);
        builder.Services.AddControllers().AddApplicationPart(typeof(AuthController).Assembly);
        builder.Services.AddApplication();
        builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
        builder.Services.AddProblemDetails();
        builder.AddPrivacySafeDiagnostics();

        await using var app = builder.Build();
        app.UseExceptionHandler();
        app.MapControllers();
        app.MapGet("/test/failure/{value}", (string value) =>
            Task.FromException<string>(new ExternalServiceException(value, new FormatException(value))));
        await app.StartAsync();
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };

        using var invalid = await client.PostAsJsonAsync("/api/auth/reset-password", new
        {
            email = "example@example.test",
            token = new Dictionary<string, int> { [sensitive] = 1 }
        });
        var validationBody = await invalid.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Contains("$.token", validationBody);
        Assert.DoesNotContain(sensitive, validationBody);
        Assert.DoesNotContain("System.String", validationBody);

        using var failed = await client.GetAsync($"/test/failure/{sensitive}");
        Assert.Equal(HttpStatusCode.BadGateway, failed.StatusCode);
        Assert.DoesNotContain(sensitive, await failed.Content.ReadAsStringAsync());
        Assert.Contains(logs.Entries, line =>
            line.Contains("/test/failure/{value}") && line.Contains("502") &&
            line.Contains("FormatException") && line.Contains("TraceId"));
        Assert.DoesNotContain(logs.Entries, line => line.Contains(sensitive));
    }

    private sealed class CapturingLogProvider : ILoggerProvider
    {
        public ConcurrentQueue<string> Entries { get; } = new();
        public ILogger CreateLogger(string categoryName) => new CapturingLogger(Entries);
        public void Dispose() { }
    }

    private sealed class CapturingLogger(ConcurrentQueue<string> entries) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel level, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
            => entries.Enqueue($"{formatter(state, exception)} {exception}");
    }
}
