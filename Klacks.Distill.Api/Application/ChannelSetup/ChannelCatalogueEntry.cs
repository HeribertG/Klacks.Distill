// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.ChannelSetup;

/// <summary>
/// One kind of channel the guide offers.
/// </summary>
/// <param name="Kind">The source kind</param>
/// <param name="NameKey">UI key of its name (the existing key of the add dialog)</param>
/// <param name="NeedKey">UI key of the one line "what you need" in the selection</param>
/// <param name="HelpKey">UI key of the short help text (at most three sentences, never a value, only where to find it)</param>
/// <param name="Helper">The helper network the kind needs, null when it needs none</param>
public sealed record ChannelCatalogueEntry(SourceKind Kind, string NameKey, string NeedKey, string HelpKey, HelperNetwork? Helper);
