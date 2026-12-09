// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// One row of the counter of fallback uses, as the API answers it. It carries no content.
/// </summary>
/// <param name="Kind">The kind of channel, as its name</param>
/// <param name="PlaybookKey">The key of the playbook</param>
/// <param name="Error">The error at which the playbook handed over, written as its enum type and value, or "none"</param>
/// <param name="Reason">Why the free AI was used, as the name of the reason</param>
/// <param name="Uses">How often</param>
/// <param name="LastUsedUtc">When last</param>
public sealed record SetupFallbackUseView(string Kind, string PlaybookKey, string Error, string Reason, int Uses, DateTime LastUsedUtc);
