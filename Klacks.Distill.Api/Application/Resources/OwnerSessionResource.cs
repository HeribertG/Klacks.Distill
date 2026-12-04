// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// One active session in the device list. Never carries the session id of the cookie or its hash.
/// </summary>
/// <param name="Id">The row id, used to sign this device out</param>
/// <param name="Platform">The platform from the closed vocabulary</param>
/// <param name="Browser">The browser from the closed vocabulary</param>
/// <param name="AuthMethod">How the session was signed in</param>
/// <param name="CreatedUtc">The sign-in</param>
/// <param name="LastSeenUtc">The last request (written at most once a minute)</param>
/// <param name="CreatedIp">The client address of the sign-in, or null</param>
/// <param name="Current">True for the session of the asking request</param>
public sealed record OwnerSessionResource(
    Guid Id,
    DevicePlatform Platform,
    DeviceBrowser Browser,
    OwnerAuthMethod AuthMethod,
    DateTime CreatedUtc,
    DateTime LastSeenUtc,
    string? CreatedIp,
    bool Current);
