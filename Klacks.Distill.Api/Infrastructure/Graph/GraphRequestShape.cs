// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Primitives;

namespace Klacks.Distill.Api.Infrastructure.Graph;

/// <summary>
/// The two Graph request shapes Distill may send, both GET on https, the host of <see cref="GraphApiConstants"/>, its default port and
/// no user info. The message lookup: the messages path, the query keys exactly <c>$select</c>, <c>$top</c> and <c>$filter</c>,
/// <c>$select</c> exactly the selected fields, <c>$top</c> exactly the match limit and <c>$filter</c> (decoded) a non-empty value in
/// the form <c>internetMessageId eq '…'</c>. The folder lookup: the path of the well-known folder Inbox or Deleted Items and the one
/// query key <c>$select</c>, exactly <c>id</c>. Anything else is refused before it is sent.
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

        var baseAddress = new Uri(GraphApiConstants.BaseAddress);
        if (uri.Scheme != Uri.UriSchemeHttps
            || !string.Equals(uri.Host, baseAddress.Host, StringComparison.OrdinalIgnoreCase)
            || !uri.IsDefaultPort
            || uri.UserInfo.Length > 0)
        {
            return false;
        }

        var query = QueryHelpers.ParseQuery(uri.Query);
        if (IsPath(uri, GraphApiConstants.MessagesPath))
        {
            return IsMessageLookup(query);
        }

        return (IsPath(uri, GraphApiConstants.MailFoldersPath + GraphApiConstants.InboxFolder)
                || IsPath(uri, GraphApiConstants.MailFoldersPath + GraphApiConstants.DeletedItemsFolder))
            && query.Count == 1
            && query.TryGetValue(SelectKey, out var select) && select.Count == 1 && select[0] == GraphApiConstants.FolderSelectedFields;
    }

    private static bool IsPath(Uri uri, string path) =>
        string.Equals(uri.AbsolutePath, new Uri(new Uri(GraphApiConstants.BaseAddress), path).AbsolutePath, StringComparison.Ordinal);

    private static bool IsMessageLookup(Dictionary<string, StringValues> query) =>
        query.Count == AllowedKeyCount
            && query.TryGetValue(SelectKey, out var select) && select.Count == 1 && select[0] == GraphApiConstants.SelectedFields
            && query.TryGetValue(TopKey, out var top) && top.Count == 1
                && top[0] == GraphApiConstants.MaxMatches.ToString(CultureInfo.InvariantCulture)
            && query.TryGetValue(FilterKey, out var filter) && filter.Count == 1 && IsMessageIdComparison(filter[0]);

    private static bool IsMessageIdComparison(string? filter) =>
        filter is not null
        && filter.Length > GraphApiConstants.FilterPrefix.Length + GraphApiConstants.FilterSuffix.Length
        && filter.StartsWith(GraphApiConstants.FilterPrefix, StringComparison.Ordinal)
        && filter.EndsWith(GraphApiConstants.FilterSuffix, StringComparison.Ordinal);
}
