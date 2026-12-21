// -----------------------------------------------------------------------
// <copyright file="DomainSerializationIndependenceTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Domain.Common;
using Xunit;

namespace MyClub.PlayUp.Infrastructure.Tests.Architecture;

/// <summary>
/// Pins that the Domain assembly does not depend on System.Text.Json: persistence shape and
/// constructor selection for serialized types belong to Infrastructure converters.
/// </summary>
public sealed class DomainSerializationIndependenceTests
{
    [Fact]
    public void Domain_assembly_does_not_reference_System_Text_Json() =>
        typeof(CompetitionId).Assembly
            .GetReferencedAssemblies()
            .Select(static assembly => assembly.Name)
            .Should()
            .NotContain("System.Text.Json");
}
