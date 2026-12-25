// -----------------------------------------------------------------------
// <copyright file="ErrorFormatEndpointTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application;
using Serilog.Core;
using Serilog.Events;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

[Collection("host-postgres-2")]
[Trait("Category", "Integration")]
public sealed class ErrorFormatEndpointTests(HostPostgresFixture fixture)
{
    private const string Json = "application/json";

    [IntegrationFact]
    public async Task Every_refusal_is_a_problem_details_response_in_developmentAsync() =>
        await AssertRefusalsAsync("Development");

    [IntegrationFact]
    public async Task Every_refusal_is_a_problem_details_response_in_productionAsync() =>
        await AssertRefusalsAsync("Production");

    private async Task AssertRefusalsAsync(string environment)
    {
        var sink = new CollectingSink();
        await using var factory = new PlayUpWebApplicationFactory(
            fixture.ConnectionString,
            environment: environment,
            configureServices: services => services.AddSingleton<ILogEventSink>(sink));
        using var client = factory.CreateClient();
        var stage = $"/api/stages/{Guid.NewGuid()}";
        var group = $"{stage}/groups/{Guid.NewGuid()}";
        const string structure = ApplicationErrorCodes.InvalidStructureIntent;

        var cases = new (HttpMethod Method, string Url, HttpContent? Content, HttpStatusCode Status, string? Code)[]
        {
            (HttpMethod.Get, "/unknown-route", null, HttpStatusCode.NotFound, null),
            (HttpMethod.Patch, "/api/competitions", null, HttpStatusCode.MethodNotAllowed, null),
            (HttpMethod.Post, "/api/competitions", Text("x", "text/plain"), HttpStatusCode.UnsupportedMediaType, null),
            (HttpMethod.Put, $"{stage}/slots/A/assignment", Text("x", "text/plain"), HttpStatusCode.UnsupportedMediaType, null),
            (HttpMethod.Post, "/api/competitions", Text(string.Empty, Json), HttpStatusCode.BadRequest, null),
            (HttpMethod.Post, "/api/competitions", Text("{", Json), HttpStatusCode.BadRequest, null),
            (HttpMethod.Post, $"{group}/entries/{Guid.NewGuid()}/replace", Text($$"""{"replacementEntryId":"{{Guid.Empty}}"}""", Json), HttpStatusCode.BadRequest, structure),
            (HttpMethod.Post, $"{group}/entries", Text("""{"entryIds":[]}""", Json), HttpStatusCode.BadRequest, structure),
            (HttpMethod.Put, $"{group}/membership", Text("{}", Json), HttpStatusCode.BadRequest, structure),
            (HttpMethod.Put, $"{stage}/match-generation-format", Text("""{"format":"Unknown"}""", Json), HttpStatusCode.BadRequest, structure),
            (HttpMethod.Post, $"{stage}/draws", Text("""{"kind":"Slot","intent":"Unknown"}""", Json), HttpStatusCode.BadRequest, ApplicationErrorCodes.DrawInputsIntentNotSupported),
            (HttpMethod.Post, "/api/media", Text("{}", Json), HttpStatusCode.BadRequest, null),
            (HttpMethod.Post, "/api/media", new MultipartFormDataContent { { new StringContent("x"), "other" } }, HttpStatusCode.BadRequest, null),
            (HttpMethod.Post, "/api/media", Text("garbage", "multipart/form-data; boundary=abc"), HttpStatusCode.BadRequest, null)
        };

        foreach (var (method, url, content, status, code) in cases)
        {
            using var request = new HttpRequestMessage(method, url);
            request.Content = content;
            await AssertProblemAsync(client, request, status, code);
        }

        sink.Events.Should().NotContain(logEvent => logEvent.Level >= LogEventLevel.Error);
    }

    [IntegrationFact]
    public async Task Refusals_keep_their_body_when_the_client_does_not_accept_jsonAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();

        foreach (var url in new[] { "/unknown-route", $"/api/media/{Guid.NewGuid()}/content" })
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("image/png"));

            using var response = await client.SendAsync(request);

            response.StatusCode.Should().Be(HttpStatusCode.NotFound, url);
            response.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json", url);
        }
    }

    [IntegrationFact]
    public async Task An_unhandled_failure_is_a_problem_details_responseAsync()
    {
        const string unreachableMedia = "Host=127.0.0.1;Port=1;Database=none;Username=none;Password=none;Timeout=1";
        await using var factory = new PlayUpWebApplicationFactory(
            fixture.ConnectionString,
            mediaConnectionString: unreachableMedia);
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/media/{Guid.NewGuid()}");
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("image/png"));

        await AssertProblemAsync(client, request, HttpStatusCode.InternalServerError, null);
    }

    private static StringContent Text(string body, string contentType)
    {
        var content = new StringContent(body, Encoding.UTF8);
        content.Headers.ContentType = MediaTypeHeaderValue.Parse(contentType);
        return content;
    }

    private static async Task AssertProblemAsync(
        HttpClient client,
        HttpRequestMessage request,
        HttpStatusCode status,
        string? code)
    {
        using var response = await client.SendAsync(request);
        var scenario = $"{request.Method} {request.RequestUri}";

        response.StatusCode.Should().Be(status, scenario);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json", scenario);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var problem = document.RootElement;
        problem.GetProperty("status").GetInt32().Should().Be((int)status, scenario);
        problem.GetProperty("title").GetString().Should().NotBeNullOrWhiteSpace(scenario);
        problem.GetProperty("correlationId").GetString()
            .Should().Be(response.Headers.GetValues("X-Correlation-Id").Single(), scenario);
        (problem.TryGetProperty("code", out var actual) ? actual.GetString() : null).Should().Be(code, scenario);
    }

    private sealed class CollectingSink : ILogEventSink
    {
        public ConcurrentQueue<LogEvent> Events { get; } = new();

        public void Emit(LogEvent logEvent) => Events.Enqueue(logEvent);
    }
}
