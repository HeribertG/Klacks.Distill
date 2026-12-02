// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.Network;

/// <summary>
/// The one log line of a read-only network call that did not end Ok: the route label, the account id, the kind and, for an exception,
/// its type name. Never a host, an address, an id of the provider or any content; the logger's category names the provider.
/// </summary>
internal static class NetworkCallLog
{
    /// <param name="logger">The provider client's logger</param>
    /// <param name="route">The fixed route label</param>
    /// <param name="accountId">The account the call belongs to</param>
    /// <param name="reply">The reply; nothing is logged when it is Ok</param>
    internal static void EndedIfFailed(ILogger logger, string route, Guid accountId, NetworkReply reply)
    {
        if (reply.Kind == NetworkCallKind.Ok)
        {
            return;
        }

        if (reply.ExceptionType is { } exceptionType)
        {
            logger.LogWarning(
                "Network call {Route} for source account {AccountId} ended: {Kind} ({ExceptionType})", route, accountId, reply.Kind, exceptionType);
        }
        else
        {
            logger.LogWarning("Network call {Route} for source account {AccountId} ended: {Kind}", route, accountId, reply.Kind);
        }
    }
}
