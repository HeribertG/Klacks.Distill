// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Api.Infrastructure.Misskey;

/// <summary>
/// The answer of a MiAuth session check that carries the access token, after the trust boundary: the token has the shape
/// <see cref="Klacks.Distill.Api.Domain.Services.MisskeyTokenRules"/> allows, the user is a local one with a valid id and a cleaned
/// name. Its string form shows none of the three.
/// </summary>
/// <param name="Token">The plain access token; the caller protects it at once and never keeps this string</param>
/// <param name="UserId">The owner's user id on that server</param>
/// <param name="UserName">The owner's cleaned user name on that server</param>
internal sealed record MisskeyCheckAnswer(string Token, string UserId, string UserName)
{
    private bool PrintMembers(StringBuilder builder) => false;
}
