// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Self-committing counter of the fallback uses of the setup playbooks, without any content. Counting is one statement of its own
/// and saves nothing else the unit of work holds.
/// </summary>
public interface ISetupFallbackUseRepository
{
    Task CountAsync(
        SourceKind kind, string playbookKey, string error, SetupFallbackReason reason, DateTime usedUtc, CancellationToken cancellationToken);

    Task<IReadOnlyList<SetupFallbackUse>> ListAsync(CancellationToken cancellationToken);
}
