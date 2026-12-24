// -----------------------------------------------------------------------
// <copyright file="PlayUpExceptionHandlerBadRequestTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using MyClub.PlayUp.Host.Errors;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

public sealed class PlayUpExceptionHandlerBadRequestTests
{
    [Fact]
    public async Task An_oversized_request_keeps_its_413_statusAsync()
    {
        var handler = new PlayUpExceptionHandler(NullLogger<PlayUpExceptionHandler>.Instance);
        var context = new DefaultHttpContext { Response = { Body = new MemoryStream() } };

        var handled = await handler.TryHandleAsync(
            context,
            new BadHttpRequestException("Request body too large.", StatusCodes.Status413PayloadTooLarge),
            CancellationToken.None);

        handled.Should().BeTrue();
        context.Response.StatusCode.Should().Be(StatusCodes.Status413PayloadTooLarge);
        context.Response.ContentType.Should().StartWith("application/problem+json");
        context.Response.Body.Position = 0;
        using var document = await JsonDocument.ParseAsync(context.Response.Body);
        document.RootElement.TryGetProperty("code", out _).Should().BeFalse();
    }
}
