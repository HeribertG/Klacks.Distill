// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// The fixed words the Misskey authorisation routes answer with. The polled <c>state</c> and the <c>reason</c> of a refused start are
/// always one of these constants (never an enum name and never text of a server), so the browser contract does not depend on how
/// enums are serialised.
/// </summary>
public static class MisskeyWireWords
{
    public const string StatePending = "pending";
    public const string StateCreated = "created";
    public const string StateRenewed = "renewed";
    public const string StateExpired = "expired";
    public const string StateAlreadyExists = "alreadyExists";
    public const string StateWrongAccount = "wrongAccount";
    public const string StateMissingPermission = "missingPermission";
    public const string StateRateLimited = "rateLimited";
    public const string StateFailed = "failed";

    public const string ReasonNotMisskey = "notMisskey";
    public const string ReasonTooOld = "tooOld";

    public static string StateOf(MisskeyAuthorisationState state) => state switch
    {
        MisskeyAuthorisationState.Pending => StatePending,
        MisskeyAuthorisationState.Created => StateCreated,
        MisskeyAuthorisationState.Renewed => StateRenewed,
        MisskeyAuthorisationState.Expired => StateExpired,
        MisskeyAuthorisationState.AlreadyExists => StateAlreadyExists,
        MisskeyAuthorisationState.WrongAccount => StateWrongAccount,
        MisskeyAuthorisationState.MissingPermission => StateMissingPermission,
        MisskeyAuthorisationState.RateLimited => StateRateLimited,
        _ => StateFailed,
    };

    public static string? ReasonOf(StartMisskeyAuthorisationResult result) => result switch
    {
        StartMisskeyAuthorisationResult.NotMisskey => ReasonNotMisskey,
        StartMisskeyAuthorisationResult.TooOld => ReasonTooOld,
        _ => null,
    };
}
