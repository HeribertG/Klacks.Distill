// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// The status of a Graph token lookup, with the access token when it is <see cref="GraphTokenStatus.Resolved"/> and the stored
/// (encrypted) secret that was in the database when that token was issued, so a later refusal of the token is checked against the
/// sign-in it came from and never against a newer one. A class, not a record, so that its text form never shows the token or the secret.
/// </summary>
public sealed class GraphTokenResolution
{
    private GraphTokenResolution(GraphTokenStatus status, string? accessToken, string? usedProtectedSecret)
    {
        Status = status;
        AccessToken = accessToken;
        UsedProtectedSecret = usedProtectedSecret;
    }

    public GraphTokenStatus Status { get; }

    public string? AccessToken { get; }

    public string? UsedProtectedSecret { get; }

    public static GraphTokenResolution Resolved(string accessToken, string usedProtectedSecret) =>
        new(GraphTokenStatus.Resolved, accessToken, usedProtectedSecret);

    public static GraphTokenResolution Unresolved(GraphTokenStatus status) => new(status, null, null);
}
