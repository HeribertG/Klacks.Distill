// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// A running action transaction: commit stores everything written in it; disposing it without a commit rolls everything back.
/// </summary>
public interface IAssistantActionTransaction : IAsyncDisposable
{
    Task CommitAsync(CancellationToken cancellationToken);
}
