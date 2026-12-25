// -----------------------------------------------------------------------
// <copyright file="DomainInternalsVisibilityTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Runtime.CompilerServices;
using FluentAssertions;
using MyClub.PlayUp.Domain.Competitions;
using Xunit;

namespace MyClub.PlayUp.Domain.Tests.Architecture;

public sealed class DomainInternalsVisibilityTests
{
    [Fact]
    public void Domain_internals_are_visible_only_to_persistence_and_domain_tests()
    {
        var friends = typeof(Competition).Assembly
            .GetCustomAttributes(typeof(InternalsVisibleToAttribute), inherit: false)
            .Cast<InternalsVisibleToAttribute>()
            .Select(attribute => attribute.AssemblyName);

        friends.Should().BeEquivalentTo(
            "MyClub.PlayUp.Infrastructure",
            "MyClub.PlayUp.Domain.Tests");
    }
}
