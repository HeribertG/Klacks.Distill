// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Mastodon;
using Klacks.Distill.Api.Infrastructure.Network;

namespace Klacks.Distill.Api.Infrastructure.Misskey;

/// <summary>
/// The complete list of Misskey paths Distill may call: six POST requests, all read-only and none with a query. Misskey reads are
/// POST with a JSON body, so every route carries a body rule: <c>markAsRead</c> must be the literal <c>false</c> (the server's default
/// is true and would mark the owner's notifications read), <c>includeTypes</c> must be exactly mention, reply and quote, the chat
/// history must ask for no rooms, and every other key, a repeated key or a token in the body is refused before anything is sent. The
/// check of a MiAuth session carries no body at all. Ids must pass <see cref="MisskeyId"/>, the session <see cref="MisskeySession"/>;
/// the host must be in its normalised form.
/// </summary>
internal static class MisskeyApiPaths
{
    internal const string SessionPlaceholder = "{session}";
    internal const string Meta = "api/meta";
    internal const string CheckTemplate = "api/miauth/{session}/check";
    internal const string Notifications = "api/i/notifications";
    internal const string ChatHistory = "api/chat/history";
    internal const string NoteShow = "api/notes/show";
    internal const string ChatMessageShow = "api/chat/messages/show";

    internal static readonly RequestBodyRule MetaBody = Rule(
        new() { [MisskeyApiConstants.DetailField] = JsonValueRules.IsFalse }, MisskeyApiConstants.DetailField);

    internal static readonly RequestBodyRule NotificationsBody = Rule(
        new()
        {
            [MisskeyApiConstants.LimitField] = JsonValueRules.IsIntegerIn(MisskeyDefaults.ProbeLimit, MisskeyDefaults.PageSize),
            [MisskeyApiConstants.MarkAsReadField] = JsonValueRules.IsFalse,
            [MisskeyApiConstants.IncludeTypesField] = JsonValueRules.IsExactStringArray([.. MisskeyNotificationTypes.Addressed]),
            [MisskeyApiConstants.SinceIdField] = JsonValueRules.IsStringMatching(MisskeyId.IsId),
            [MisskeyApiConstants.UntilIdField] = JsonValueRules.IsStringMatching(MisskeyId.IsId),
        },
        MisskeyApiConstants.LimitField, MisskeyApiConstants.MarkAsReadField, MisskeyApiConstants.IncludeTypesField);

    internal static readonly RequestBodyRule ChatHistoryBody = Rule(
        new()
        {
            [MisskeyApiConstants.LimitField] = JsonValueRules.IsIntegerIn(MisskeyDefaults.ProbeLimit, MisskeyDefaults.ChatPartnerLimit),
            [MisskeyApiConstants.RoomField] = JsonValueRules.IsFalse,
        },
        MisskeyApiConstants.LimitField, MisskeyApiConstants.RoomField);

    internal static readonly RequestBodyRule NoteShowBody = Rule(
        new() { [MisskeyApiConstants.NoteIdField] = JsonValueRules.IsStringMatching(MisskeyId.IsId) }, MisskeyApiConstants.NoteIdField);

    internal static readonly RequestBodyRule ChatMessageShowBody = Rule(
        new() { [MisskeyApiConstants.MessageIdField] = JsonValueRules.IsStringMatching(MisskeyId.IsId) }, MisskeyApiConstants.MessageIdField);

    internal static readonly ReadOnlyHttpAllowList AllowList = new(
        [
            new AllowedRoute(HttpMethod.Post, Meta, Body: MetaBody),
            new AllowedRoute(HttpMethod.Post, CheckTemplate, Body: RequestBodyRule.Empty),
            new AllowedRoute(HttpMethod.Post, Notifications, Body: NotificationsBody),
            new AllowedRoute(HttpMethod.Post, ChatHistory, Body: ChatHistoryBody),
            new AllowedRoute(HttpMethod.Post, NoteShow, Body: NoteShowBody),
            new AllowedRoute(HttpMethod.Post, ChatMessageShow, Body: ChatMessageShowBody),
        ],
        new Dictionary<string, Func<string, bool>>(StringComparer.Ordinal) { [SessionPlaceholder] = MisskeySession.IsSession },
        MastodonApiPaths.IsNormalisedHost,
        MisskeyApiConstants.MaxRequestBodyBytes);

    internal static readonly IReadOnlySet<string> NoQueryKeys = new HashSet<string>(StringComparer.Ordinal);

    internal static string CheckPath(string session) =>
        CheckTemplate.Replace(SessionPlaceholder, session, StringComparison.Ordinal);

    private static RequestBodyRule Rule(Dictionary<string, Func<JsonElement, bool>> properties, params string[] required) =>
        new(new Dictionary<string, Func<JsonElement, bool>>(properties, StringComparer.Ordinal), new HashSet<string>(required, StringComparer.Ordinal));
}
