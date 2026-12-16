// -----------------------------------------------------------------------
// <copyright file="StructureDrawCreateLaunchDtoTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Text.Json;
using FluentAssertions;
using MyClub.PlayUp.Application.Reads;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Reads;

public sealed class StructureDrawCreateLaunchDtoTests
{
    [Fact]
    public void Web_json_roundtrip_preserves_allow_without_block_reason()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        var dto = new StructureDrawCreateLaunchDto(true, null);
        var json = JsonSerializer.Serialize(dto, options);
        var roundtrip = JsonSerializer.Deserialize<StructureDrawCreateLaunchDto>(json, options);
        roundtrip.Should().NotBeNull();

        roundtrip!.Allowed.Should().BeTrue();
        roundtrip.BlockReasonCode.Should().BeNull();
    }

    [Fact]
    public void Allow_sets_allowed_without_block_reason()
    {
        var dto = new StructureDrawCreateLaunchDto(true, null);

        dto.Allowed.Should().BeTrue();
        dto.BlockReasonCode.Should().BeNull();
    }

    [Fact]
    public void Deny_requires_block_reason_code()
    {
        var dto = new StructureDrawCreateLaunchDto(false, "DrawRulesMissing");

        dto.Allowed.Should().BeFalse();
        dto.BlockReasonCode.Should().Be("DrawRulesMissing");
    }

    [Fact]
    public void Deny_without_block_reason_code_throws()
    {
        var act = () => new StructureDrawCreateLaunchDto(false, null);

        act.Should().Throw<ArgumentException>().WithParameterName("blockReasonCode");
    }

    [Fact]
    public void Allow_with_block_reason_code_throws()
    {
        var act = () => new StructureDrawCreateLaunchDto(true, "DrawRulesMissing");

        act.Should().Throw<ArgumentException>().WithParameterName("blockReasonCode");
    }

    [Fact]
    public void Web_json_roundtrip_preserves_deny_with_block_reason()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        var dto = new StructureDrawCreateLaunchDto(false, "UnsupportedFormat");
        var json = JsonSerializer.Serialize(dto, options);
        var roundtrip = JsonSerializer.Deserialize<StructureDrawCreateLaunchDto>(json, options);
        roundtrip.Should().NotBeNull();

        roundtrip!.Allowed.Should().BeFalse();
        roundtrip.BlockReasonCode.Should().Be("UnsupportedFormat");
    }
}
