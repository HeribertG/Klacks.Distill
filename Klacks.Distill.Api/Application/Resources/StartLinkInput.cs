// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using System.Text;
using Klacks.Distill.Api.Application.Validation;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The body of a new link: the network, the method, the phone number for a pairing code (E.164), an optional display name and icon,
/// and for WhatsApp the required confirmation that this is not a Business account (design D10). The string form never shows the
/// phone number.
/// </summary>
public sealed record StartLinkInput
{
    [Required]
    [EnumDataType(typeof(HelperNetwork))]
    public HelperNetwork? Network { get; init; }

    [Required]
    [EnumDataType(typeof(LinkMethod))]
    public LinkMethod? Method { get; init; }

    [RegularExpression(LinkedDeviceInputRules.PhonePattern)]
    public string? Phone { get; init; }

    [MaxLength(FieldLimits.NameLength)]
    public string? DisplayName { get; init; }

    [AccountIconKey]
    public string? IconKey { get; init; }

    public bool NotBusinessConfirmed { get; init; }

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Network)).Append(" = ").Append(Network).Append(", ").Append(nameof(Method)).Append(" = ").Append(Method);
        return true;
    }
}
