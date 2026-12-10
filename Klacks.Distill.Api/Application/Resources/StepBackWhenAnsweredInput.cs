// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// Whether the notes of an account step back once the owner has answered the mail in its source. The property must be present and
/// true or false: a body without it, with null or with another type is refused, so that a typo never switches it.
/// </summary>
public sealed class StepBackWhenAnsweredInput
{
    [JsonRequired]
    [Required]
    public bool? Enabled { get; set; }
}
