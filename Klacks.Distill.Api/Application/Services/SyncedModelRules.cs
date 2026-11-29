// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Rules for the models the model update takes from a provider's list, whose ids and names are untrusted text. An API model id is taken
/// only as it is: not empty, at most <see cref="FieldLimits.ModelIdLength"/> characters, and unchanged by name cleaning and trimming (no
/// control, format or surrounding white-space characters); a changed id could never be called. It also holds none of <c>?</c>,
/// <c>#</c>, <c>%</c>, <c>\</c> and no <c>..</c>, because the id becomes part of a request path (<c>/</c> and <c>:</c> are kept, for
/// ids such as <c>meta-llama/llama-3.1-8b:free</c>). A name is cleaned with
/// <see cref="TextSanitizer.CleanName"/> and capped at <see cref="ModelNameMaxLength"/>; when nothing is left, the API model id stands in.
/// A new model's id is the provider id, a hyphen and a slug of the API model id (lower case; every run of other characters than a-z
/// and 0-9 becomes one hyphen), cut so that it fits the column, with "-2", "-3", … when it is taken; it is always addressable.
/// </summary>
internal static class SyncedModelRules
{
    internal const int ModelNameMaxLength = FieldLimits.NameLength;

    private const char Separator = '-';
    private const string EmptySlug = "model";
    private const int FirstNumberedSuffix = 2;
    private const string ParentSegment = "..";
    private static readonly char[] UrlBreakingCharacters = ['?', '#', '%', '\\'];

    internal static string NewModelId(string providerId, string apiModelId, Func<string, bool> isTaken)
    {
        var slug = Slug(apiModelId);
        var stem = $"{providerId.ToLowerInvariant()}{Separator}{(slug.Length == 0 ? EmptySlug : slug)}";
        var candidate = Fit(stem, string.Empty);
        for (var number = FirstNumberedSuffix; isTaken(candidate); number++)
        {
            candidate = Fit(stem, $"{Separator}{number}");
        }

        return candidate;
    }

    internal static bool IsUsableApiModelId(string apiModelId) =>
        apiModelId.Length is > 0 and <= FieldLimits.ModelIdLength
        && TextSanitizer.CleanName(apiModelId, FieldLimits.ModelIdLength) == apiModelId
        && !apiModelId.Any(char.IsWhiteSpace)
        && apiModelId.IndexOfAny(UrlBreakingCharacters) < 0
        && !apiModelId.Contains(ParentSegment, StringComparison.Ordinal);

    internal static string CleanName(string? name, string apiModelId)
    {
        var cleaned = TextSanitizer.CleanName(name, ModelNameMaxLength);
        return cleaned.Length > 0 ? cleaned : TextSanitizer.CleanName(apiModelId, ModelNameMaxLength);
    }

    private static string Slug(string apiModelId)
    {
        var builder = new StringBuilder(apiModelId.Length);
        foreach (var character in apiModelId.ToLowerInvariant())
        {
            if (char.IsAsciiLetterLower(character) || char.IsAsciiDigit(character))
            {
                builder.Append(character);
            }
            else if (builder.Length > 0 && builder[^1] != Separator)
            {
                builder.Append(Separator);
            }
        }

        return builder.ToString().TrimEnd(Separator);
    }

    private static string Fit(string stem, string suffix)
    {
        var room = FieldLimits.ModelIdLength - suffix.Length;
        var head = stem.Length <= room ? stem : stem[..room].TrimEnd(Separator);
        return head + suffix;
    }
}
