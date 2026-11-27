// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The new display name of an account: required (an empty or white-space-only text is refused) and at most
/// <see cref="FieldLimits.NameLength"/> characters, like the name on create. The handler cleans it with
/// <see cref="Domain.Services.AccountDisplayNameRule"/>.
/// </summary>
public sealed class AccountDisplayNameInput
{
    [Required]
    [MaxLength(FieldLimits.NameLength)]
    public string DisplayName { get; set; } = string.Empty;
}
