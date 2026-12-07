// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Validation;

/// <summary>
/// Accepts a list of one to as many source kinds as exist, each a defined value and none twice. The error text names the field, never
/// the submitted values.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class SourceKindListAttribute() : ValidationAttribute(DefaultMessage)
{
    private const string DefaultMessage = "The field {0} must list one or more known source kinds, each once.";

    public override bool IsValid(object? value) =>
        value is IReadOnlyCollection<SourceKind> kinds
        && kinds.Count > 0
        && kinds.Count <= Enum.GetValues<SourceKind>().Length
        && kinds.All(kind => Enum.IsDefined(kind))
        && kinds.Distinct().Count() == kinds.Count;
}
