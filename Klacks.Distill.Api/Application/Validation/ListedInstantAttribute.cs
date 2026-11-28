// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Services;

namespace Klacks.Distill.Api.Application.Validation;

/// <summary>
/// Accepts a list time (<see cref="ListedInstant.TryParseUtc"/>) that lies at most <see cref="NoteStateLimits.MaxListedAtAheadSeconds"/>
/// after the server's clock, read from the request's <see cref="TimeProvider"/>. Null passes (a <c>[Required]</c> next to it refuses
/// it). The error text names the field and the rule, never the submitted value.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class ListedInstantAttribute() : ValidationAttribute(DefaultMessage)
{
    private static readonly string DefaultMessage =
        $"The field {{0}} must be an ISO 8601 instant with Z or an offset, at most {NoteStateLimits.MaxListedAtAheadSeconds} seconds after the server's time.";

    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        if (value is null)
        {
            return ValidationResult.Success;
        }

        var clock = validationContext.GetService(typeof(TimeProvider)) as TimeProvider
            ?? throw new InvalidOperationException("The validation of a list time needs the request's TimeProvider.");
        var latestUtc = clock.GetUtcNow().UtcDateTime.AddSeconds(NoteStateLimits.MaxListedAtAheadSeconds);
        if (value is string text && ListedInstant.TryParseUtc(text, out var listedUtc) && listedUtc <= latestUtc)
        {
            return ValidationResult.Success;
        }

        return new ValidationResult(
            FormatErrorMessage(validationContext.DisplayName),
            validationContext.MemberName is { } member ? [member] : null);
    }
}
