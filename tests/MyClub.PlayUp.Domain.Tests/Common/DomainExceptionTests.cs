// -----------------------------------------------------------------------
// <copyright file="DomainExceptionTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Domain.Common;
using Xunit;

namespace MyClub.PlayUp.Domain.Tests.Common;

public sealed class DomainExceptionTests
{
    [Fact]
    public void Domain_exception_requires_a_business_code_and_keeps_the_message()
    {
        // Arrange / Act
        var exception = new DomainException("Structure is locked while Running.", "STAGE_STRUCTURE_LOCKED");

        // Assert
        exception.Message.Should().Be("Structure is locked while Running.");
        exception.Code.Should().Be("STAGE_STRUCTURE_LOCKED");
    }

    [Fact]
    public void Domain_exception_keeps_the_inner_exception_and_code()
    {
        // Arrange
        var inner = new InvalidOperationException("boom");

        // Act
        var exception = new DomainException("Wrapped failure.", "WRAPPED", inner);

        // Assert
        exception.InnerException.Should().BeSameAs(inner);
        exception.Code.Should().Be("WRAPPED");
    }

    [Fact]
    public void Domain_exception_carries_the_stable_business_code_in_message_context()
    {
        // Arrange / Act
        var exception = new DomainException("Entry already exists for this team.", "ENTRY_DUPLICATE_TEAM");

        // Assert
        exception.Message.Should().Be("Entry already exists for this team.");
        exception.Code.Should().Be("ENTRY_DUPLICATE_TEAM");
    }
}
