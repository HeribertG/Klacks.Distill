// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// The state of a pending Misskey authorisation as the UI polls it. <see cref="Pending"/> and <see cref="RateLimited"/> keep the
/// attempt; every other state ends it. <see cref="Expired"/> also covers a refusal: the server's answer cannot tell a pending
/// authorisation from a denied one, so only Distill's own deadline ends the attempt.
/// </summary>
public enum MisskeyAuthorisationState
{
    Pending = 0,
    Created = 1,
    Renewed = 2,
    Expired = 3,
    AlreadyExists = 4,
    WrongAccount = 5,
    MissingPermission = 6,
    RateLimited = 7,
    Failed = 8,
}
