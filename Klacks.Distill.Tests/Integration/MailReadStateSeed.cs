// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Microsoft.EntityFrameworkCore;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// Seeds mail notes with a given external id ("validity:uid") for the read-state tests and reads one back by account and external
/// id. Each call commits in its own context.
/// </summary>
internal static class MailReadStateSeed
{
    private const int NoteLifetimeDays = 90;
    private const int Importance = 3;

    internal static async Task NoteAsync(
        Guid accountId, string externalId, DateTime receivedUtc, Action<MessageNote>? facts = null, string? internetMessageId = null)
    {
        var reference = new MessageRef
        {
            Id = Guid.NewGuid(), SourceAccountId = accountId, ExternalId = externalId, Platform = MessagePlatform.Mail,
            SenderName = "Anna", SenderAddress = "anna@example.org", Subject = "Subject", ReceivedUtc = receivedUtc,
            State = ProcessingState.Distilled, CreatedUtc = receivedUtc, InternetMessageId = internetMessageId,
        };
        var note = new MessageNote
        {
            Id = Guid.NewGuid(), MessageRefId = reference.Id, Topic = "Topic", Gist = "Gist", Importance = Importance,
            Kind = NoteKind.Request, Reason = "Reason", Language = "en", CreatedUtc = receivedUtc,
            ExpiresUtc = receivedUtc.AddDays(NoteLifetimeDays),
        };
        facts?.Invoke(note);
        await using var context = TestDatabase.CreateContext();
        context.MessageRefs.Add(reference);
        context.MessageNotes.Add(note);
        await context.SaveChangesAsync();
    }

    internal static async Task<MessageNote> ReadAsync(Guid accountId, string externalId)
    {
        await using var context = TestDatabase.CreateContext();
        var referenceId = await context.MessageRefs
            .Where(reference => reference.SourceAccountId == accountId && reference.ExternalId == externalId)
            .Select(reference => reference.Id)
            .SingleAsync();
        return await context.MessageNotes.AsNoTracking().SingleAsync(note => note.MessageRefId == referenceId);
    }
}
