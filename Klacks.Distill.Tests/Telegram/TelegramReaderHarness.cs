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
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Klacks.Distill.Tests.Telegram;

/// <summary>
/// Runs the real Telegram reader over the fake Telegram pass after pass and keeps, in memory, what the chat pass would store: the
/// cursors (replaced only when a result is not a lost session), every message any pass returned (<see cref="Returned"/>, so a message
/// returned twice is visible), the external ids of delivered messages (<see cref="Delivered"/>: first returns only, as the chat pass
/// stores a reference once), the backlog boundary (from the
/// creation time at the first pass), the backlog count and its closing (by a full walk or by time). Before each pass the switches of
/// <see cref="Account"/> are written to the stored account, as the chat pass refreshes the account from the database right before the
/// read. It is the chat pass's storing rule without the database; the database path itself is tested in the pipeline tests.
/// </summary>
internal sealed class TelegramReaderHarness
{
    internal const string ApiHash = "0123456789abcdef0123456789abcdef";

    private readonly DataProtectionSecretProtector _protector = new(new EphemeralDataProtectionProvider());

    /// <param name="world">The fake Telegram the reader talks to</param>
    /// <param name="createdUtc">When the account was connected (the backlog boundary comes from it)</param>
    /// <param name="readerLock">The session lock the reader takes, wrapping <see cref="SessionLock"/>; the real lock when null</param>
    /// <param name="readerLogger">The reader's logger; none when null</param>
    internal TelegramReaderHarness(
        FakeTelegram world, DateTime createdUtc, Func<ITelegramSessionLock, ITelegramSessionLock>? readerLock = null,
        ILogger<TelegramChatReader>? readerLogger = null)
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
            new FakeTelegramConnectionFactory(world), readerLock?.Invoke(SessionLock) ?? SessionLock, FloodGate, Accounts, Credentials,
            new TelegramSessionKeeper(Accounts, _protector, NullLogger<TelegramSessionKeeper>.Instance), Clock,
            readerLogger ?? NullLogger<TelegramChatReader>.Instance);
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

    internal HashSet<string> AiExcluded { get; } = new(StringComparer.Ordinal);

    internal SourceProcessingMode Mode { get; set; } = SourceProcessingMode.NotifyOnly;

    internal List<SourceMessage> Delivered { get; } = [];

    internal List<SourceMessage> Returned { get; } = [];

    /// <param name="cancellationToken">The pass's token (a cancelled one is the chat pass's time limit)</param>
    /// <param name="storeCursors">False for a chat pass that stopped after the references were stored and before the cursors were
    /// (a crash): the messages count as stored, the cursors and the closing of the backlog do not</param>
    /// <param name="readState">The stored notes whose read state the pass asks for (feature F37); none when null</param>
    internal async Task<ChatFetchResult> PassAsync(
        CancellationToken cancellationToken = default, bool storeCursors = true, IReadOnlyList<ChatReadStateCandidate>? readState = null)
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
            Account, credential, Mode, Cursors.Select(Copy).ToList(), Known, AiExcluded, cancellationToken, readState);
        Returned.AddRange(result.Messages);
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

        if (!storeCursors)
        {
            return result;
        }

        Cursors = result.Cursors.Select(Copy).ToList();
        if (result.BacklogWalked && ChatBacklog.IsOpen(Account, Clock.UtcNow))
        {
            Account.ChatBacklogClosedUtc = Clock.UtcNow;
        }

        return result;
    }

    /// <summary>
    /// The recheck on the owner's return (feature F37) for the listed notes, with the account's stored credential.
    /// </summary>
    internal Task<ChatReadStateCheck> CheckAsync(IReadOnlyList<ChatReadStateCandidate> candidates, CancellationToken cancellationToken = default)
    {
        var credential = MailboxCredential.AccessToken(_protector.Unprotect(Accounts.Read(Account.Id).ProtectedSecret));
        return Reader.CheckReadStatesAsync(Account, credential, candidates, cancellationToken);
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
