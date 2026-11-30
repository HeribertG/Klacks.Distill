// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Turns the final text of a search model into proposals. The text is untrusted data: only the fixed JSON shape
/// <c>{"candidates":[{"name","baseUrl","docsUrl","requiresApiKey"}]}</c> counts (one surrounding code fence is allowed); anything else is
/// not valid. Every other field and every other URL in the answer is ignored. The first <see cref="WebSearchLimits.MaxCandidates"/>
/// candidates that pass are kept, later ones count as too many. A candidate is dropped alone, with its reason, when it has the wrong
/// shape, a name that is empty after <see cref="TextSanitizer.CleanName"/> or longer than <see cref="WebSearchLimits.NameMaxLength"/>,
/// an endpoint or a docs text over <see cref="WebSearchLimits.UrlMaxLength"/> or an endpoint that breaks
/// <see cref="WebProviderUrlRule"/>, or a host that gives no provider id. A docs page that breaks the rule only becomes null. The
/// provider id is always derived from the host by Distill; a missing key flag means a key is needed.
/// </summary>
internal static class WebProviderAnswerParser
{
    private const string FenceMarker = "```";
    private const char LineBreak = '\n';
    private const string CandidatesProperty = "candidates";
    private const string NameProperty = "name";
    private const string BaseUrlProperty = "baseUrl";
    private const string DocsUrlProperty = "docsUrl";
    private const string RequiresApiKeyProperty = "requiresApiKey";

    internal static WebProviderParse Parse(string? text)
    {
        var rejected = new Dictionary<WebCandidateRejection, int>();
        var proposals = new List<WebProviderProposal>();
        var json = Unwrap(text);
        if (json.Length == 0 || !TryOpen(json, out var document))
        {
            return new WebProviderParse(false, proposals, rejected);
        }

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty(CandidatesProperty, out var candidates)
                || candidates.ValueKind != JsonValueKind.Array)
            {
                return new WebProviderParse(false, proposals, rejected);
            }

            foreach (var candidate in candidates.EnumerateArray())
            {
                if (proposals.Count >= WebSearchLimits.MaxCandidates)
                {
                    Count(rejected, WebCandidateRejection.TooMany);
                    continue;
                }

                var proposal = ProposalOf(candidate, out var rejection);
                if (proposal is null)
                {
                    Count(rejected, rejection);
                }
                else
                {
                    proposals.Add(proposal);
                }
            }
        }

        return new WebProviderParse(true, proposals, rejected);
    }

    private static WebProviderProposal? ProposalOf(JsonElement candidate, out WebCandidateRejection rejection)
    {
        rejection = WebCandidateRejection.BadShape;
        if (candidate.ValueKind != JsonValueKind.Object
            || !TryText(candidate, NameProperty, required: true, out var rawName)
            || !TryText(candidate, BaseUrlProperty, required: true, out var rawBaseUrl)
            || !TryText(candidate, DocsUrlProperty, required: false, out var rawDocsUrl)
            || !TryFlag(candidate, out var requiresApiKey))
        {
            return null;
        }

        var name = TextSanitizer.CleanName(rawName, rawName!.Length);
        if (name.Length == 0 || name.Length > WebSearchLimits.NameMaxLength)
        {
            rejection = WebCandidateRejection.BadName;
            return null;
        }

        var docsTooLong = rawDocsUrl is not null && rawDocsUrl.Trim().Length > WebSearchLimits.UrlMaxLength;
        var baseUrl = docsTooLong ? null : WebProviderUrlRule.NormalizeBaseUrl(rawBaseUrl);
        if (baseUrl is null)
        {
            rejection = WebCandidateRejection.BadUrl;
            return null;
        }

        var providerId = WebProviderUrlRule.ProviderIdOf(baseUrl);
        if (providerId is null)
        {
            rejection = WebCandidateRejection.BadId;
            return null;
        }

        return new WebProviderProposal(providerId, name, baseUrl, WebProviderUrlRule.NormalizeDocsUrl(rawDocsUrl, baseUrl), requiresApiKey);
    }

    private static bool TryText(JsonElement candidate, string property, bool required, out string? value)
    {
        value = null;
        if (!candidate.TryGetProperty(property, out var element) || element.ValueKind == JsonValueKind.Null)
        {
            return !required;
        }

        if (element.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        value = element.GetString();
        return value is not null;
    }

    private static bool TryFlag(JsonElement candidate, out bool requiresApiKey)
    {
        requiresApiKey = true;
        if (!candidate.TryGetProperty(RequiresApiKeyProperty, out var element))
        {
            return true;
        }

        if (element.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
        {
            return false;
        }

        requiresApiKey = element.GetBoolean();
        return true;
    }

    private static bool TryOpen(string json, out JsonDocument document)
    {
        try
        {
            document = JsonDocument.Parse(json);
            return true;
        }
        catch (JsonException)
        {
            document = null!;
            return false;
        }
    }

    private static string Unwrap(string? text)
    {
        var trimmed = text?.Trim() ?? string.Empty;
        if (!trimmed.StartsWith(FenceMarker, StringComparison.Ordinal))
        {
            return trimmed;
        }

        var firstLineEnd = trimmed.IndexOf(LineBreak);
        var inner = firstLineEnd < 0 ? string.Empty : trimmed[(firstLineEnd + 1)..].Trim();
        return inner.EndsWith(FenceMarker, StringComparison.Ordinal) ? inner[..^FenceMarker.Length].Trim() : inner;
    }

    private static void Count(Dictionary<WebCandidateRejection, int> rejected, WebCandidateRejection reason) =>
        rejected[reason] = rejected.GetValueOrDefault(reason) + 1;
}
