// -----------------------------------------------------------------------
// <copyright file="AddStageGroupResponse.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.PlayUp.Host.Contracts;

/// <summary>HTTP response after adding a group.</summary>
public sealed record AddStageGroupResponse(Guid GroupId, string Name, int Capacity);
