// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// A counter of fallback uses that keeps every call and can be made to fail, so a test sees what was counted and that a failing
/// counter stops nothing.
/// </summary>
internal sealed class RecordingFallbackUses : ISetupFallbackUseRepository
{
    internal List<(SourceKind Kind, string PlaybookKey, string Error, SetupFallbackReason Reason)> Calls { get; } = [];

    internal bool Throws { get; set; }

    public Task CountAsync(
        SourceKind kind, string playbookKey, string error, SetupFallbackReason reason, DateTime usedUtc, CancellationToken cancellationToken)
    {
        if (Throws)
        {
            throw new InvalidOperationException("The counter is down.");
        }

        Calls.Add((kind, playbookKey, error, reason));
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<SetupFallbackUse>> ListAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<SetupFallbackUse>>([]);
}
