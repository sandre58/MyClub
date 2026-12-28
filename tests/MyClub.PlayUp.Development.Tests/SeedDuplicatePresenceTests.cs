// -----------------------------------------------------------------------
// <copyright file="SeedDuplicatePresenceTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Development.Runtime;
using MyClub.PlayUp.Development.Templates;
using Xunit;

namespace MyClub.PlayUp.Development.Tests;

[Collection("DevelopmentPostgres")]
[Trait("Category", "Integration")]
public sealed class SeedDuplicatePresenceTests(DevelopmentPostgresFixture fixture)
{
    [Fact]
    public async Task Template_already_present_is_refused_without_reset()
    {
        await fixture.ResetAndRunTemplatesAsync([SeedSpec.Parse("ligue-1")]);

        var templateRunner = fixture.Services.GetRequiredService<TemplateRunner>();

        var act = () => templateRunner.EnsureAbsentAsync([SeedSpec.Parse("ligue-1")]);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*ligue-1*already present*--reset*");
    }

    [Fact]
    public async Task Unknown_id_is_still_refused_before_a_reset_without_touching_data()
    {
        await fixture.ResetAndRunTemplatesAsync([SeedSpec.Parse("ligue-1")]);

        var templateRunner = fixture.Services.GetRequiredService<TemplateRunner>();
        int before;
        using (var scope = fixture.Services.CreateScope())
        {
            before = (await scope.ServiceProvider.GetRequiredService<ICompetitionRepository>().ListAsync()).Count;
        }

        var act = () => templateRunner.ResetAndRunAsync([SeedSpec.Parse("ligue-1,unknown-template")]);

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*unknown-template*");
        using (var scope = fixture.Services.CreateScope())
        {
            (await scope.ServiceProvider.GetRequiredService<ICompetitionRepository>().ListAsync()).Count
                .Should()
                .Be(before);
        }
    }
}
