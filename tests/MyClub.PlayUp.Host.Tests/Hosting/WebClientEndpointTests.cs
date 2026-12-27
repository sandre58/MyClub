// -----------------------------------------------------------------------
// <copyright file="WebClientEndpointTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Net;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

/// <summary>
/// Web client served from the web root. No request here reaches a database.
/// </summary>
public sealed class WebClientEndpointTests : IDisposable
{
    private const string UnreachableDatabase =
        "Host=127.0.0.1;Port=1;Database=unreachable;Username=postgres;Password=postgres";

    private const string Page = "<!doctype html><title>web client</title>";

    private readonly DirectoryInfo _webRoot = Directory.CreateTempSubdirectory("myclub-web-root-");

    public void Dispose() => _webRoot.Delete(recursive: true);

    [Theory]
    [InlineData("/")]
    [InlineData("/competitions")]
    [InlineData("/competitions/0199a0b0-0000-7000-8000-000000000000/structure?stage=1")]
    [InlineData("/matches/0199a0b0-0000-7000-8000-000000000000")]
    [InlineData("/apiary")]
    public async Task A_client_route_returns_the_page_to_revalidateAsync(string url)
    {
        WriteClient();
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri(url, UriKind.Relative));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).Should().Be(Page);
        response.Headers.CacheControl!.NoCache.Should().BeTrue();
    }

    [Fact]
    public async Task Head_on_a_client_route_succeedsAsync()
    {
        WriteClient();
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Head, new Uri("/competitions", UriKind.Relative));

        using var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.Should().Be("text/html");
    }

    [Theory]
    [InlineData("/api")]
    [InlineData("/api/unknown")]
    [InlineData("/API/unknown")]
    [InlineData("/api/matches/not-a-guid")]
    [InlineData("/health/unknown")]
    [InlineData("/assets/missing.js")]
    public async Task An_unknown_api_route_or_file_answers_with_problem_detailsAsync(string url)
    {
        WriteClient();
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri(url, UriKind.Relative));

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
    }

    [Fact]
    public async Task A_wrong_method_on_an_api_route_stays_not_allowedAsync()
    {
        WriteClient();
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();

        using var response = await client.DeleteAsync(new Uri("/api/competitions", UriKind.Relative));

        response.StatusCode.Should().Be(HttpStatusCode.MethodNotAllowed);
    }

    [Fact]
    public async Task A_hashed_asset_is_cached_for_goodAsync()
    {
        WriteClient();
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/assets/index-abc123.js", UriKind.Relative));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.CacheControl!.ToString().Should().Contain("immutable");
    }

    [Theory]
    [InlineData("/assets/index-abc123.js", "br")]
    [InlineData("/", null)]
    public async Task Only_hashed_assets_are_compressedAsync(string url, string? encoding)
    {
        WriteClient();
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(url, UriKind.Relative));
        request.Headers.AcceptEncoding.ParseAdd("br");

        using var response = await client.SendAsync(request);

        response.Content.Headers.ContentEncoding.SingleOrDefault().Should().Be(encoding);
    }

    [Fact]
    public async Task A_file_without_a_hash_is_revalidatedAsync()
    {
        WriteClient();
        await File.WriteAllTextAsync(Path.Combine(_webRoot.FullName, "logo.svg"), "<svg/>");
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/logo.svg", UriKind.Relative));

        response.Headers.CacheControl!.NoCache.Should().BeTrue();
    }

    [Fact]
    public async Task The_liveness_probe_is_not_replaced_by_the_pageAsync()
    {
        WriteClient();
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/health", UriKind.Relative));

        (await response.Content.ReadAsStringAsync()).Should().Be("Healthy");
    }

    [Fact]
    public async Task Without_a_web_client_a_client_route_is_not_foundAsync()
    {
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/competitions", UriKind.Relative));

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private void WriteClient()
    {
        File.WriteAllText(Path.Combine(_webRoot.FullName, "index.html"), Page);
        var assets = _webRoot.CreateSubdirectory("assets");
        File.WriteAllText(Path.Combine(assets.FullName, "index-abc123.js"), "export {};");
    }

    private WebApplicationFactory<Program> CreateFactory() =>
        new PlayUpWebApplicationFactory(UnreachableDatabase)
            .WithWebHostBuilder(builder => builder.UseWebRoot(_webRoot.FullName));
}
