// -----------------------------------------------------------------------
// <copyright file="ApplicationErrorCategoryTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Reflection;

using FluentAssertions;

using Xunit;

namespace MyClub.PlayUp.Application.Tests;

public sealed class ApplicationErrorCategoryTests
{
    [Fact]
    public void Every_application_error_code_declares_a_category()
    {
        var missing = typeof(ApplicationErrorCodes)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(field => field.GetCustomAttribute<ApplicationErrorCategoryAttribute>() is null)
            .Select(field => field.Name);

        missing.Should().BeEmpty();
    }

    [Theory]
    [InlineData(ApplicationErrorCodes.StageNotFound, ApplicationErrorCategory.NotFound)]
    [InlineData(ApplicationErrorCodes.StageExploitationClosed, ApplicationErrorCategory.Conflict)]
    [InlineData(ApplicationErrorCodes.MediaNotFound, ApplicationErrorCategory.Invalid)]
    public void The_exception_takes_the_category_of_its_code(string code, ApplicationErrorCategory category) =>
        new ApplicationFailureException("detail", code).Category.Should().Be(category);

    [Theory]
    [InlineData(ApplicationErrorCodes.MaterializationPairKeyInvalid, ApplicationErrorCategory.Invalid)]
    [InlineData(ApplicationErrorCodes.ScheduleResourceRequired, ApplicationErrorCategory.Invalid)]
    [InlineData(ApplicationErrorCodes.CupBracketNotPowerOfTwo, ApplicationErrorCategory.Invalid)]
    [InlineData(ApplicationErrorCodes.CupStageBracketInvalid, ApplicationErrorCategory.Conflict)]
    [InlineData(ApplicationErrorCodes.ScheduleGenerationFailure, ApplicationErrorCategory.Conflict)]
    [InlineData(ApplicationErrorCodes.CupTreeRebuildRequiresShape, ApplicationErrorCategory.Conflict)]
    [InlineData(ApplicationErrorCodes.ProgressionPathNotFound, ApplicationErrorCategory.Conflict)]
    [InlineData(ApplicationErrorCodes.QualificationGroupNotFound, ApplicationErrorCategory.Conflict)]
    [InlineData(ApplicationErrorCodes.EntryRulesOutOfRange, ApplicationErrorCategory.Invalid)]
    [InlineData(ApplicationErrorCodes.CupShapeNotApplicable, ApplicationErrorCategory.Conflict)]
    [InlineData(ApplicationErrorCodes.ProgressionRequiresRound, ApplicationErrorCategory.Conflict)]
    public void Refusals_split_by_nature_keep_their_category(string code, ApplicationErrorCategory category) =>
        new ApplicationFailureException("detail", code).Category.Should().Be(category);

    [Fact]
    public void A_code_without_category_is_refused()
    {
        var act = () => new ApplicationFailureException("detail", "Application.Unknown");

        act.Should().Throw<InvalidOperationException>();
    }
}
