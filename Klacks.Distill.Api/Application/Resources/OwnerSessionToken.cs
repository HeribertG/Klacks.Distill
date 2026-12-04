// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// A newly made session id: <see cref="PlainToken"/> goes into the cookie (and nowhere else), <see cref="Hash"/> into the database. The
/// string form prints neither.
/// </summary>
/// <param name="PlainToken">The random session id in Base64url, the value of the <c>distill:sid</c> claim</param>
/// <param name="Hash">Lower-case hex SHA-256 of <paramref name="PlainToken"/></param>
public sealed record OwnerSessionToken(string PlainToken, string Hash)
{
    private bool PrintMembers(StringBuilder builder) => false;
}
