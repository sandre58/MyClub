// -----------------------------------------------------------------------
// <copyright file="PlayUpExceptionHandlerSwissRoundOneDrawTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using MyClub.PlayUp.Application;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

public sealed class PlayUpExceptionHandlerSwissRoundOneDrawTests
{
    [Theory]
    [InlineData(ApplicationErrorCodes.SwissRoundOneDrawRequired)]
    [InlineData(ApplicationErrorCodes.SwissRoundOneDrawConsumed)]
    [InlineData(ApplicationErrorCodes.SwissRoundOneRemovalBlockedRunning)]
    [InlineData(ApplicationErrorCodes.SwissRoundAlreadyGenerated)]
    public async Task Application_swiss_round_one_codes_map_to_409_not_400Async(string code)
    {
        var handler = new PlayUpExceptionHandler(NullLogger<PlayUpExceptionHandler>.Instance);
        var context = new DefaultHttpContext { Response = { Body = new MemoryStream() } };

        var handled = await handler.TryHandleAsync(
            context,
            new ApplicationFailureException("detail", code),
            CancellationToken.None);

        handled.Should().BeTrue();
        context.Response.StatusCode.Should().Be(StatusCodes.Status409Conflict);
        context.Response.StatusCode.Should().NotBe(StatusCodes.Status400BadRequest);
    }

    [Fact]
    public async Task Stage_SwissDrawCaseKeyUnknown_maps_to_409_not_400Async()
    {
        var handler = new PlayUpExceptionHandler(NullLogger<PlayUpExceptionHandler>.Instance);
        var context = new DefaultHttpContext { Response = { Body = new MemoryStream() } };

        var handled = await handler.TryHandleAsync(
            context,
            new DomainException("detail", StageErrorCodes.SwissDrawCaseKeyUnknown),
            CancellationToken.None);

        handled.Should().BeTrue();
        context.Response.StatusCode.Should().Be(StatusCodes.Status409Conflict);
        context.Response.StatusCode.Should().NotBe(StatusCodes.Status400BadRequest);
    }

    [Fact]
    public async Task Stage_SwissDrawPairingInvalid_maps_to_409_not_400Async()
    {
        var handler = new PlayUpExceptionHandler(NullLogger<PlayUpExceptionHandler>.Instance);
        var context = new DefaultHttpContext { Response = { Body = new MemoryStream() } };

        var handled = await handler.TryHandleAsync(
            context,
            new DomainException("detail", StageErrorCodes.SwissDrawPairingInvalid),
            CancellationToken.None);

        handled.Should().BeTrue();
        context.Response.StatusCode.Should().Be(StatusCodes.Status409Conflict);
        context.Response.StatusCode.Should().NotBe(StatusCodes.Status400BadRequest);
    }
}
