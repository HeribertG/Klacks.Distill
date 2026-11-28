// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// The status of a Graph token lookup, with the access token when it is <see cref="GraphTokenStatus.Resolved"/>. A class, not a
/// record, so that its text form never shows the token.
/// </summary>
public sealed class GraphTokenResolution
{
    private GraphTokenResolution(GraphTokenStatus status, string? accessToken)
    {
        Status = status;
        AccessToken = accessToken;
    }

    public GraphTokenStatus Status { get; }

    public string? AccessToken { get; }

    public static GraphTokenResolution Resolved(string accessToken) => new(GraphTokenStatus.Resolved, accessToken);

    public static GraphTokenResolution Unresolved(GraphTokenStatus status) => new(status, null);
}
