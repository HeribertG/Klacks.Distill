// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Application.Validation;

/// <summary>
/// Accepts no value (null) or a key of <see cref="KnownServices.All"/>, compared ordinally and case-sensitively. The error text names
/// the field, never the submitted text.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class KnownServiceKeyAttribute() : ValidationAttribute(DefaultMessage)
{
    private const string DefaultMessage = "The field {0} must be null or the key of a known service.";

    public override bool IsValid(object? value) => value is null || (value is string key && KnownServices.ByKey(key) is not null);
}
