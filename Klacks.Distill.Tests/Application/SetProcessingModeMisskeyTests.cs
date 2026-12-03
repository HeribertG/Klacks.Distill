// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// A Misskey account may use the AI and may be switched between the two modes in both directions.
/// </summary>
[TestFixture]
public class SetProcessingModeMisskeyTests
{
    [Test]
    public async Task A_misskey_account_may_be_switched_to_notify_only_and_back()
    {
        var repository = new InMemorySourceAccountRepository(conditionalWrites: true);
        var handler = new SetProcessingModeCommandHandler(repository);
        var account = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.Misskey, AuthKind = SourceAuthKind.MisskeyToken,
            ProcessingMode = SourceProcessingMode.Distill,
        };
        await repository.AddAsync(account, CancellationToken.None);

        (await handler.Handle(new SetProcessingModeCommand(account.Id, SourceProcessingMode.NotifyOnly, true), CancellationToken.None))
            .ShouldBe(SetProcessingModeResult.Changed);
        repository.Read(account.Id).ProcessingMode.ShouldBe(SourceProcessingMode.NotifyOnly);

        (await handler.Handle(new SetProcessingModeCommand(account.Id, SourceProcessingMode.Distill, null), CancellationToken.None))
            .ShouldBe(SetProcessingModeResult.Changed);
        repository.Read(account.Id).ProcessingMode.ShouldBe(SourceProcessingMode.Distill);
        SourceProcessingRules.EffectiveMode(SourceKind.Misskey, SourceProcessingMode.Distill).ShouldBe(SourceProcessingMode.Distill);
    }
}
