// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The session a request was validated against.
/// </summary>
/// <param name="Id">The row id of the session (device list, sign-out of this device)</param>
/// <param name="AuthenticatedUtc">The last real sign-in of the session, the base of the freshness rule</param>
public sealed record ValidatedOwnerSession(Guid Id, DateTime AuthenticatedUtc);
