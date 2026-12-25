// -----------------------------------------------------------------------
// <copyright file="SetupTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.DevRunner.Setup;
using Npgsql;
using Xunit;

namespace MyClub.PlayUp.DevRunner.Tests;

public sealed class SetupTests : IDisposable
{
    private const string Local = "Host=127.0.0.1;Database=myclub_dev;Username=myclub;Password=x";

    private readonly string _folder = Directory.CreateTempSubdirectory("myclub-setup-tests").FullName;

    private string DotEnvPath => Path.Combine(_folder, ".env");

    public void Dispose() => Directory.Delete(_folder, true);

    [Fact]
    public void Parse_setup_flags()
    {
        var options = CliOptions.Parse(["--setup", "--no-docker", "--no-run", "--reset"]);

        options.Setup.Should().BeTrue();
        options.NoDocker.Should().BeTrue();
        options.NoRun.Should().BeTrue();
        options.Reset.Should().BeTrue();
    }

    [Theory]
    [InlineData("--no-docker")]
    [InlineData("--no-run")]
    [InlineData("--setup --list")]
    [InlineData("--setup --scenarios groups")]
    public void Parse_refuses_incompatible_setup_flags(string arguments)
    {
        var parse = () => CliOptions.Parse(arguments.Split(' '));

        parse.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Missing_dot_env_is_created_with_a_random_password_on_a_dev_database()
    {
        var values = DotEnvFile.ReadOrCreate(DotEnvPath);

        values["POSTGRES_DB"].Should().Be("myclub_dev");
        values["POSTGRES_PASSWORD"].Should().HaveLength(32);
        DotEnvFile.ReadOrCreate(DotEnvPath).Should().BeEquivalentTo(values);
    }

    [Fact]
    public void Existing_dot_env_is_read_and_left_unchanged()
    {
        const string content = "# local\nPOSTGRES_PASSWORD=\"a b\"\nPOSTGRES_USER=me # comment\n";
        File.WriteAllText(DotEnvPath, content);

        var values = DotEnvFile.ReadOrCreate(DotEnvPath);

        values["POSTGRES_PASSWORD"].Should().Be("a b");
        values["POSTGRES_USER"].Should().Be("me");
        File.ReadAllText(DotEnvPath).Should().Be(content);
    }

    [Fact]
    public void Without_configuration_both_secrets_are_written()
    {
        var connections = SetupConnections.Resolve(null, string.Empty, null, () => Local);

        connections.PlayUp.Should().Be(Local);
        connections.Media.Should().Be(Local);
        connections.MissingSecrets.Keys.Should()
            .BeEquivalentTo("ConnectionStrings:PlayUp", "ConnectionStrings:PlayUpDev");
    }

    [Fact]
    public void Configured_connection_is_kept_and_only_the_missing_secret_is_written()
    {
        var connections = SetupConnections.Resolve(
            null,
            Local,
            null,
            () => throw new InvalidOperationException("No default expected."));

        connections.PlayUp.Should().Be(Local);
        connections.MissingSecrets.Keys.Should().Equal("ConnectionStrings:PlayUp");
    }

    [Theory]
    [InlineData("Host=db.example.com;Database=myclub_dev")]
    [InlineData("Host=127.0.0.1;Database=myclub")]
    public void Refuses_a_database_that_is_not_a_local_dev_one(string connectionString)
    {
        var resolve = () => SetupConnections.Resolve(connectionString, null, null, () => Local);

        resolve.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Refuses_host_and_dev_runner_on_different_databases()
    {
        var other = new NpgsqlConnectionStringBuilder(Local) { Database = "other_dev" }.ConnectionString;

        var resolve = () => SetupConnections.Resolve(Local, other, null, () => Local);

        resolve.Should().Throw<InvalidOperationException>().WithMessage("*different databases*");
    }
}
