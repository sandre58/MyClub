// -----------------------------------------------------------------------
// <copyright file="ApplicationErrorCategoryAttribute.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.PlayUp.Application;

/// <summary>
/// Declares the category of an <see cref="ApplicationErrorCodes"/> constant.
/// </summary>
/// <param name="category">Failure category.</param>
[AttributeUsage(AttributeTargets.Field)]
public sealed class ApplicationErrorCategoryAttribute(ApplicationErrorCategory category) : Attribute
{
    /// <summary>
    /// Gets the failure category.
    /// </summary>
    public ApplicationErrorCategory Category { get; } = category;
}
