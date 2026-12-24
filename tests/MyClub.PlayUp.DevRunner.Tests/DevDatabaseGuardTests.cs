// -----------------------------------------------------------------------
// <copyright file="DevDatabaseGuardTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using Xunit;

namespace MyClub.PlayUp.DevRunner.Tests;

public sealed class DevDatabaseGuardTests
{
    [Fact]
    public void Accepts_localhost_dev_database()
    {
        var act = () => DevDatabaseGuard.ValidateForDestructiveUse(
            "Host=localhost;Port=5432;Database=myclub_dev;Username=myclub;Password=x");

        act.Should().NotThrow();
    }

    [Fact]
    public void Rejects_database_without_required_suffix()
    {
        var act = () => DevDatabaseGuard.ValidateForDestructiveUse(
            "Host=localhost;Port=5432;Database=myclub;Username=myclub;Password=x");

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*_dev*");
    }

    [Fact]
    public void Refusal_names_the_checked_connection_string()
    {
        var act = () => DevDatabaseGuard.ValidateForDestructiveUse(
            "Host=localhost;Port=5432;Database=media;Username=myclub;Password=x",
            "Media");

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*'Media'*_dev*");
    }

    [Fact]
    public void Rejects_non_local_host()
    {
        var act = () => DevDatabaseGuard.ValidateForDestructiveUse(
            "Host=db.example.com;Port=5432;Database=myclub_dev;Username=myclub;Password=x");

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*local*");
    }

    [Fact]
    public void Rejects_missing_database_name()
    {
        var act = () => DevDatabaseGuard.ValidateForDestructiveUse(
            "Host=localhost;Port=5432;Username=myclub;Password=x");

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*Database*");
    }
}
