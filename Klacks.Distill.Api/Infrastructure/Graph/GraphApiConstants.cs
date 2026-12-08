// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.Graph;

/// <summary>
/// Fixed values of the Microsoft Graph requests Distill makes: list messages of the signed-in user, filtered by Message-ID, at most
/// <see cref="MaxMatches"/>, only id, webLink, parentFolderId and receivedDateTime (never a body field); and, only when one mail lies in several
/// folders, the id of the well-known folder Inbox or Deleted Items. The only file besides the identity constants that names the
/// Graph host.
/// </summary>
internal static class GraphApiConstants
{
    internal const string HttpClientName = "MicrosoftGraph";
    internal const string BaseAddress = "https://graph.microsoft.com/v1.0/";
    internal const string MessagesPath = "me/messages";
    internal const string SelectedFields = "id,webLink,parentFolderId,receivedDateTime";
    internal const int MaxMatches = 10;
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
    internal const string ParentFolderIdProperty = "parentFolderId";
    internal const string ReceivedDateTimeProperty = "receivedDateTime";
    internal const string IdProperty = "id";
    internal const string LookupOperation = "FindWebLink";
    internal const string FolderOperation = "FindWellKnownFolder";
    internal const string MailFoldersPath = "me/mailFolders/";
    internal const string InboxFolder = "inbox";
    internal const string DeletedItemsFolder = "deleteditems";
    internal const string FolderSelectedFields = IdProperty;
    internal const string FolderQueryFormat = "?$select={0}";
}
