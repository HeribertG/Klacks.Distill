// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Tests.LinkedDevices;
using Microsoft.EntityFrameworkCore;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// Seeds accounts, references and notes for the purge tests on the test database and reads them back. Every reference carries marker
/// texts so a test can see that a bare reference lost them.
/// </summary>
internal static class PurgeSeed
{
    internal const string SlackTeam = "T0TEAM01";
    internal const string SlackSelf = "U0SELF01";
    internal const string SenderMarker = "sender-marker-9a1c";
    internal const string SubjectMarker = "subject-marker-4d7e";
    internal const string ChatConversation = "D0DM00001";
    internal const string ChatTs = "1795766400.000001";
    internal const string MessageIdMarker = "<message-id-marker-2b9f@example.org>";

    internal static readonly DateTime Written = new(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);

    internal static string ChatId => ChatMessageId.Build(ChatConversation, ChatTs);

    internal static async Task AddMailAccountAsync(Guid id, long? uidValidity, long? lastSeenUid, bool isEnabled = true)
    {
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(new SourceAccount
        {
            Id = id, DisplayName = "Mail", Host = "imap.test", Port = 993, UseSsl = true, UserName = "user", ProtectedSecret = "x",
            Folder = "INBOX", IsEnabled = isEnabled, CreatedUtc = Written, UidValidity = uidValidity, LastSeenUid = lastSeenUid,
        });
        await context.SaveChangesAsync();
    }

    internal static async Task AddSlackAccountAsync(Guid id)
    {
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(new SourceAccount
        {
            Id = id, Kind = SourceKind.Slack, AuthKind = SourceAuthKind.SlackUserToken, DisplayName = "Slack", Host = "example.slack.com",
            UseSsl = true, UserName = "me", ProtectedSecret = "x", IsEnabled = false, CreatedUtc = Written, ExternalTeamId = SlackTeam,
            ExternalUserId = SlackSelf,
        });
        await context.SaveChangesAsync();
    }

    internal static async Task AddTelegramAccountAsync(Guid id)
    {
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(new SourceAccount
        {
            Id = id, Kind = SourceKind.Telegram, AuthKind = SourceAuthKind.TelegramSession, DisplayName = "Telegram", UseSsl = true,
            UserName = "Owner (…42)", ProtectedSecret = "x", IsEnabled = false, ProcessingMode = SourceProcessingMode.NotifyOnly,
            ExternalUserId = "42", TelegramApiId = 12345, CreatedUtc = Written,
        });
        await context.SaveChangesAsync();
    }

    internal static async Task AddLinkedDeviceAccountAsync(Guid id, SourceKind kind)
    {
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(new SourceAccount
        {
            Id = id, Kind = kind, AuthKind = SourceAuthKind.LinkedDevice, DisplayName = kind.ToString(), UserName = "Owner (…42)",
            ProtectedSecret = "x", IsEnabled = false, ProcessingMode = SourceProcessingMode.NotifyOnly,
            ExternalUserId = LinkedDeviceTestData.SelfKey, CreatedUtc = Written,
        });
        await context.SaveChangesAsync();
    }

    internal static MessagePlatform LinkedDevicePlatformOf(SourceKind kind) =>
        kind == SourceKind.WhatsApp ? MessagePlatform.WhatsApp : MessagePlatform.Signal;

    internal static async Task<Guid> AddNoteAsync(
        Guid accountId, string externalId, DateTime writtenUtc, ChatContext? chat = null, MessagePlatform platform = MessagePlatform.Mail,
        DateOnly? deadline = null, string? expectedAction = null, DateTime? referenceCreatedUtc = null, DateTime? receivedUtc = null,
        DateTime? doneUtc = null, DateTime? keptOpenUtc = null)
    {
        var referenceId = Guid.NewGuid();
        await using var context = TestDatabase.CreateContext();
        context.MessageRefs.Add(new MessageRef
        {
            Id = referenceId, SourceAccountId = accountId, ExternalId = externalId, Platform = platform, SenderName = SenderMarker,
            SenderAddress = "anna@example.org", Subject = SubjectMarker, ReceivedUtc = receivedUtc ?? writtenUtc, State = ProcessingState.Distilled,
            CreatedUtc = referenceCreatedUtc ?? writtenUtc, ChatContext = chat, ChatThreadTs = chat is null ? null : ChatTs,
            ExcludedFromAi = IsExcludedFromAi(platform), InternetMessageId = chat is null ? MessageIdMarker : null,
        });
        context.MessageNotes.Add(new MessageNote
        {
            Id = Guid.NewGuid(), MessageRefId = referenceId, Topic = "T", Gist = "G", ExpectedAction = expectedAction, Deadline = deadline,
            Importance = 5, Kind = NoteKind.Request, Reason = "R", Language = "en", CreatedUtc = writtenUtc,
            ExpiresUtc = writtenUtc.AddDays(PipelineDefaults.NoteRetentionDays), DoneUtc = doneUtc, KeptOpenUtc = keptOpenUtc,
        });
        await context.SaveChangesAsync();
        return referenceId;
    }

    internal static async Task<Guid> AddWaitingRefAsync(
        Guid accountId, string externalId, ProcessingState state, DateTime createdUtc, ChatContext? chat = null,
        MessagePlatform platform = MessagePlatform.Mail, DateTime? receivedUtc = null)
    {
        var referenceId = Guid.NewGuid();
        var bare = state == ProcessingState.Expired;
        await using var context = TestDatabase.CreateContext();
        context.MessageRefs.Add(new MessageRef
        {
            Id = referenceId, SourceAccountId = accountId, ExternalId = externalId, Platform = platform,
            SenderName = bare ? string.Empty : SenderMarker, SenderAddress = bare ? string.Empty : "anna@example.org",
            Subject = bare ? string.Empty : SubjectMarker, ReceivedUtc = receivedUtc ?? createdUtc, State = state, CreatedUtc = createdUtc,
            ChatContext = bare ? null : chat, ChatThreadTs = chat is null || bare ? null : ChatTs,
            ExcludedFromAi = IsExcludedFromAi(platform), InternetMessageId = chat is null && !bare ? MessageIdMarker : null,
        });
        await context.SaveChangesAsync();
        return referenceId;
    }

    private static bool IsExcludedFromAi(MessagePlatform platform) =>
        platform is MessagePlatform.Telegram or MessagePlatform.WhatsApp or MessagePlatform.Signal;

    internal static async Task AddCursorAsync(Guid accountId, string lastTs)
    {
        await using var context = TestDatabase.CreateContext();
        context.ChatCursors.Add(new ChatCursor
        {
            Id = Guid.NewGuid(), SourceAccountId = accountId, CursorKind = ChatCursorKind.Conversation, ConversationId = ChatConversation,
            ConversationLabel = "Anna", LastTs = lastTs, LastPolledUtc = Written,
        });
        await context.SaveChangesAsync();
    }

    internal static async Task SetLastSeenUidAsync(Guid accountId, long lastSeenUid)
    {
        await using var context = TestDatabase.CreateContext();
        await context.SourceAccounts.Where(account => account.Id == accountId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(account => account.LastSeenUid, lastSeenUid));
    }

    internal static async Task<List<MessageRef>> RefsAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await context.MessageRefs.AsNoTracking().OrderBy(message => message.ExternalId).ToListAsync();
    }

    internal static async Task<int> NoteCountAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await context.MessageNotes.CountAsync();
    }

    internal static bool HoldsNoText(MessageRef message) =>
        message.SenderName.Length == 0 && message.SenderAddress.Length == 0 && message.Subject.Length == 0 && message.ChatThreadTs is null
        && message.InternetMessageId is null && message.ChatContext is null;

    internal static async Task<List<string>> SnapshotAsync(Guid accountId)
    {
        await using var context = TestDatabase.CreateContext();
        var references = await context.MessageRefs.AsNoTracking().Where(message => message.SourceAccountId == accountId)
            .OrderBy(message => message.ExternalId).ToListAsync();
        var lines = new List<string>();
        foreach (var reference in references)
        {
            var note = await context.MessageNotes.AsNoTracking().SingleOrDefaultAsync(candidate => candidate.MessageRefId == reference.Id);
            lines.Add(
                $"{reference.ExternalId}|{reference.State}|{reference.SenderName}|{reference.SenderAddress}|{reference.Subject}|{reference.ChatThreadTs}|{reference.InternetMessageId}|{note?.Id}|{note?.ExpiresUtc:O}");
        }

        return lines;
    }

    internal static async Task<List<string>> CursorsAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return (await context.ChatCursors.AsNoTracking().ToListAsync())
            .Select(cursor => $"{cursor.SourceAccountId}|{cursor.CursorKind}|{cursor.ConversationId}|{cursor.LastTs}|{cursor.LastPolledUtc:O}")
            .Order(StringComparer.Ordinal)
            .ToList();
    }
}
