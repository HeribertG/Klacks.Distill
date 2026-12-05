// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// A session just opened by a sign-in: the row id (for the sign-in log and the device list) and the random session id for the cookie.
/// The string form prints neither.
/// </summary>
/// <param name="Id">The row id of the session</param>
/// <param name="PlainToken">The session id for the cookie, and nowhere else</param>
public sealed record OpenedOwnerSession(Guid Id, string PlainToken)
{
    private bool PrintMembers(StringBuilder builder) => false;
}
