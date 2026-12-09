// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// How often a setup playbook handed over to the free AI, or the owner asked the assistant during a playbook, counted per kind of
/// channel, playbook, error and reason. The row carries no content: no address, no text of the owner and no answer of the model.
/// </summary>
public class SetupFallbackUse
{
    public long Id { get; set; }

    public SourceKind Kind { get; set; }

    public string PlaybookKey { get; set; } = string.Empty;

    public string Error { get; set; } = string.Empty;

    public SetupFallbackReason Reason { get; set; }

    public int Uses { get; set; }

    public DateTime LastUsedUtc { get; set; }
}
