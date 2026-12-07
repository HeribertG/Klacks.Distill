// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Validation;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The kinds the owner picked in the guide's selection.
/// </summary>
public sealed class ChooseChannelsInput
{
    [SourceKindList]
    public List<SourceKind>? Kinds { get; set; }
}
