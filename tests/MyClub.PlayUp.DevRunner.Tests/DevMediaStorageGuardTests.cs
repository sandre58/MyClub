// -----------------------------------------------------------------------
// <copyright file="DevMediaStorageGuardTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using Xunit;

namespace MyClub.PlayUp.DevRunner.Tests;

public sealed class DevMediaStorageGuardTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("myclub-media-guard-").FullName;

    public void Dispose() => Directory.Delete(_root, true);

    [Fact]
    public void Lists_media_files_and_skips_system_files()
    {
        var media = Write($"{Guid.CreateVersion7():N}.png");
        Write(".DS_Store");

        DevMediaStorageGuard.ListMediaFiles(_root).Should().Equal(media);
    }

    [Fact]
    public void Rejects_folder_with_a_foreign_file()
    {
        Write($"{Guid.CreateVersion7():N}.png");
        Write("notes.txt");

        var act = () => DevMediaStorageGuard.ListMediaFiles(_root);

        act.Should().Throw<InvalidOperationException>().WithMessage("*notes.txt*");
    }

    [Fact]
    public void Rejects_folder_with_a_subfolder()
    {
        Directory.CreateDirectory(Path.Combine(_root, "documents"));

        var act = () => DevMediaStorageGuard.ListMediaFiles(_root);

        act.Should().Throw<InvalidOperationException>().WithMessage("*documents*");
    }

    private string Write(string name)
    {
        var path = Path.Combine(_root, name);
        File.WriteAllText(path, "content");
        return path;
    }
}
