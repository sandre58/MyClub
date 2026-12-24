// -----------------------------------------------------------------------
// <copyright file="CrossSiteRequestEndpointTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyClub.Media.Domain;
using MyClub.Media.Infrastructure.Persistence;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

[Collection("host-postgres")]
[Trait("Category", "Integration")]
public sealed class CrossSiteRequestEndpointTests(HostPostgresFixture fixture)
{
    private const string FetchSiteHeader = "Sec-Fetch-Site";

    public static TheoryData<string, string> CrossSiteStateChangingCases()
    {
        var data = new TheoryData<string, string>();
        foreach (var method in new[] { "POST", "PUT", "PATCH", "DELETE" })
        {
            foreach (var value in new[] { "cross-site", "Cross-Site", "CROSS-SITE" })
            {
                data.Add(method, value);
            }
        }

        return data;
    }

    public static TheoryData<string?> AcceptedFetchSiteValues() =>
    [
        null,
        "same-origin",
        "same-site",
        "none"
    ];

    [IntegrationTheory]
    [MemberData(nameof(CrossSiteStateChangingCases))]
    public async Task Cross_site_state_changing_request_is_refused_with_problem_detailsAsync(
        string method,
        string fetchSite)
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(new HttpMethod(method), "/competitions");
        request.Headers.TryAddWithoutValidation(FetchSiteHeader, fetchSite);

        await AssertForbiddenProblemAsync(client, request);
    }

    [IntegrationFact]
    public async Task Cross_site_media_upload_is_refused_and_creates_no_mediaAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var before = await CountMediaAsync(factory);

        using var request = new HttpRequestMessage(HttpMethod.Post, "/media")
        {
            Content = PngForm("cross-site.png")
        };
        request.Headers.TryAddWithoutValidation(FetchSiteHeader, "cross-site");

        await AssertForbiddenProblemAsync(client, request);
        (await CountMediaAsync(factory)).Should().Be(before);
    }

    [IntegrationFact]
    public async Task Cross_site_refusal_runs_before_the_endpointAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();

        using var unknown = new HttpRequestMessage(HttpMethod.Post, "/unknown-route");
        unknown.Headers.TryAddWithoutValidation(FetchSiteHeader, "cross-site");
        await AssertForbiddenProblemAsync(client, unknown);

        using var invalidBody = new HttpRequestMessage(HttpMethod.Post, "/competitions")
        {
            Content = JsonBody("{")
        };
        invalidBody.Headers.TryAddWithoutValidation(FetchSiteHeader, "cross-site");
        await AssertForbiddenProblemAsync(client, invalidBody);
    }

    [IntegrationFact]
    public async Task Cross_site_post_with_optional_empty_body_is_refusedAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"/stages/{Guid.CreateVersion7()}/swiss/generate-next-round");
        request.Headers.TryAddWithoutValidation(FetchSiteHeader, "cross-site");

        await AssertForbiddenProblemAsync(client, request);
    }

    [IntegrationTheory]
    [MemberData(nameof(AcceptedFetchSiteValues))]
    public async Task Accepted_fetch_site_leaves_create_competition_unchangedAsync(string? fetchSite)
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/competitions")
        {
            Content = JsonBody($$"""{"name":"Cross-site {{Guid.CreateVersion7():N}}"}""")
        };
        if (fetchSite is not null)
        {
            request.Headers.TryAddWithoutValidation(FetchSiteHeader, fetchSite);
        }

        using var response = await client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [IntegrationFact]
    public async Task Foreign_origin_without_fetch_site_is_acceptedAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/competitions")
        {
            Content = JsonBody($$"""{"name":"Origin only {{Guid.CreateVersion7():N}}"}""")
        };
        request.Headers.TryAddWithoutValidation("Origin", "https://evil.example");

        using var response = await client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [IntegrationFact]
    public async Task Cross_site_get_is_not_refusedAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/competitions");
        request.Headers.TryAddWithoutValidation(FetchSiteHeader, "cross-site");

        using var response = await client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [IntegrationFact]
    public async Task Cross_site_options_is_unchangedAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();

        using var baselineRequest = new HttpRequestMessage(HttpMethod.Options, "/competitions");
        using var baseline = await client.SendAsync(baselineRequest);

        using var request = new HttpRequestMessage(HttpMethod.Options, "/competitions");
        request.Headers.TryAddWithoutValidation(FetchSiteHeader, "cross-site");
        using var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(baseline.StatusCode);
        response.StatusCode.Should().NotBe(HttpStatusCode.Forbidden);
        response.Content.Headers.ContentType?.MediaType
            .Should().Be(baseline.Content.Headers.ContentType?.MediaType);
    }

    [IntegrationFact]
    public async Task Patch_without_fetch_site_keeps_method_not_allowedAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Patch, "/competitions");

        using var response = await client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.MethodNotAllowed);
    }

    private static StringContent JsonBody(string json)
    {
        var content = new StringContent(json, Encoding.UTF8);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        return content;
    }

    private static MultipartFormDataContent PngForm(string fileName)
    {
        var bytes = Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");
        var form = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(bytes);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(fileContent, "file", fileName);
        return form;
    }

    private static async Task<int> CountMediaAsync(PlayUpWebApplicationFactory factory)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var media = scope.ServiceProvider.GetRequiredService<MediaDbContext>();
        return await media.Set<MediaItem>().CountAsync();
    }

    private static async Task AssertForbiddenProblemAsync(HttpClient client, HttpRequestMessage request)
    {
        using var response = await client.SendAsync(request);
        var scenario = $"{request.Method} {request.RequestUri} {request.Headers}";

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden, scenario);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json", scenario);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var problem = document.RootElement;
        problem.GetProperty("status").GetInt32().Should().Be(403, scenario);
        problem.GetProperty("title").GetString().Should().NotBeNullOrWhiteSpace(scenario);
        problem.GetProperty("correlationId").GetString()
            .Should().Be(response.Headers.GetValues("X-Correlation-Id").Single(), scenario);
        problem.TryGetProperty("code", out _).Should().BeFalse(scenario);
    }
}
