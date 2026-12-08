using Entrenate.Application.Coach.GlobalCoach.Context;
using Entrenate.Application.Coach.GlobalCoach.Model;
using Entrenate.Application.Coach.GlobalCoach.Persistence;
using Entrenate.Application.Coach.GlobalCoach.Proposals;
using Entrenate.Application.Coach.GlobalCoach.Voice;
using Entrenate.Application.Coach.LiveCoach.Actions;
using Entrenate.Application.Coach.LiveCoach.Clarifications;
using Entrenate.Application.Coach.LiveCoach.Conversation;
using Entrenate.Application.Common.Interfaces;
using Entrenate.Application.Common.Settings;
using Entrenate.Application.Common.Voice;
using Entrenate.Infrastructure.Authentication;
using Entrenate.Infrastructure.Coach.Conversation;
using Entrenate.Infrastructure.Coach.GlobalCoach;
using Entrenate.Infrastructure.Coach.LiveCoach;
using Entrenate.Infrastructure.Coach.Voice;
using Entrenate.Infrastructure.Email;
using Entrenate.Infrastructure.Identity;
using Entrenate.Infrastructure.Persistence;
using Entrenate.Infrastructure.Persistence.Repositories;
using Entrenate.Infrastructure.Persistence.Seed;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;
using Npgsql;
using System.Net.Http.Headers;
using Entrenate.Infrastructure.Coach.Protection;
using System.Text;


namespace Entrenate.Infrastructure
{
    public static class DependencyInjection
    {
        public static IServiceCollection AddInfrastructure(
            this IServiceCollection services,
            IConfiguration configuration,
            IHostEnvironment environment)
        {
            // PostgreSQL
            var connectionString =
                configuration.GetConnectionString("PostgreConnectionString")
                ?? throw new InvalidOperationException(
                    "No se encontró la connection string PostgreConnectionString.");

            ValidateDatabaseTransport(
                connectionString,
                environment);

            services.AddDbContext<EntrenateDbContext>(options =>
            {
                options.UseNpgsql(connectionString);
            });


            // Data Protection
            var dataProtection = services
                .AddDataProtection()
                .SetApplicationName("Entrenate");
            var dataProtectionKeysPath =
                configuration["DataProtection:KeysPath"];

            if (!string.IsNullOrWhiteSpace(dataProtectionKeysPath))
            {
                if (environment.IsProduction() &&
                    !Path.IsPathFullyQualified(dataProtectionKeysPath))
                {
                    throw new InvalidOperationException(
                        "DataProtection:KeysPath debe ser una ruta absoluta " +
                        "en Production.");
                }

                Directory.CreateDirectory(dataProtectionKeysPath);
                dataProtection.PersistKeysToFileSystem(
                    new DirectoryInfo(dataProtectionKeysPath));
            }


            // ASP.NET Core Identity
            services
                .AddIdentityCore<ApplicationUser>(options =>
                {
                    options.User.RequireUniqueEmail = true;

                    options.Password.RequiredLength = 8;
                    options.Password.RequireDigit = true;
                    options.Password.RequireLowercase = true;
                    options.Password.RequireUppercase = true;
                    options.Password.RequireNonAlphanumeric = false;
                })
                .AddRoles<IdentityRole>()
                .AddEntityFrameworkStores<EntrenateDbContext>()
                .AddDefaultTokenProviders();


            // JWT Settings
            services
                .AddOptions<JwtSettings>()
                .Bind(configuration.GetSection("Jwt"))
                .Validate(
                    settings =>
                        Encoding.UTF8.GetByteCount(settings.Key) >= 32,
                    "Jwt:Key debe tener al menos 32 bytes.")
                .Validate(
                    settings =>
                        !string.IsNullOrWhiteSpace(settings.Issuer),
                    "Jwt:Issuer es obligatorio.")
                .Validate(
                    settings =>
                        !string.IsNullOrWhiteSpace(settings.Audience),
                    "Jwt:Audience es obligatorio.")
                .Validate(
                    settings =>
                        settings.ExpirationMinutes is > 0 and <= 1440,
                    "Jwt:ExpirationMinutes debe estar entre 1 y 1440.")
                .ValidateOnStart();

            var jwtSettings = configuration.GetSection("Jwt");

            var jwtKey = jwtSettings["Key"]
                ?? throw new InvalidOperationException(
                    "No se encontró la configuración Jwt:Key.");

            var jwtIssuer = jwtSettings["Issuer"]
                ?? throw new InvalidOperationException(
                    "No se encontró la configuración Jwt:Issuer.");

            var jwtAudience = jwtSettings["Audience"]
                ?? throw new InvalidOperationException(
                    "No se encontró la configuración Jwt:Audience.");


            // JWT Authentication
            services
                .AddAuthentication(options =>
                {
                    options.DefaultAuthenticateScheme =
                        JwtBearerDefaults.AuthenticationScheme;

                    options.DefaultChallengeScheme =
                        JwtBearerDefaults.AuthenticationScheme;
                })
                .AddJwtBearer(options =>
                {
                    options.TokenValidationParameters =
                        new TokenValidationParameters
                        {
                            ValidateIssuer = true,
                            ValidateAudience = true,
                            ValidateLifetime = true,
                            ValidateIssuerSigningKey = true,

                            ValidIssuer = jwtIssuer,
                            ValidAudience = jwtAudience,

                            IssuerSigningKey =
                                new SymmetricSecurityKey(
                                    Encoding.UTF8.GetBytes(jwtKey)),

                            ClockSkew = TimeSpan.Zero
                        };
                });

            // Email Brevo
            services
                .AddOptions<EmailSettings>()
                .Bind(configuration.GetSection("Email"))
                .Validate(
                    settings =>
                        !string.IsNullOrWhiteSpace(settings.ApiKey),
                    "Email:ApiKey es obligatorio.")
                .Validate(
                    settings =>
                        !string.IsNullOrWhiteSpace(settings.FromEmail),
                    "Email:FromEmail es obligatorio.")
                .Validate(
                    settings =>
                        !string.IsNullOrWhiteSpace(settings.FromName),
                    "Email:FromName es obligatorio.")
                .ValidateOnStart();

            // Frontend
            services
                .AddOptions<FrontendSettings>()
                .Bind(configuration.GetSection("Frontend"))
                .Validate(
                    settings => !string.IsNullOrWhiteSpace(settings.BaseUrl),
                    "Frontend:BaseUrl es obligatorio.")
                .ValidateOnStart();

            // Global Coach Context Options
            services
                .AddOptions<GlobalCoachContextOptions>()
                .Bind(configuration.GetSection(GlobalCoachContextOptions.SectionName))
                .Validate(
                    settings => GlobalCoachContextOptions.Validate(settings).Count == 0,
                    "La configuración de GlobalCoachContext contiene valores fuera de rango.")
                .ValidateOnStart();

            // Global Coach Conversation Persistence Options
            services
                .AddOptions<GlobalCoachPersistenceOptions>()
                .Bind(configuration.GetSection(GlobalCoachPersistenceOptions.SectionName))
                .Validate(
                    settings => GlobalCoachPersistenceOptions.Validate(settings).Count == 0,
                    "La configuración de GlobalCoachPersistence contiene valores fuera de rango.")
                .ValidateOnStart();

            // Global Coach Model Options (03.B.3)
            services
                .AddOptions<GlobalCoachModelOptions>()
                .Bind(configuration.GetSection(GlobalCoachModelOptions.SectionName))
                .Validate(
                    settings => GlobalCoachModelOptions.Validate(settings).Count == 0,
                    "La configuración de GlobalCoachModel contiene valores fuera de rango.")
                .ValidateOnStart();

            // Global Coach Voice Options (03.D.1 — disabled by default)
            services
                .AddOptions<GlobalCoachVoiceOptions>()
                .Bind(configuration.GetSection(GlobalCoachVoiceOptions.SectionName))
                .Validate(
                    settings => GlobalCoachVoiceOptions.Validate(settings).Count == 0,
                    "La configuración de GlobalCoachVoice contiene valores fuera de rango.")
                .ValidateOnStart();

            // Groq Coach Conversation
            services
                .AddOptions<GroqSettings>()
                .Bind(configuration.GetSection("Groq"))
                .Validate(
                    settings =>
                        Uri.TryCreate(
                            settings.BaseUrl,
                            UriKind.Absolute,
                            out var baseUri) &&
                        baseUri.Scheme == Uri.UriSchemeHttps,
                    "Groq:BaseUrl debe ser una URL HTTPS absoluta.")
                .Validate(
                    settings => !string.IsNullOrWhiteSpace(settings.Model),
                    "Groq:Model es obligatorio.")
                .Validate(
                    settings => settings.MaxOutputTokens is > 0 and <= 4096,
                    "Groq:MaxOutputTokens debe estar entre 1 y 4096.")
                .Validate(
                    settings => settings.TimeoutSeconds is > 0 and <= 300,
                    "Groq:TimeoutSeconds debe estar entre 1 y 300.")
                .Validate(
                    settings => !string.IsNullOrWhiteSpace(settings.ApiKey),
                    "Groq:ApiKey es obligatorio.");

            // Authorization
            services.AddAuthorization();


            // Infrastructure Services
            services.AddScoped<ITokenService, TokenService>();
            services.AddScoped<IIdentityService, IdentityService>();
            services.AddHttpClient<IEmailService, BrevoEmailService>()
                .RedactLoggedHeaders(_ => true);
            services.AddAiProviderProtection(configuration);
            services.AddHttpClient<
                ICoachConversationProvider,
                GroqCoachConversationProvider>((serviceProvider, client) =>
                {
                    var settings = serviceProvider
                        .GetRequiredService<
                            Microsoft.Extensions.Options.IOptions<GroqSettings>>()
                        .Value;

                    client.BaseAddress = new Uri(
                        settings.BaseUrl.TrimEnd('/') + "/");
                    client.Timeout = TimeSpan.FromSeconds(
                        settings.TimeoutSeconds);
                    client.DefaultRequestHeaders.Authorization =
                        new AuthenticationHeaderValue(
                            "Bearer",
                            settings.ApiKey);
                }).ProtectAiProvider(AiProviderOperation.Conversation);
            services.AddHttpClient<
                IGlobalCoachModelProvider,
                GroqGlobalCoachModelProvider>((serviceProvider, client) =>
                {
                    var settings = serviceProvider
                        .GetRequiredService<
                            Microsoft.Extensions.Options.IOptions<GroqSettings>>()
                        .Value;

                    client.BaseAddress = new Uri(
                        settings.BaseUrl.TrimEnd('/') + "/");
                    client.Timeout = TimeSpan.FromSeconds(
                        Math.Max(settings.TimeoutSeconds, 35));
                    client.DefaultRequestHeaders.Authorization =
                        new AuthenticationHeaderValue(
                            "Bearer",
                            settings.ApiKey);
                }).ProtectAiProvider(AiProviderOperation.Conversation);
            services.AddHttpClient<
                ISpeechToTextProvider,
                GroqSpeechToTextProvider>((serviceProvider, client) =>
                {
                    var settings = serviceProvider
                        .GetRequiredService<
                            Microsoft.Extensions.Options.IOptions<GroqSettings>>()
                        .Value;

                    client.BaseAddress = new Uri(
                        settings.BaseUrl.TrimEnd('/') + "/");
                    // Per-request timeout CTS governs Live Coach (10s) vs Global Voice (12s) cleanly.
                    client.Timeout = Timeout.InfiniteTimeSpan;
                    client.DefaultRequestHeaders.Authorization =
                        new AuthenticationHeaderValue(
                            "Bearer",
                            settings.ApiKey);
                }).ProtectAiProvider(AiProviderOperation.SpeechToText);
            services.AddScoped<ILiveCoachSpeechToText>(sp => new GroqLiveCoachSpeechToTextAdapter(
                sp.GetRequiredService<ISpeechToTextProvider>(),
                sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<GroqSettings>>()));

            services.AddOptions<ElevenLabsSettings>()
                .Bind(configuration.GetSection("ElevenLabs"))
                .PostConfigure(settings =>
                {
                    if (string.IsNullOrWhiteSpace(settings.ApiKey))
                    {
                        settings.ApiKey = configuration["ElevenLabs:ApiKey"]
                            ?? configuration["ElevenLabs__ApiKey"]
                            ?? configuration["ELEVENLABS_API_KEY"]
                            ?? configuration["ElevenLabsApiKey"]
                            ?? string.Empty;
                    }

                    if (string.IsNullOrWhiteSpace(settings.BaseUrl))
                    {
                        settings.BaseUrl = "https://api.elevenlabs.io/v1/";
                    }

                    if (string.IsNullOrWhiteSpace(settings.VoiceId))
                    {
                        settings.VoiceId = configuration["ElevenLabs:VoiceId"]
                            ?? configuration["ElevenLabs__VoiceId"]
                            ?? configuration["ELEVENLABS_VOICE_ID"]
                            ?? "21m00Tcm4TlvDq8ikWAM";
                    }

                    if (string.IsNullOrWhiteSpace(settings.ModelId))
                    {
                        settings.ModelId = "eleven_multilingual_v2";
                    }
                });

            services.AddHttpClient<
                ITextToSpeechProvider,
                ElevenLabsTextToSpeechProvider>((serviceProvider, client) =>
                {
                    var settings = serviceProvider
                        .GetRequiredService<
                            Microsoft.Extensions.Options.IOptions<ElevenLabsSettings>>()
                        .Value;

                    var baseUrl = string.IsNullOrWhiteSpace(settings.BaseUrl)
                        ? "https://api.elevenlabs.io/v1/"
                        : settings.BaseUrl;

                    client.BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/");
                    // Per-request timeout CTS governs Live Coach vs Global Voice cleanly.
                    client.Timeout = Timeout.InfiniteTimeSpan;
                }).ProtectAiProvider(AiProviderOperation.TextToSpeech);
            services.AddScoped<ILiveCoachTextToSpeech>(sp => new ElevenLabsLiveCoachTextToSpeechAdapter(
                sp.GetRequiredService<ITextToSpeechProvider>(),
                sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<ElevenLabsSettings>>()));

            services.AddScoped<DatabaseSeeder>();

            services.AddScoped<ITrainingProfileRepository,TrainingProfileRepository>();
            services.AddScoped<IEquipmentRepository, EquipmentRepository>();
            services.AddScoped<IExerciseRepository, ExerciseRepository>();
            services.AddScoped<IRoutineRepository, RoutineRepository>();
            services.AddScoped<ITrainingSessionRepository, TrainingSessionRepository>();
            services.AddOptions<GlobalCoachProposalOptions>()
                .Bind(configuration.GetSection(GlobalCoachProposalOptions.SectionName))
                .ValidateDataAnnotations()
                .ValidateOnStart();

            services.AddScoped<IGlobalCoachContextReadStore, GlobalCoachContextReadStore>();
            services.AddScoped<IGlobalCoachConversationStore, GlobalCoachConversationStore>();
            services.AddScoped<IGlobalCoachProposalStore, GlobalCoachProposalStore>();
            services.AddSingleton<MemoryLiveCoachResponseCache>();
            services.AddSingleton<ILiveCoachResponseCache>(services => services.GetRequiredService<MemoryLiveCoachResponseCache>());
            services.AddSingleton<MemoryLiveCoachPendingActionStore>();
            services.AddSingleton<ILiveCoachPendingActionStore>(services => services.GetRequiredService<MemoryLiveCoachPendingActionStore>());
            services.AddSingleton<MemoryLiveCoachClarificationStore>();
            services.AddSingleton<ILiveCoachClarificationStore>(services => services.GetRequiredService<MemoryLiveCoachClarificationStore>());
            services.AddSingleton<MemoryLiveCoachSessionConversationStore>();
            services.AddSingleton<ILiveCoachSessionConversationStore>(services => services.GetRequiredService<MemoryLiveCoachSessionConversationStore>());
            services.AddHostedService<LiveCoachExpiredEntryCleanup>();
            services.AddHostedService<GlobalCoachRetentionCleanupService>();



            return services;
        }

        private static void ValidateDatabaseTransport(
            string connectionString,
            IHostEnvironment environment)
        {
            if (!environment.IsProduction())
            {
                return;
            }

            NpgsqlConnectionStringBuilder builder;

            try
            {
                builder = new NpgsqlConnectionStringBuilder(
                    connectionString);
            }
            catch (ArgumentException exception)
            {
                throw new InvalidOperationException(
                    "La connection string PostgreConnectionString no es válida.",
                    exception);
            }

            if (builder.SslMode is
                SslMode.Disable or
                SslMode.Allow or
                SslMode.Prefer)
            {
                throw new InvalidOperationException(
                    "PostgreConnectionString debe exigir SSL/TLS en Production.");
            }
        }
    }
}
