// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// Who a Discourse user API key belongs to, from <c>session/current.json</c>. The id passed <see cref="Services.DiscourseId"/>, the
/// name is cleaned. Its string form shows neither the id nor the name.
/// </summary>
/// <param name="UserId">The owner's user id on that forum</param>
/// <param name="UserName">The owner's user name on that forum</param>
public sealed record DiscourseIdentity(string UserId, string UserName)
{
    private bool PrintMembers(StringBuilder builder) => false;
}
