// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// The single row of <c>microsoft_sign_in_setting</c> (<see cref="SingleRowIds.MicrosoftSignInSetting"/>): the Microsoft application
/// id the owner entered in the browser. No row means that the configured id applies.
/// </summary>
public class MicrosoftSignInSetting
{
    public int Id { get; set; }

    public string ClientId { get; set; } = string.Empty;

    public DateTime UpdatedUtc { get; set; }
}
