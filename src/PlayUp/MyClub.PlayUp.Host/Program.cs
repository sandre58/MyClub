// -----------------------------------------------------------------------
// <copyright file="Program.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Globalization;
using System.Reflection;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using MyClub.Media.Infrastructure.DependencyInjection;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Pipeline;
using MyClub.PlayUp.Host.Adapters;
using MyClub.PlayUp.Host.Correlation;
using MyClub.PlayUp.Host.Endpoints;
using MyClub.PlayUp.Host.Errors;
using MyClub.PlayUp.Host.Health;
using MyClub.PlayUp.Host.Hosting;
using MyClub.PlayUp.Host.Serialization;
using MyClub.PlayUp.Infrastructure.DependencyInjection;
using MyClub.PlayUp.Infrastructure.Persistence.Locking;
using MyClub.PlayUp.Infrastructure.Persistence.Outbox;
using Serilog;
using Serilog.Events;
using Serilog.Formatting.Compact;

Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Information()
    .WriteTo.Console(formatProvider: CultureInfo.InvariantCulture)
    .CreateLogger();

// The logger of the Host once it is built. The static logger keeps the bootstrap one: Hosts that share a
// process, as in tests, would otherwise write to each other's logger.
var hostLogger = Log.Logger;

try
{
    var builder = WebApplication.CreateBuilder(args);

    builder.Host.UseSerilog(
        static (context, services, configuration) =>
        {
            configuration
                .ReadFrom.Configuration(context.Configuration)
                .ReadFrom.Services(services)
                .Enrich.FromLogContext();

            if (context.HostingEnvironment.IsDevelopment())
            {
                configuration.WriteTo.Console(
                    outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj} {Properties:j}{NewLine}{Exception}",
                    formatProvider: CultureInfo.InvariantCulture);
            }
            else
            {
                configuration.WriteTo.Console(new CompactJsonFormatter());
            }
        },
        preserveStaticLogger: true);

    var connectionString = builder.Configuration.GetConnectionString("PlayUp")
                           ?? throw new InvalidOperationException("Connection string 'PlayUp' is not configured.");

    var mediaConnectionString = builder.Configuration.GetConnectionString("Media") ?? connectionString;
    var mediaStorageRoot = builder.Configuration["Media:StorageRoot"]
                           ?? Path.Combine(builder.Environment.ContentRootPath, ".local", "media");
    if (!Path.IsPathRooted(mediaStorageRoot))
    {
        mediaStorageRoot = Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath, mediaStorageRoot));
    }

    var competitionLockOptions = PlayUpCompetitionLockOptions.Parse(
        builder.Configuration[PlayUpCompetitionLockOptions.ConfigKey]);
    builder.Services.AddPlayUpInfrastructure(
        connectionString,
        competitionLockOptions: competitionLockOptions);
    var outboxRetention = new PlayUpOutboxRetentionOptions();
    builder.Configuration.GetSection(PlayUpOutboxRetentionOptions.ConfigKey).Bind(outboxRetention);
    builder.Services.AddPlayUpOutbox(outboxRetention);
    builder.Services.AddHostedService<OutboxRetentionHostedService>();
    builder.Services.AddMediaInfrastructure(mediaConnectionString, mediaStorageRoot);
    builder.Services.AddScoped<IMediaReferenceChecker, MediaReferenceChecker>();
    var mediaPurge = new MediaPurgeOptions();
    builder.Configuration.GetSection(MediaPurgeOptions.ConfigKey).Bind(mediaPurge);
    mediaPurge.Validate();
    if (mediaPurge.Enabled)
    {
        builder.Services.AddSingleton(mediaPurge);
        builder.Services.AddHostedService<MediaPurgeHostedService>();
    }

    builder.Services.AddScoped<UseCaseExecutor>();
    builder.Services.ConfigureHttpJsonOptions(static options =>
    {
        // HTTP enums as member-name strings (camelCase property names unchanged).
        options.SerializerOptions.Converters.Add(new RequestEnumJsonConverterFactory());

        // An explicit null on a non-nullable member is a malformed body (400).
        options.SerializerOptions.RespectNullableAnnotations = true;
    });

    // Registered before AddProblemDetails so it takes precedence over the framework writer.
    builder.Services.AddSingleton<IProblemDetailsWriter, ProblemResponseWriter>();
    builder.Services.AddProblemDetails();
    builder.Services.AddWebClientCompression();
    builder.Services.AddExceptionHandler<MediaExceptionHandler>();
    builder.Services.AddExceptionHandler<PlayUpExceptionHandler>();

    builder.Services.AddHealthChecks()
        .AddCheck<PlayUpDatabaseHealthCheck>(
            "playup-database",
            HealthStatus.Unhealthy,
            ["ready"])
        .AddCheck<MediaDatabaseHealthCheck>(
            "media-database",
            HealthStatus.Unhealthy,
            ["ready"])
        .AddTypeActivatedCheck<MediaStorageHealthCheck>(
            "media-storage",
            HealthStatus.Unhealthy,
            ["ready"],
            mediaStorageRoot);

    var app = builder.Build();
    hostLogger = app.Services.GetRequiredService<Serilog.ILogger>();

    // After Build, so that the migration bundles and the EF tools, which stop there, do not need a media folder.
    MediaStorageRootGuard.Check(app.Environment, app.Configuration);

    HostListenExposureGuard.Register(app);

    hostLogger.Information(
        "Play'Up Host {Version} starting",
        typeof(Program).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion);

    // Created here so a new installation is ready before its first upload. A failure does not stop
    // the Host: /health stays up and /health/ready reports the folder.
    try
    {
        Directory.CreateDirectory(mediaStorageRoot);
    }
    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
    {
        hostLogger.Warning(exception, "Media storage folder {StorageRoot} could not be created", mediaStorageRoot);
    }

    // Request logging wraps ExceptionHandler so completed status (incl. mapped 4xx/5xx) is logged once
    // at Information — handlers own Error for server failures; avoids a second Error from Serilog.
    app.UseMiddleware<CorrelationIdMiddleware>();
    app.UseSerilogRequestLogging(options =>
    {
        options.Logger = hostLogger;
        options.GetLevel = static (_, _, exception) =>
            exception is null ? LogEventLevel.Information : LogEventLevel.Error;
        options.MessageTemplate =
            "HTTP {RequestMethod} {RequestPath} responded {StatusCode} in {Elapsed:0.0000} ms";
    });
    app.UseExceptionHandler();

    // Gives a body to the statuses the framework sets without one (unknown route, 405, 415, binding).
    app.UseStatusCodePages();

    // Before CrossSiteRequestMiddleware so refused responses still carry frame protection.
    app.UseMiddleware<ClickjackingProtectionMiddleware>();

    // After StatusCodePages so a cross-site refusal keeps the common problem+json body.
    app.UseMiddleware<CrossSiteRequestMiddleware>();

    app.UseWebClient();

    // Liveness runs no check: a database outage must not make the process look dead.
    app.MapHealthChecks(
        "/health",
        new HealthCheckOptions
        {
            Predicate = static _ => false,
            ResponseWriter = MinimalHealthCheckResponseWriter.WriteAsync
        });
    app.MapHealthChecks(
        "/health/ready",
        new HealthCheckOptions
        {
            Predicate = static registration => registration.Tags.Contains("ready"),
            ResponseWriter = MinimalHealthCheckResponseWriter.WriteAsync
        });

    var api = app.MapGroup(ApiRoutes.Prefix);
    api.MapMediaEndpoints();
    api.MapCompetitionEndpoints();
    api.MapStructureEndpoints();
    api.MapStageEndpoints();
    api.MapMatchEndpoints();

    await app.RunAsync().ConfigureAwait(false);
}
catch (Exception exception) when (exception is not HostAbortedException)
{
    // HostAbortedException is thrown by EF Core design-time tools after resolving the host —
    // do not treat it as a fatal startup failure.
    hostLogger.Fatal(exception, "Play'Up Host terminated unexpectedly");
    throw;
}
finally
{
    await Log.CloseAndFlushAsync().ConfigureAwait(false);
}
