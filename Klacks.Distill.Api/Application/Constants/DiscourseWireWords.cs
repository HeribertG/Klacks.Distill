// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// The fixed words the Discourse authorisation routes answer with. The polled <c>state</c> and the <c>reason</c> of a refused start are
/// always one of these constants (never an enum name and never text of a forum), so the browser contract does not depend on how enums
/// are serialised.
/// </summary>
public static class DiscourseWireWords
{
    public const string StatePending = "pending";
    public const string StateCreated = "created";
    public const string StateRenewed = "renewed";
    public const string StateDenied = "denied";
    public const string StateExpired = "expired";
    public const string StateAlreadyExists = "alreadyExists";
    public const string StateWrongAccount = "wrongAccount";
    public const string StateScopeNotAllowed = "scopeNotAllowed";
    public const string StateRateLimited = "rateLimited";
    public const string StateFailed = "failed";

    public const string ReasonNotDiscourse = "notDiscourse";
    public const string ReasonNoDeviceCode = "noDeviceCode";
    public const string ReasonReadScopeNotAllowed = "readScopeNotAllowed";

    public static string StateOf(DiscourseAuthorisationState state) => state switch
    {
        DiscourseAuthorisationState.Pending => StatePending,
        DiscourseAuthorisationState.Created => StateCreated,
        DiscourseAuthorisationState.Renewed => StateRenewed,
        DiscourseAuthorisationState.Denied => StateDenied,
        DiscourseAuthorisationState.Expired => StateExpired,
        DiscourseAuthorisationState.AlreadyExists => StateAlreadyExists,
        DiscourseAuthorisationState.WrongAccount => StateWrongAccount,
        DiscourseAuthorisationState.ScopeNotAllowed => StateScopeNotAllowed,
        DiscourseAuthorisationState.RateLimited => StateRateLimited,
        _ => StateFailed,
    };

    public static string? ReasonOf(StartDiscourseAuthorisationResult result) => result switch
    {
        StartDiscourseAuthorisationResult.NotDiscourse => ReasonNotDiscourse,
        StartDiscourseAuthorisationResult.NoDeviceCode => ReasonNoDeviceCode,
        StartDiscourseAuthorisationResult.ScopeNotAllowed => ReasonReadScopeNotAllowed,
        _ => null,
    };
}
