// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Infrastructure.Repositories;

/// <summary>
/// One note with its message reference and its account, as <see cref="NoteRowQuery"/> joins them for the UI.
/// </summary>
internal sealed class NoteRow
{
    public MessageNote Note { get; init; } = null!;

    public MessageRef Message { get; init; } = null!;

    public SourceAccount Account { get; init; } = null!;
}
