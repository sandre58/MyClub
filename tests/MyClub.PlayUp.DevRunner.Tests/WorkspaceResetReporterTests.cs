// -----------------------------------------------------------------------
// <copyright file="WorkspaceResetReporterTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using Xunit;

namespace MyClub.PlayUp.DevRunner.Tests;

public sealed class WorkspaceResetReporterTests
{
    [Fact]
    public void Print_omits_password_and_shows_media_folder()
    {
        const string playUp = "Host=127.0.0.1;Port=5432;Database=myclub_dev;Username=myclub;Password=secret";
        const string media = "Host=127.0.0.1;Port=5432;Database=myclub_dev;Username=myclub;Password=secret";
        var mediaFolder = Path.Combine(Path.GetTempPath(), "myclub-media-test");

        using var writer = new StringWriter();
        var previous = Console.Out;
        Console.SetOut(writer);
        try
        {
            WorkspaceResetReporter.Print(playUp, media, mediaFolder);
        }
        finally
        {
            Console.SetOut(previous);
        }

        var output = writer.ToString();
        output.Should().Contain("Database=myclub_dev");
        output.Should().Contain("Username=myclub");
        output.Should().NotContain("secret");
        output.Should().Contain(Path.GetFullPath(mediaFolder));
    }
}
