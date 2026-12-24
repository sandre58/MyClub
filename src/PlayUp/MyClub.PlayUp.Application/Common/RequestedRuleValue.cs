// -----------------------------------------------------------------------
// <copyright file="RequestedRuleValue.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;

namespace MyClub.PlayUp.Application;

/// <summary>
/// Builds rule values taken from a request, where a Domain refusal means the request itself is wrong.
/// </summary>
public static class RequestedRuleValue
{
    /// <summary>
    /// Runs <paramref name="build" /> and reports a Domain refusal as an invalid request under the same code.
    /// </summary>
    /// <typeparam name="T">The rule value type.</typeparam>
    /// <param name="build">Constructs the value; must not read stored state in a way that can refuse.</param>
    /// <returns>The built value.</returns>
    public static T Build<T>(Func<T> build)
    {
        ArgumentNullException.ThrowIfNull(build);
        try
        {
            return build();
        }
        catch (DomainException ex) when (ex.Code is { } code)
        {
            throw new ApplicationFailureException(ex.Message, code, ApplicationErrorCategory.Invalid);
        }
    }
}
