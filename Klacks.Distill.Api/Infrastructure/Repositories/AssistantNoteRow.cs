// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Infrastructure.Repositories;

/// <summary>
/// One note with its message reference and its account, as <see cref="AssistantReadRepository"/> joins them: the reference is not
/// excluded from AI and the account's effective mode is Distill. Never handed out of the repository.
/// </summary>
internal sealed class AssistantNoteRow
{
    public MessageNote Note { get; init; } = null!;

    public MessageRef Message { get; init; } = null!;

    public SourceAccount Account { get; init; } = null!;
}
