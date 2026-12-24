// -----------------------------------------------------------------------
// <copyright file="UnixPermissionsIntegrationFactAttribute.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Xunit;

namespace MyClub.PlayUp.Host.Tests;

/// <summary>
/// Integration test that relies on Unix file permissions, which Windows and root do not enforce.
/// </summary>
public sealed class UnixPermissionsIntegrationFactAttribute : FactAttribute
{
    public UnixPermissionsIntegrationFactAttribute() =>
        Skip = OperatingSystem.IsWindows() || Environment.IsPrivilegedProcess
            ? "Unix file permissions are not enforced for this process."
            : IntegrationFactAttribute.SkipReason();
}
