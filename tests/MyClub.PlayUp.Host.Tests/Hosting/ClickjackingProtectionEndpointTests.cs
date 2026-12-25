// -----------------------------------------------------------------------
// <copyright file="ClickjackingProtectionEndpointTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Net;
using System.Text;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

/// <summary>
/// Clickjacking protection on Host responses. Web-client cases need no database.
/// </summary>
public sealed class ClickjackingProtectionEndpointTests : IDisposable
{
    private const string UnreachableDatabase =
        "Host=127.0.0.1;Port=1;Database=unreachable;Username=postgres;Password=postgres";

    private const string Page = "<!doctype html><title>web client</title>";

    private const string FrameOptionsHeader = "X-Frame-Options";
    private const string ContentSecurityPolicyHeader = "Content-Security-Policy";
    private readonly DirectoryInfo _webRoot = Directory.CreateTempSubdirectory("myclub-clickjack-web-root-");

    public void Dispose() => _webRoot.Delete(recursive: true);

    [Theory]
    [InlineData("/")]
    [InlineData("/competitions")]
    public async Task Client_html_fallback_includes_frame_protectionAsync(string url)
    {
        WriteClient();
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri(url, UriKind.Relative));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        AssertFrameProtection(response);
    }

    [Fact]
    public async Task Hashed_static_asset_includes_frame_protectionAsync()
    {
        WriteClient();
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/assets/index-abc123.js", UriKind.Relative));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        AssertFrameProtection(response);
    }

    [Fact]
    public async Task Health_liveness_includes_frame_protectionAsync()
    {
        WriteClient();
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/health", UriKind.Relative));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        AssertFrameProtection(response);
    }

    internal static void AssertFrameProtection(HttpResponseMessage response)
    {
        response.Headers.TryGetValues(FrameOptionsHeader, out var frameOptions).Should().BeTrue();
        frameOptions!.Single().Should().Be("DENY");

        response.Headers.TryGetValues(ContentSecurityPolicyHeader, out var csp).Should().BeTrue();
        csp!.Single().Should().Be("frame-ancestors 'none'");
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

[Collection("host-postgres-3")]
[Trait("Category", "Integration")]
public sealed class ClickjackingProtectionApiEndpointTests(HostPostgresFixture fixture)
{
    private const string FetchSiteHeader = "Sec-Fetch-Site";

    [IntegrationFact]
    public async Task Api_get_includes_frame_protectionAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/api/competitions", UriKind.Relative));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        ClickjackingProtectionEndpointTests.AssertFrameProtection(response);
    }

    [IntegrationFact]
    public async Task Cross_site_refusal_includes_frame_protectionAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/competitions");
        request.Content = new StringContent($$"""{"name":"Frame test {{Guid.CreateVersion7():N}}"}""", Encoding.UTF8, "application/json");
        request.Headers.TryAddWithoutValidation(FetchSiteHeader, "cross-site");

        using var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        ClickjackingProtectionEndpointTests.AssertFrameProtection(response);
    }
}
