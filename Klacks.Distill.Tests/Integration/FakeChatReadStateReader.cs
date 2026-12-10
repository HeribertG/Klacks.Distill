// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// A scripted read-state check of Telegram and Slack notes: answers the read states and the answered external ids it was given, or a
/// refused sign-in, or throws; records every request.
/// </summary>
internal sealed class FakeChatReadStateReader : IChatReadStateReader
{
    internal Dictionary<string, SourceReadState> ReadStates { get; } = new(StringComparer.Ordinal);

    internal HashSet<string> Answered { get; } = new(StringComparer.Ordinal);

    internal bool SignInRefused { get; set; }

    internal bool Throws { get; set; }

    internal List<(Guid AccountId, IReadOnlyList<ChatReadStateCandidate> Candidates)> Requests { get; } = [];

    public Task<ChatReadStateCheck> CheckReadStatesAsync(
        SourceAccount account, MailboxCredential credential, IReadOnlyList<ChatReadStateCandidate> candidates,
        CancellationToken cancellationToken)
    {
        Requests.Add((account.Id, candidates));
        if (Throws)
        {
            throw new IOException("source down");
        }

        if (SignInRefused)
        {
            return Task.FromResult(ChatReadStateCheck.RefusedSignIn);
        }

        var ids = candidates.Select(candidate => candidate.ExternalId).ToHashSet(StringComparer.Ordinal);
        return Task.FromResult(new ChatReadStateCheck(
            ReadStates.Where(pair => ids.Contains(pair.Key)).ToDictionary(StringComparer.Ordinal),
            Answered.Where(ids.Contains).ToHashSet(StringComparer.Ordinal)));
    }
}
