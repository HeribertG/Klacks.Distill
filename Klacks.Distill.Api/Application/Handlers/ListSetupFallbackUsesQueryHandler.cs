// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Answers the counter of fallback uses of the setup playbooks, the most used rows first.
/// </summary>
/// <param name="uses">Reads the counter</param>
public sealed class ListSetupFallbackUsesQueryHandler(ISetupFallbackUseRepository uses)
    : IRequestHandler<ListSetupFallbackUsesQuery, IReadOnlyList<SetupFallbackUseView>>
{
    public async Task<IReadOnlyList<SetupFallbackUseView>> Handle(ListSetupFallbackUsesQuery request, CancellationToken cancellationToken) =>
        [.. (await uses.ListAsync(cancellationToken)).Select(use =>
            new SetupFallbackUseView(use.Kind.ToString(), use.PlaybookKey, use.Error, use.Reason.ToString(), use.Uses, use.LastUsedUtc))];
}
