// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Services;

namespace Klacks.Distill.Api.Application.Validation;

/// <summary>
/// Accepts a search text of at most <see cref="SearchLimits.MaxLength"/> characters after trimming and with at most
/// <see cref="SearchLimits.MaxTerms"/> words. The error text names the field and the rule, never the submitted text.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class SearchTextAttribute() : ValidationAttribute(DefaultMessage)
{
    private static readonly string DefaultMessage =
        $"The field {{0}} must have at most {SearchLimits.MaxLength} characters and at most {SearchLimits.MaxTerms} words.";

    public override bool IsValid(object? value)
    {
        if (value is not string text)
        {
            return value is null;
        }

        return text.Trim().Length <= SearchLimits.MaxLength && SearchTerms.Split(text).Count <= SearchLimits.MaxTerms;
    }
}
