// -----------------------------------------------------------------------
// <copyright file="ReflectionAccessorFieldTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Reflection;
using FluentAssertions;
using MyClub.PlayUp.Domain.Competitions;
using Xunit;

namespace MyClub.PlayUp.Infrastructure.Tests.Architecture;

/// <summary>
/// Pins the private Domain fields that Infrastructure reads by reflection. A rename would otherwise only
/// surface when the accessor is first used at runtime.
/// </summary>
public sealed class ReflectionAccessorFieldTests
{
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

    [Theory]
    [InlineData(typeof(Competition), "_stageIds")]
    [InlineData(typeof(Competition), "_entries")]
    [InlineData(typeof(CompetitionEntry), "_declaredMembers")]
    public void Reflected_private_field_exists_on_domain_type(Type owner, string fieldName) =>
        owner.GetField(fieldName, PrivateInstance).Should().NotBeNull(
            because: $"{owner.Name}.{fieldName} is read by an Infrastructure accessor");
}
