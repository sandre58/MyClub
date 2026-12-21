// -----------------------------------------------------------------------
// <copyright file="SchedulingErrorCodes.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.PlayUp.Domain.Scheduling;

/// <summary>
/// Stable machine-readable codes for Scheduling validation and value-object failures.
/// </summary>
public static class SchedulingErrorCodes
{
    /// <summary>
    /// Gets the reserved fallback code for an invalid request.
    /// The schedule generator no longer emits it: every validation failure has its own code.
    /// It is kept so existing references compile and so clients can still recognise it.
    /// </summary>
    public const string InvalidRequest = "Scheduling.InvalidRequest";

    /// <summary>
    /// Gets the code when match contexts share a match identity. Subjects: the duplicated match ids.
    /// </summary>
    public const string DuplicateMatchContext = "Scheduling.DuplicateMatchContext";

    /// <summary>
    /// Gets the code when resource contexts share a resource identity. Subjects: the duplicated resource ids.
    /// </summary>
    public const string DuplicateResourceContext = "Scheduling.DuplicateResourceContext";

    /// <summary>
    /// Gets the code when target match ids contain a duplicate. Subjects: the duplicated match ids.
    /// </summary>
    public const string DuplicateTargetMatch = "Scheduling.DuplicateTargetMatch";

    /// <summary>
    /// Gets the code when a match has a participant that is expected but missing. Subjects: [match id].
    /// </summary>
    public const string MatchParticipantMissing = "Scheduling.MatchParticipantMissing";

    /// <summary>
    /// Gets the code when a match declares an empty list of allowed start windows. Subjects: [match id].
    /// </summary>
    public const string AllowedStartWindowsEmpty = "Scheduling.AllowedStartWindowsEmpty";

    /// <summary>
    /// Gets the code when a match's allowed start windows overlap or are adjacent. Subjects: [match id].
    /// </summary>
    public const string AllowedStartWindowsOverlap = "Scheduling.AllowedStartWindowsOverlap";

    /// <summary>
    /// Gets the code when a match allows a resource that is not in the request. Subjects: [match id, resource id].
    /// </summary>
    public const string AllowedResourceUnknown = "Scheduling.AllowedResourceUnknown";

    /// <summary>
    /// Gets the code when a resource's availability windows overlap or are adjacent. Subjects: [resource id].
    /// </summary>
    public const string ResourceAvailabilityOverlap = "Scheduling.ResourceAvailabilityOverlap";

    /// <summary>
    /// Gets the code when a target match has no scheduling context. Subjects: [match id].
    /// </summary>
    public const string TargetMatchUnknown = "Scheduling.TargetMatchUnknown";

    /// <summary>
    /// Gets the code when an existing assignment refers to a match with no scheduling context. Subjects: [match id].
    /// </summary>
    public const string ExistingAssignmentMatchUnknown = "Scheduling.ExistingAssignmentMatchUnknown";

    /// <summary>
    /// Gets the code when an existing assignment refers to a resource that is not in the request. Subjects: [resource id].
    /// </summary>
    public const string ExistingAssignmentResourceUnknown = "Scheduling.ExistingAssignmentResourceUnknown";

    /// <summary>
    /// Gets the code when a match context is neither a target nor part of an existing assignment or constraint. Subjects: [match id].
    /// </summary>
    public const string MatchContextUnused = "Scheduling.MatchContextUnused";

    /// <summary>
    /// Gets the code when a precedence refers to a match with no scheduling context. Subjects: [predecessor id, successor id].
    /// </summary>
    public const string PrecedenceEndpointUnknown = "Scheduling.PrecedenceEndpointUnknown";

    /// <summary>
    /// Gets the code when a precedence endpoint is neither fixed nor a target. Subjects: [predecessor id, successor id].
    /// </summary>
    public const string PrecedenceEndpointUnschedulable = "Scheduling.PrecedenceEndpointUnschedulable";

    /// <summary>
    /// Gets the code when precedences form a cycle. Subjects: the match ids of the cycle, in traversal order.
    /// </summary>
    public const string PrecedenceCycle = "Scheduling.PrecedenceCycle";

    /// <summary>
    /// Gets the code when a same-start constraint refers to a match with no scheduling context. Subjects: [match A id, match B id].
    /// </summary>
    public const string SameStartEndpointUnknown = "Scheduling.SameStartEndpointUnknown";

    /// <summary>
    /// Gets the code when a same-start endpoint is neither fixed nor a target. Subjects: [match A id, match B id].
    /// </summary>
    public const string SameStartEndpointUnschedulable = "Scheduling.SameStartEndpointUnschedulable";

    /// <summary>
    /// Gets the code when a minimum separation refers to a match with no scheduling context. Subjects: [match A id, match B id].
    /// </summary>
    public const string MinimumSeparationEndpointUnknown = "Scheduling.MinimumSeparationEndpointUnknown";

    /// <summary>
    /// Gets the code when a minimum separation endpoint is neither fixed nor a target. Subjects: [match A id, match B id].
    /// </summary>
    public const string MinimumSeparationEndpointUnschedulable = "Scheduling.MinimumSeparationEndpointUnschedulable";

    /// <summary>
    /// Gets the code when a fixed assignment falls outside the horizon. Subjects: [match id].
    /// </summary>
    public const string FixedOutsideHorizon = "Scheduling.FixedOutsideHorizon";

    /// <summary>
    /// Gets the code when a fixed assignment falls outside its resource's availability. Subjects: [match id].
    /// </summary>
    public const string FixedOutsideAvailability = "Scheduling.FixedOutsideAvailability";

    /// <summary>
    /// Gets the code when fixed assignments force two same-start matches to different starts. Subjects: [match id].
    /// </summary>
    public const string FixedSameStartConflict = "Scheduling.FixedSameStartConflict";

    /// <summary>
    /// Gets the code when two fixed assignments overlap on the same resource. Subjects: [match A id, match B id].
    /// </summary>
    public const string FixedOverlap = "Scheduling.FixedOverlap";

    /// <summary>
    /// Gets the code when two fixed assignments on the same resource violate the minimum gap. Subjects: [match A id, match B id].
    /// </summary>
    public const string FixedMinimumGap = "Scheduling.FixedMinimumGap";

    /// <summary>
    /// Gets the code when fixed assignments violate a precedence. Subjects: [predecessor id, successor id].
    /// </summary>
    public const string FixedPrecedenceViolation = "Scheduling.FixedPrecedenceViolation";

    /// <summary>
    /// Gets the code when fixed assignments violate a minimum separation. Subjects: the two match ids in ascending id order (the separation is normalised).
    /// </summary>
    public const string FixedSeparationViolation = "Scheduling.FixedSeparationViolation";

    /// <summary>
    /// Gets the code when a duration value is invalid.
    /// </summary>
    public const string DurationInvalid = "Scheduling.DurationInvalid";

    /// <summary>
    /// Gets the code when a time granularity value is invalid.
    /// </summary>
    public const string GranularityInvalid = "Scheduling.GranularityInvalid";

    /// <summary>
    /// Gets the code when a horizon is invalid.
    /// </summary>
    public const string HorizonInvalid = "Scheduling.HorizonInvalid";

    /// <summary>
    /// Gets the code when a time window is invalid.
    /// </summary>
    public const string TimeWindowInvalid = "Scheduling.TimeWindowInvalid";

    /// <summary>
    /// Gets the code when a schedule assignment is invalid.
    /// </summary>
    public const string AssignmentInvalid = "Scheduling.AssignmentInvalid";

    /// <summary>
    /// Gets the code when a constraint payload is invalid.
    /// </summary>
    public const string ConstraintInvalid = "Scheduling.ConstraintInvalid";

    /// <summary>
    /// Gets the code when a match scheduling context is invalid.
    /// </summary>
    public const string MatchContextInvalid = "Scheduling.MatchContextInvalid";

    /// <summary>
    /// Gets the code when a resource scheduling context is invalid.
    /// </summary>
    public const string ResourceContextInvalid = "Scheduling.ResourceContextInvalid";

    /// <summary>
    /// Gets the code when a search budget value is invalid.
    /// </summary>
    public const string SearchBudgetInvalid = "Scheduling.SearchBudgetInvalid";
}
