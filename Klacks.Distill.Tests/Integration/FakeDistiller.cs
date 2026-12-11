// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Exceptions;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Tests.Integration;

internal sealed class FakeDistiller : IMessageDistiller
{
    internal const int TokensPerCall = 100;

    internal List<long> DistilledUids { get; } = [];

    internal HashSet<long> UidsWithoutNote { get; } = [];

    internal HashSet<long> UidsThatThrow { get; } = [];

    internal HashSet<long> UidsWithUnavailableProvider { get; } = [];

    internal List<string> ApiModelIds { get; } = [];

    internal List<string> Languages { get; } = [];

    internal List<bool> BriefingSentences { get; } = [];

    internal Func<SourceMessage, DistilledNote>? NoteFactory { get; set; }

    internal string FailureMessage { get; set; } = "llm unreachable";

    internal HashSet<long> UidsRefusedAsExcluded { get; } = [];

    internal List<string> DistilledExternalIds { get; } = [];

    internal HashSet<string> ExternalIdsWithoutNote { get; } = new(StringComparer.Ordinal);

    internal List<SourceMessage> Messages { get; } = [];

    public Task<DistillOutcome> DistillAsync(
        ConfiguredLlm llm, SourceAccount account, MessageRef messageRef, SourceMessage message, string noteLanguage,
        bool briefingSentence, IReadOnlySet<string> aiExcludedExternalIds, CancellationToken cancellationToken)
    {
        DistilledUids.Add(message.Uid);
        DistilledExternalIds.Add(message.ExternalId);
        Messages.Add(message);
        ApiModelIds.Add(llm.ApiModelId);
        Languages.Add(noteLanguage);
        BriefingSentences.Add(briefingSentence);
        if (UidsRefusedAsExcluded.Contains(message.Uid))
        {
            throw new AiExcludedMessageException(messageRef.Id);
        }

        if (UidsThatThrow.Contains(message.Uid))
        {
            throw new HttpRequestException(FailureMessage);
        }

        if (UidsWithUnavailableProvider.Contains(message.Uid))
        {
            return Task.FromResult(new DistillOutcome(null, TokensPerCall, 0, ProviderUnavailable: true));
        }

        var note = UidsWithoutNote.Contains(message.Uid) || ExternalIdsWithoutNote.Contains(message.ExternalId)
            ? null
            : NoteFactory?.Invoke(message) ?? new DistilledNote($"Topic {message.Uid}", "Gist", null, null, 3, "Reason", "en", NoteKind.Notification);
        return Task.FromResult(new DistillOutcome(note, TokensPerCall, 0));
    }
}
