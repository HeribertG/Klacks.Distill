// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Microsoft.AspNetCore.WebUtilities;

namespace Klacks.Distill.Api.Infrastructure.Graph;

/// <summary>
/// The one Graph request shape Distill may send: GET, https, host and path of <see cref="GraphApiConstants"/>, the query keys exactly
/// <c>$select</c>, <c>$top</c> and <c>$filter</c>, <c>$select</c> exactly the selected fields, <c>$top</c> exactly the match limit and
/// <c>$filter</c> (decoded) a non-empty value in the form <c>internetMessageId eq '…'</c>. Anything else is refused before it is sent.
/// </summary>
internal static class GraphRequestShape
{
    private const string SelectKey = "$select";
    private const string TopKey = "$top";
    private const string FilterKey = "$filter";
    private const int AllowedKeyCount = 3;

    internal static bool IsAllowed(HttpRequestMessage request)
    {
        if (request.Method != HttpMethod.Get || request.RequestUri is not { IsAbsoluteUri: true } uri)
        {
            return false;
        }

        var expected = new Uri(new Uri(GraphApiConstants.BaseAddress), GraphApiConstants.MessagesPath);
        if (uri.Scheme != Uri.UriSchemeHttps
            || !string.Equals(uri.Host, expected.Host, StringComparison.OrdinalIgnoreCase)
            || !uri.IsDefaultPort
            || uri.UserInfo.Length > 0
            || !string.Equals(uri.AbsolutePath, expected.AbsolutePath, StringComparison.Ordinal))
        {
            return false;
        }

        var query = QueryHelpers.ParseQuery(uri.Query);
        return query.Count == AllowedKeyCount
            && query.TryGetValue(SelectKey, out var select) && select.Count == 1 && select[0] == GraphApiConstants.SelectedFields
            && query.TryGetValue(TopKey, out var top) && top.Count == 1
                && top[0] == GraphApiConstants.MaxMatches.ToString(CultureInfo.InvariantCulture)
            && query.TryGetValue(FilterKey, out var filter) && filter.Count == 1 && IsMessageIdComparison(filter[0]);
    }

    private static bool IsMessageIdComparison(string? filter) =>
        filter is not null
        && filter.Length > GraphApiConstants.FilterPrefix.Length + GraphApiConstants.FilterSuffix.Length
        && filter.StartsWith(GraphApiConstants.FilterPrefix, StringComparison.Ordinal)
        && filter.EndsWith(GraphApiConstants.FilterSuffix, StringComparison.Ordinal);
}
