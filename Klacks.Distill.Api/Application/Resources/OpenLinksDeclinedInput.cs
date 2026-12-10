// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The owner's "do not ask again" for the open links in Outlook of a Microsoft mailbox. The property must be present and true or
/// false: a body without it, with null or with another type is refused, so that a typo never switches it.
/// </summary>
public sealed class OpenLinksDeclinedInput
{
    [JsonRequired]
    [Required]
    public bool? Declined { get; set; }
}
