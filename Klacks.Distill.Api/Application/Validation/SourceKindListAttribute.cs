// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Application.ChannelSetup;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Validation;

/// <summary>
/// Accepts a list of one to as many source kinds as exist, each the exact name of a kind (no number, no other case) and none twice.
/// The error text names the field, never the submitted values.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class SourceKindListAttribute() : ValidationAttribute(DefaultMessage)
{
    private const string DefaultMessage = "The field {0} must list one or more known source kinds, each once.";

    public override bool IsValid(object? value) =>
        value is IReadOnlyCollection<string?> names
        && names.Count > 0
        && names.Count <= Enum.GetValues<SourceKind>().Length
        && names.All(name => SourceKindNames.TryParseExact(name, out _))
        && names.Distinct(StringComparer.Ordinal).Count() == names.Count;
}
