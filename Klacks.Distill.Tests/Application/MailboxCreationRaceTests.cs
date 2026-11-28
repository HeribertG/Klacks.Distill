// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Concurrency;
using Klacks.Distill.Api.Infrastructure.Identity;
using Klacks.Distill.Api.Infrastructure.Security;
using Klacks.Distill.Tests.Api;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.AspNetCore.DataProtection;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// Many creations of the same mailbox at the same moment against a repository whose reads are slow: without the shared creation
/// lock every one of them reads the list before any of them writes, so all pass the duplicate check.
/// </summary>
[TestFixture]
public class MailboxCreationRaceTests
{
    private const string Password = "mailbox-password";
    private const string MailboxAddress = "someone@outlook.com";
    private const string AccessToken = "access-token-marker-2c3d";
    private const string RefreshToken = "refresh-token-marker-4e5f";
    private const string OtherHost = "imap.example.org";
    private const int Simultaneous = 8;
    private const int PendingCapacity = MicrosoftMailboxDefaults.MaxPendingSignIns;
    private const int ListLatencyMilliseconds = 50;
    private const int IntervalSeconds = 5;
    private const int LifetimeSeconds = 900;
    private const int MessageCount = 3;

    private static readonly DateTime Now = new(2026, 11, 26, 8, 0, 0, DateTimeKind.Utc);

    private List<SourceAccount> _stored = null!;
    private ISourceAccountRepository _repository = null!;
    private MailboxCreationLock _creationLock = null!;
    private IDistillClock _clock = null!;
    private DataProtectionSecretProtector _protector = null!;

    [SetUp]
    public void SetUp()
    {
        _stored = [];
        _repository = Substitute.For<ISourceAccountRepository>();
        _repository.ListAsync(Arg.Any<CancellationToken>()).Returns(async _ =>
        {
            List<SourceAccount> snapshot;
            lock (_stored)
            {
                snapshot = [.. _stored];
            }

            await Task.Delay(ListLatencyMilliseconds);
            return snapshot;
        });
        _repository.AddAsync(Arg.Do<SourceAccount>(account =>
        {
            lock (_stored)
            {
                _stored.Add(account);
            }
        }), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        _creationLock = new MailboxCreationLock();
        _clock = Substitute.For<IDistillClock>();
        _clock.UtcNow.Returns(Now.AddSeconds(IntervalSeconds));
        _protector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());
    }

    [Test]
    public async Task Simultaneous_password_creates_of_one_mailbox_store_it_once()
    {
        var outcomes = await Task.WhenAll(Enumerable.Range(0, Simultaneous).Select(_ => Task.Run(() => CreatePasswordAccountAsync(OtherHost))));

        outcomes.Count(outcome => outcome.Result == CreateSourceAccountResult.Created).ShouldBe(1);
        outcomes.Count(outcome => outcome.Result == CreateSourceAccountResult.AlreadyExists).ShouldBe(Simultaneous - 1);
        _stored.Count.ShouldBe(1);
    }

    [Test]
    public async Task Simultaneous_microsoft_completions_for_one_mailbox_store_it_once()
    {
        var store = NewStoreWithSignIns(PendingCapacity);

        var outcomes = await Task.WhenAll(store.Ids.Select(id => Task.Run(() => NewCompleteHandler(store.Store).Handle(new CompleteMicrosoftSignInCommand(id), CancellationToken.None))));

        outcomes.Count(outcome => outcome.Result == CompleteMicrosoftSignInResult.Completed).ShouldBe(1);
        outcomes.Count(outcome => outcome.Result == CompleteMicrosoftSignInResult.AccountAlreadyExists).ShouldBe(PendingCapacity - 1);
        _stored.Count.ShouldBe(1);
    }

    [Test]
    public async Task A_password_create_and_a_microsoft_completion_for_the_same_mailbox_store_it_once()
    {
        var pending = NewStoreWithSignIns(1);

        var password = Task.Run(() => CreatePasswordAccountAsync(MicrosoftMailboxDefaults.ImapHost));
        var microsoft = Task.Run(() => NewCompleteHandler(pending.Store).Handle(new CompleteMicrosoftSignInCommand(pending.Ids[0]), CancellationToken.None));
        await Task.WhenAll(password, microsoft);

        _stored.Count.ShouldBe(1);
        var passwordCreated = password.Result.Result == CreateSourceAccountResult.Created;
        var microsoftCreated = microsoft.Result.Result == CompleteMicrosoftSignInResult.Completed;
        (passwordCreated ^ microsoftCreated).ShouldBeTrue();
    }

    private Task<CreateSourceAccountOutcome> CreatePasswordAccountAsync(string host) =>
        new CreateSourceAccountCommandHandler(_repository, _protector, _clock, _creationLock).Handle(
            new CreateSourceAccountCommand(new SourceAccountInput
            {
                DisplayName = "Private", Host = host, Port = 993, UseSsl = true, UserName = MailboxAddress, Password = Password,
            }),
            CancellationToken.None);

    private CompleteMicrosoftSignInCommandHandler NewCompleteHandler(InMemoryPendingSignInStore store)
    {
        var tokenClient = Substitute.For<IMicrosoftTokenClient>();
        tokenClient.PollDeviceCodeAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(MicrosoftTokenPollResult.Succeeded(new MicrosoftTokens(AccessToken, RefreshToken)));
        var tester = Substitute.For<ISourceConnectionTester>();
        tester.TestAsync(Arg.Any<SourceAccount>(), Arg.Any<MailboxCredential>(), Arg.Any<CancellationToken>())
            .Returns(SourceConnectionTestResult.Connected(MessageCount));
        return new CompleteMicrosoftSignInCommandHandler(
            _repository, tokenClient, store, _protector, new InMemoryMicrosoftAccessTokenCache(TimeProvider.System), tester, _creationLock, _clock,
            new CapturingLogger<CompleteMicrosoftSignInCommandHandler>(new LogCapture()),
            new InMemoryMicrosoftGraphTokenCache(TimeProvider.System), Substitute.For<IOpenLinkConsentCompleter>());
    }

    private static (InMemoryPendingSignInStore Store, List<Guid> Ids) NewStoreWithSignIns(int count)
    {
        var store = new InMemoryPendingSignInStore();
        var ids = new List<Guid>();
        for (var index = 0; index < count; index++)
        {
            var signIn = new PendingMicrosoftSignIn
            {
                Id = Guid.NewGuid(), DeviceCode = $"device-code-{index}", DisplayName = "Outlook", MailboxAddress = MailboxAddress, AccountId = null,
                ExpiresUtc = Now.AddSeconds(LifetimeSeconds), IntervalSeconds = IntervalSeconds, NextPollUtc = Now,
            };
            store.TryAdd(signIn, Now).ShouldBeTrue();
            ids.Add(signIn.Id);
        }

        return (store, ids);
    }
}
