// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;
using Klacks.Distill.Api.Application.Validation;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The icon of an account. The property must be present: a body without it is refused, so that a typo never clears the icon. An
/// explicit null clears it ("default by kind"); any other value must be one of the allowed keys.
/// </summary>
public sealed class AccountIconInput
{
    [JsonRequired]
    [AccountIconKey]
    public string? IconKey { get; set; }
}
