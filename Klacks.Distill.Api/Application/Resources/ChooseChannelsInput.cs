// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Validation;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The kinds the owner picked in the guide's selection, each by its exact name.
/// </summary>
public sealed class ChooseChannelsInput
{
    [SourceKindList]
    public List<string?>? Kinds { get; set; }
}
