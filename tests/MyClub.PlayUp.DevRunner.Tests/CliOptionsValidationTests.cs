// -----------------------------------------------------------------------
// <copyright file="CliOptionsValidationTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using Xunit;

namespace MyClub.PlayUp.DevRunner.Tests;

public sealed class CliOptionsValidationTests
{
    [Fact]
    public void Invalid_seed_prints_a_clear_error_without_parsing()
    {
        var parse = () => CliOptions.Parse(["--seed", "abc"]);

        parse.Should().Throw<InvalidOperationException>().WithMessage("*integer*abc*");
    }

    [Theory]
    [InlineData("--templates", "")]
    [InlineData("--scenarios", "")]
    [InlineData("--templates", "  ")]
    [InlineData("--templates", ",")]
    public void Empty_catalog_list_is_refused(string flag, string value)
    {
        var parse = () => CliOptions.Parse([flag, value]);

        parse.Should().Throw<InvalidOperationException>().WithMessage("*At least one catalog id*");
    }
}
