// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Application.Validation;

/// <summary>
/// Accepts no key (null) or one of <see cref="AccountIconKeys.All"/>, compared ordinally and case-sensitively. The error text names
/// the field, never the submitted text.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class AccountIconKeyAttribute() : ValidationAttribute(DefaultMessage)
{
    private const string DefaultMessage = "The field {0} must be null or one of the allowed icon keys.";

    public override bool IsValid(object? value) => value is null || (value is string key && AccountIconKeys.IsAllowed(key));
}
