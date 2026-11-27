// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Infrastructure.Slack;

/// <summary>
/// Checks a user token: a token that is not a well-formed user token (<see cref="SlackTokenRules.IsUserToken"/>: prefix, visible ASCII
/// only, length) is refused before anything is sent. Then <c>auth.test</c> gives the identity (an answer without both the team id and
/// the user id is a failure of Slack, never a valid identity), and one probe each for the conversation list, the search and the user
/// lookup finds missing scopes (a granted-scopes header is not relied on). A refused token stops at once; a missing scope is collected
/// and named from <see cref="SlackApiMethods.ScopesByMethod"/>; a search restricted by an Enterprise Grid does not refuse the token
/// (the pass degrades it later); a rate limit or any other failure stops with its kind. Read-only: no write method exists in the client.
/// </summary>
/// <param name="client">The read-only Slack client</param>
public sealed class SlackTokenVerifier(SlackApiClient client) : ISlackTokenVerifier
{
    private const int FirstPage = 1;

    public async Task<SlackTokenCheck> VerifyAsync(Guid accountId, string userToken, CancellationToken cancellationToken)
    {
        if (!SlackTokenRules.IsUserToken(userToken))
        {
            return SlackTokenCheck.Refused();
        }

        var auth = await client.AuthTestAsync(accountId, userToken, cancellationToken);
        if (!auth.IsOk)
        {
            return FromFailure(auth.Kind, auth.RetryAfterSeconds);
        }

        var identity = auth.Value;
        var missing = new List<string>();

        var conversations = await client.ListDirectConversationsAsync(accountId, userToken, null, SlackDefaults.ProbeLimit, cancellationToken);
        if (Stop(conversations.Kind, conversations.RetryAfterSeconds, SlackApiMethods.UsersConversations, missing) is { } stopped)
        {
            return stopped;
        }

        var mentionQuery = string.Format(CultureInfo.InvariantCulture, SlackApiConstants.MentionQueryFormat, identity.UserId);
        var search = await client.SearchMessagesAsync(accountId, userToken, mentionQuery, FirstPage, SlackDefaults.ProbeLimit, cancellationToken);
        if (Stop(search.Kind, search.RetryAfterSeconds, SlackApiMethods.SearchMessages, missing) is { } searchStopped)
        {
            return searchStopped;
        }

        var user = await client.UserDisplayNameAsync(accountId, userToken, identity.UserId, cancellationToken);
        if (Stop(user.Kind, user.RetryAfterSeconds, SlackApiMethods.UsersInfo, missing) is { } userStopped)
        {
            return userStopped;
        }

        return missing.Count > 0 ? SlackTokenCheck.Missing(missing.Distinct(StringComparer.Ordinal).ToList()) : SlackTokenCheck.Valid(identity);
    }

    private static SlackTokenCheck? Stop(SlackCallKind kind, int? retryAfterSeconds, string method, List<string> missing)
    {
        switch (kind)
        {
            case SlackCallKind.Ok:
            case SlackCallKind.SearchUnavailable:
            case SlackCallKind.ConversationGone:
                return null;
            case SlackCallKind.MissingScope:
                missing.AddRange(SlackApiMethods.ScopesByMethod[method]);
                return null;
            default:
                return FromFailure(kind, retryAfterSeconds);
        }
    }

    private static SlackTokenCheck FromFailure(SlackCallKind kind, int? retryAfterSeconds) => kind switch
    {
        SlackCallKind.SignInRequired => SlackTokenCheck.Refused(),
        SlackCallKind.RateLimited => SlackTokenCheck.Limited(retryAfterSeconds ?? SlackApiConstants.DefaultRetryAfterSeconds),
        _ => SlackTokenCheck.Unavailable(),
    };
}
