// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Domain.Services.Assistant;

/// <summary>
/// Decides whether the owner's raw message confirms the open action card: after removing white space at both ends and punctuation at
/// the end, in lower case and the composed Unicode form, it must be one of <see cref="AssistantConfirmationWords.All"/>. Nothing else
/// is removed, so an invisible character (zero width, direction mark) inside or around the word makes it no match.
/// </summary>
public static class AssistantConfirmationMatcher
{
    private static readonly char[] TrailingPunctuation = ['.', '!', '?', '…', '¡', '¿', ',', ';', ':'];

    public static bool IsConfirmation(string? message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return false;
        }

        var normalised = message.Normalize(NormalizationForm.FormC).Trim();
        string previous;
        do
        {
            previous = normalised;
            normalised = normalised.TrimEnd(TrailingPunctuation).TrimEnd();
        }
        while (normalised.Length != previous.Length);

        return normalised.Length > 0 && AssistantConfirmationWords.All.Contains(normalised.ToLowerInvariant());
    }
}
