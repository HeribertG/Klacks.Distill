// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Security;
using Klacks.Distill.Api.Infrastructure.Telegram;
using Klacks.Distill.Tests.Application;
using Klacks.Distill.Tests.Integration;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Klacks.Distill.Tests.Telegram;

/// <summary>
/// Runs the real Telegram reader over the fake Telegram pass after pass and keeps, in memory, what the chat pass would store: the
/// cursors (replaced only when a result is not a lost session), the external ids of delivered messages, the backlog boundary (from the
/// creation time at the first pass), the backlog count and its closing (by a full walk or by time). Before each pass the switches of
/// <see cref="Account"/> are written to the stored account, as the chat pass refreshes the account from the database right before the
/// read. It is the chat pass's storing rule without the database; the database path itself is tested in the pipeline tests.
/// </summary>
internal sealed class TelegramReaderHarness
{
    internal const string ApiHash = "0123456789abcdef0123456789abcdef";

    private readonly DataProtectionSecretProtector _protector = new(new EphemeralDataProtectionProvider());

    internal TelegramReaderHarness(FakeTelegram world, DateTime createdUtc)
    {
        World = world;
        Clock = new MovableClock(createdUtc);
        Account = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.Telegram, AuthKind = SourceAuthKind.TelegramSession, IsEnabled = true,
            ProcessingMode = SourceProcessingMode.NotifyOnly, NotifyPreviewEnabled = true, IncludeBotMessages = true,
            ExternalUserId = FakeTelegram.SelfUserId.ToString(CultureInfo.InvariantCulture), TelegramApiId = 12345,
            ProtectedSecret = _protector.Protect(TelegramStoredSecret.From(ApiHash, [1], AuthorizationId).Serialize()), CreatedUtc = createdUtc,
        };
        Accounts.AddAsync(Account, CancellationToken.None).GetAwaiter().GetResult();
        Credentials = new MailboxCredentialResolver(
            Accounts, _protector, Substitute.For<IMicrosoftTokenClient>(), Substitute.For<IMicrosoftAccessTokenCache>(),
            Options.Create(new MicrosoftSignInOptions()), NullLogger<MailboxCredentialResolver>.Instance);
        Reader = new TelegramChatReader(
            new FakeTelegramConnectionFactory(world), SessionLock, FloodGate, Accounts, Credentials,
            new TelegramSessionKeeper(Accounts, _protector, NullLogger<TelegramSessionKeeper>.Instance), Clock,
            NullLogger<TelegramChatReader>.Instance);
    }

    internal Guid AuthorizationId { get; } = Guid.NewGuid();

    internal FakeTelegram World { get; }

    internal MovableClock Clock { get; }

    internal SourceAccount Account { get; }

    internal InMemorySourceAccountRepository Accounts { get; } = new(conditionalWrites: true);

    internal TelegramChatReader Reader { get; }

    internal IMailboxCredentialResolver Credentials { get; }

    internal ISecretProtector Protector => _protector;

    internal TelegramSessionLock SessionLock { get; } = new();

    internal TelegramFloodGate FloodGate { get; } = new();

    internal List<ChatCursor> Cursors { get; private set; } = [];

    internal HashSet<string> Known { get; } = new(StringComparer.Ordinal);

    internal List<SourceMessage> Delivered { get; } = [];

    internal async Task<ChatFetchResult> PassAsync(CancellationToken cancellationToken = default)
    {
        if (Account.ChatBacklogBoundaryUtc is null)
        {
            Account.ChatBacklogBoundaryUtc = ChatBacklog.BoundaryFor(Account.CreatedUtc);
        }

        if (Account.ChatBacklogClosedUtc is null && ChatBacklog.HasExpired(Account, Clock.UtcNow))
        {
            Account.ChatBacklogClosedUtc = Clock.UtcNow;
        }

        await Accounts.SaveProcessingModeAsync(
            Account.Id, Account.ProcessingMode, Account.NotifyPreviewEnabled, Account.IncludeBotMessages, CancellationToken.None);
        Account.ProtectedSecret = Accounts.Read(Account.Id).ProtectedSecret;
        var credential = MailboxCredential.AccessToken(_protector.Unprotect(Account.ProtectedSecret));
        var result = await Reader.FetchNewAsync(
            Account, credential, SourceProcessingMode.NotifyOnly, Cursors.Select(Copy).ToList(), Known,
            new HashSet<string>(StringComparer.Ordinal), cancellationToken);
        if (result.SignInRequired)
        {
            return result;
        }

        foreach (var message in result.Messages.Where(message => Known.Add(message.ExternalId)))
        {
            Delivered.Add(message);
            if (message.IsChatBacklog)
            {
                Account.ChatBacklogTaken++;
            }
        }

        Cursors = result.Cursors.Select(Copy).ToList();
        if (result.BacklogWalked && ChatBacklog.IsOpen(Account, Clock.UtcNow))
        {
            Account.ChatBacklogClosedUtc = Clock.UtcNow;
        }

        return result;
    }

    internal ChatCursor? CursorOf(string peerKey) =>
        Cursors.SingleOrDefault(cursor => cursor.CursorKind == ChatCursorKind.Conversation && cursor.ConversationId == peerKey);

    internal string CredentialJson() => _protector.Unprotect(Accounts.Read(Account.Id).ProtectedSecret);

    internal string Protect(TelegramStoredSecret secret) => _protector.Protect(secret.Serialize());

    private static ChatCursor Copy(ChatCursor cursor) => new()
    {
        Id = cursor.Id, SourceAccountId = cursor.SourceAccountId, CursorKind = cursor.CursorKind, ConversationId = cursor.ConversationId,
        ThreadTs = cursor.ThreadTs, ConversationLabel = cursor.ConversationLabel, LastTs = cursor.LastTs,
        LastActivityUtc = cursor.LastActivityUtc, LastPolledUtc = cursor.LastPolledUtc, FollowUntilUtc = cursor.FollowUntilUtc,
    };
}
