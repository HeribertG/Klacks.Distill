// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.Graph;

/// <summary>
/// Fixed values of the one Microsoft Graph request Distill makes: list messages of the signed-in user, filtered by Message-ID, at
/// most two, only id and webLink (never a body field). The only file besides the identity constants that names the Graph host.
/// </summary>
internal static class GraphApiConstants
{
    internal const string HttpClientName = "MicrosoftGraph";
    internal const string BaseAddress = "https://graph.microsoft.com/v1.0/";
    internal const string MessagesPath = "me/messages";
    internal const string SelectedFields = "id,webLink";
    internal const int MaxMatches = 2;
    internal const string QueryFormat = "?$select={0}&$top={1}&$filter={2}";
    internal const string FilterPrefix = "internetMessageId eq '";
    internal const string FilterSuffix = SingleQuote;
    internal const string FilterFormat = FilterPrefix + "{0}" + FilterSuffix;
    internal const string SingleQuote = "'";
    internal const string DoubledQuote = "''";
    internal const int HttpTimeoutSeconds = 30;
    internal const long MaxResponseBytes = 64 * 1024;
    internal const string ValueProperty = "value";
    internal const string WebLinkProperty = "webLink";
    internal const string LookupOperation = "FindWebLink";
}
