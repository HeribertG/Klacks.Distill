// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Returns the Slack app manifest text. Sends nothing anywhere.
/// </summary>
/// <param name="source">Holds the manifest</param>
public sealed class GetSlackAppManifestQueryHandler(ISlackAppManifestSource source) : IRequestHandler<GetSlackAppManifestQuery, string>
{
    public Task<string> Handle(GetSlackAppManifestQuery request, CancellationToken cancellationToken) => Task.FromResult(source.Read());
}
