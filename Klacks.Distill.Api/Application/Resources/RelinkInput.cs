// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using System.Text;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The body of a re-link of an existing account: the method and, for a pairing code, the phone number. The string form never shows
/// the phone number.
/// </summary>
public sealed record RelinkInput
{
    [Required]
    [EnumDataType(typeof(LinkMethod))]
    public LinkMethod? Method { get; init; }

    [RegularExpression(LinkedDeviceInputRules.PhonePattern)]
    public string? Phone { get; init; }

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Method)).Append(" = ").Append(Method);
        return true;
    }
}
