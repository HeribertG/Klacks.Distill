// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// The fair order in which a chat pass takes its candidates (Amendment A item 2 of plan 1g1): in turns across conversations, so one
/// busy conversation never keeps the others out. Each turn takes the next candidate of every conversation that still has one; inside a
/// conversation the candidates keep their order (newest first or oldest first); within one turn they are ordered by the same order
/// key in the same direction, then by conversation id. Shared by the Slack and the Telegram pass.
/// </summary>
internal static class ChatTurns
{
    /// <param name="candidates">The candidates of all conversations</param>
    /// <param name="conversationOf">The conversation a candidate belongs to</param>
    /// <param name="orderOf">The key that orders the candidates of one conversation (a timestamp, a date and an id)</param>
    /// <param name="comparer">Compares two order keys</param>
    /// <param name="newestFirst">True for newest first (backlog), false for oldest first (later messages)</param>
    internal static IEnumerable<T> InTurns<T, TOrder>(
        IEnumerable<T> candidates, Func<T, string> conversationOf, Func<T, TOrder> orderOf, IComparer<TOrder> comparer, bool newestFirst)
    {
        var ranked = candidates
            .GroupBy(conversationOf, StringComparer.Ordinal)
            .SelectMany(conversation => (newestFirst
                    ? conversation.OrderByDescending(orderOf, comparer)
                    : conversation.OrderBy(orderOf, comparer))
                .Select((candidate, turn) => (Candidate: candidate, Turn: turn)))
            .OrderBy(item => item.Turn);
        var byOrder = newestFirst
            ? ranked.ThenByDescending(item => orderOf(item.Candidate), comparer)
            : ranked.ThenBy(item => orderOf(item.Candidate), comparer);
        return byOrder.ThenBy(item => conversationOf(item.Candidate), StringComparer.Ordinal).Select(item => item.Candidate);
    }
}
