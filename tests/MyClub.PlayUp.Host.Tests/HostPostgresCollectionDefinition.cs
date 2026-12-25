// -----------------------------------------------------------------------
// <copyright file="HostPostgresCollectionDefinition.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Xunit;

namespace MyClub.PlayUp.Host.Tests;

[CollectionDefinition("host-postgres-1")]
public sealed class HostPostgresCollectionDefinition : ICollectionFixture<HostPostgresFixture>;

[CollectionDefinition("host-postgres-2")]
public sealed class HostPostgres2CollectionDefinition : ICollectionFixture<HostPostgresFixture>;

[CollectionDefinition("host-postgres-3")]
public sealed class HostPostgres3CollectionDefinition : ICollectionFixture<HostPostgresFixture>;

[CollectionDefinition("host-postgres-4")]
public sealed class HostPostgres4CollectionDefinition : ICollectionFixture<HostPostgresFixture>;
