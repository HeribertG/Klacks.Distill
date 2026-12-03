// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// Who a Misskey access token belongs to, from the answer of the MiAuth check. The id passed <see cref="Services.MisskeyId"/>, the
/// name is cleaned. Its string form shows neither the id nor the name.
/// </summary>
/// <param name="UserId">The owner's user id on that server</param>
/// <param name="UserName">The owner's user name on that server</param>
public sealed record MisskeyIdentity(string UserId, string UserName)
{
    private bool PrintMembers(StringBuilder builder) => false;
}
