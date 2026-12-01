// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Klacks.Distill.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// A Mastodon account may use the AI and may be switched between the two modes in both directions; a reference stored while the
/// account was notify-only keeps its exclusion from the AI after the switch (the database trigger and the pass rule are
/// platform-neutral).
/// </summary>
[TestFixture]
public class SetProcessingModeMastodonTests
{
    private const string Host = "social.example";
    private const string OwnId = "109";
    private const string StoredSecret = "protected-token";

    private static readonly DateTime Now = new(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);

    [Test]
    public async Task A_mastodon_account_may_be_switched_to_distill_and_back()
    {
        var repository = new InMemorySourceAccountRepository(conditionalWrites: true);
        var handler = new SetProcessingModeCommandHandler(repository);
        var account = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.Mastodon, AuthKind = SourceAuthKind.MastodonToken, ProcessingMode = SourceProcessingMode.NotifyOnly,
        };
        await repository.AddAsync(account, CancellationToken.None);

        (await handler.Handle(new SetProcessingModeCommand(account.Id, SourceProcessingMode.Distill, null), CancellationToken.None))
            .ShouldBe(SetProcessingModeResult.Changed);
        repository.Read(account.Id).ProcessingMode.ShouldBe(SourceProcessingMode.Distill);
        SourceProcessingRules.EffectiveMode(SourceKind.Mastodon, repository.Read(account.Id).ProcessingMode).ShouldBe(SourceProcessingMode.Distill);

        (await handler.Handle(new SetProcessingModeCommand(account.Id, SourceProcessingMode.NotifyOnly, true), CancellationToken.None))
            .ShouldBe(SetProcessingModeResult.Changed);
        repository.Read(account.Id).ProcessingMode.ShouldBe(SourceProcessingMode.NotifyOnly);
        SourceProcessingRules.EffectiveMode(SourceKind.Mastodon, repository.Read(account.Id).ProcessingMode).ShouldBe(SourceProcessingMode.NotifyOnly);
    }

    [Test]
    public void The_mastodon_kind_allows_the_ai_and_a_mode_choice()
    {
        SourceProcessingRules.AllowsAi(SourceKind.Mastodon).ShouldBeTrue();
        SourceProcessingRules.AllowsModeChoice(SourceKind.Mastodon).ShouldBeTrue();
        SourceProcessingRules.EffectiveMode(SourceKind.Mastodon, (SourceProcessingMode)99).ShouldBe(SourceProcessingMode.NotifyOnly);
    }

    [Test]
    public async Task Stored_references_keep_their_ai_flag_after_the_switch()
    {
        await TestDatabase.ResetAsync();
        var account = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.Mastodon, AuthKind = SourceAuthKind.MastodonToken, DisplayName = "Mastodon", Host = Host,
            Port = 443, UseSsl = true, UserName = "owner@social.example", ProtectedSecret = StoredSecret, IsEnabled = true, CreatedUtc = Now,
            ExternalUserId = OwnId, ProcessingMode = SourceProcessingMode.NotifyOnly,
        };
        var excluded = Reference(account.Id, "10011:50011", excludedFromAi: true);
        var open = Reference(account.Id, "10012:50012", excludedFromAi: false);
        await using (var seed = TestDatabase.CreateContext())
        {
            seed.SourceAccounts.Add(account);
            seed.MessageRefs.AddRange(excluded, open);
            await seed.SaveChangesAsync();
        }

        await using (var context = TestDatabase.CreateContext())
        {
            (await new SourceAccountRepository(context).SaveProcessingModeAsync(
                account.Id, SourceProcessingMode.Distill, true, true, CancellationToken.None)).ShouldBeTrue();
        }

        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.AsNoTracking().SingleAsync()).ProcessingMode.ShouldBe(SourceProcessingMode.Distill);
        (await check.MessageRefs.AsNoTracking().SingleAsync(message => message.Id == excluded.Id)).ExcludedFromAi.ShouldBeTrue();
        (await check.MessageRefs.AsNoTracking().SingleAsync(message => message.Id == open.Id)).ExcludedFromAi.ShouldBeFalse();
    }

    private static MessageRef Reference(Guid accountId, string externalId, bool excludedFromAi) => new()
    {
        Id = Guid.NewGuid(), SourceAccountId = accountId, ExternalId = externalId, Platform = MessagePlatform.Mastodon, SenderName = "Bob",
        SenderAddress = "bob@remote.example", Subject = Host, ReceivedUtc = Now.AddHours(-1), State = ProcessingState.Pending, CreatedUtc = Now,
        ChatContext = ChatContext.Mention, ExcludedFromAi = excludedFromAi,
    };
}
