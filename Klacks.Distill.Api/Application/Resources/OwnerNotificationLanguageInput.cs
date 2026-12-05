// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The language of the notification messages alone: the UI sends it when the owner changes the profile language, so the messages
/// follow the language of the page. Every other notification setting stays as it is. The string form names the type only.
/// </summary>
/// <param name="Language">One of the four message languages</param>
public sealed class OwnerNotificationLanguageInput
{
    [Required]
    [MaxLength(FieldLimits.NotificationLanguageLength)]
    public string? Language { get; set; }

    public override string ToString() => nameof(OwnerNotificationLanguageInput);
}
