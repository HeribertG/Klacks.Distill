// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public class SetProcessingModeCommandHandlerTests
{
    private const SourceKind KindWithoutAi = (SourceKind)99;

    private InMemorySourceAccountRepository _repository = null!;
    private SetProcessingModeCommandHandler _handler = null!;

    [SetUp]
    public void SetUp()
    {
        _repository = new InMemorySourceAccountRepository(conditionalWrites: true);
        _handler = new SetProcessingModeCommandHandler(_repository);
    }

    [Test]
    public async Task A_slack_account_switches_both_ways_and_keeps_or_sets_the_preview_switch()
    {
        var slack = await AddAsync(SourceKind.Slack);

        (await Set(slack.Id, SourceProcessingMode.NotifyOnly, false)).ShouldBe(SetProcessingModeResult.Changed);
        _repository.Read(slack.Id).ProcessingMode.ShouldBe(SourceProcessingMode.NotifyOnly);
        _repository.Read(slack.Id).NotifyPreviewEnabled.ShouldBeFalse();

        (await Set(slack.Id, SourceProcessingMode.Distill, null)).ShouldBe(SetProcessingModeResult.Changed);
        _repository.Read(slack.Id).ProcessingMode.ShouldBe(SourceProcessingMode.Distill);
        _repository.Read(slack.Id).NotifyPreviewEnabled.ShouldBeFalse();

        (await Set(slack.Id, SourceProcessingMode.NotifyOnly, true)).ShouldBe(SetProcessingModeResult.Changed);
        _repository.Read(slack.Id).NotifyPreviewEnabled.ShouldBeTrue();
    }

    [Test]
    public async Task A_mail_account_and_distill_for_a_kind_without_ai_are_not_allowed()
    {
        var mail = await AddAsync(SourceKind.Imap);
        var withoutAi = await AddAsync(KindWithoutAi);

        (await Set(mail.Id, SourceProcessingMode.NotifyOnly, true)).ShouldBe(SetProcessingModeResult.NotAllowed);
        (await Set(mail.Id, SourceProcessingMode.Distill, true)).ShouldBe(SetProcessingModeResult.NotAllowed);
        (await Set(withoutAi.Id, SourceProcessingMode.Distill, true)).ShouldBe(SetProcessingModeResult.NotAllowed);
        (await Set(withoutAi.Id, SourceProcessingMode.NotifyOnly, true)).ShouldBe(SetProcessingModeResult.Changed);
        (await Set(Guid.NewGuid(), SourceProcessingMode.NotifyOnly, true)).ShouldBe(SetProcessingModeResult.UnknownAccount);
        _repository.Read(mail.Id).ProcessingMode.ShouldBe(SourceProcessingMode.Distill);
        _repository.Calls.ShouldNotContain(call => call.StartsWith("SaveProcessingMode", StringComparison.Ordinal) && call.EndsWith("False", StringComparison.Ordinal));
    }

    [Test]
    public async Task A_telegram_account_switches_to_distill_and_back_and_keeps_its_preview_choice()
    {
        var telegram = await AddAsync(SourceKind.Telegram);
        telegram.ProcessingMode = SourceProcessingMode.NotifyOnly;

        (await Set(telegram.Id, SourceProcessingMode.Distill, true)).ShouldBe(SetProcessingModeResult.Changed);
        _repository.Read(telegram.Id).ProcessingMode.ShouldBe(SourceProcessingMode.Distill);
        (await Set(telegram.Id, SourceProcessingMode.NotifyOnly, false)).ShouldBe(SetProcessingModeResult.Changed);
        _repository.Read(telegram.Id).ProcessingMode.ShouldBe(SourceProcessingMode.NotifyOnly);
        _repository.Read(telegram.Id).NotifyPreviewEnabled.ShouldBeFalse();
    }

    private Task<SetProcessingModeResult> Set(Guid id, SourceProcessingMode mode, bool? preview) =>
        _handler.Handle(new SetProcessingModeCommand(id, mode, preview), CancellationToken.None);

    private async Task<SourceAccount> AddAsync(SourceKind kind)
    {
        var account = new SourceAccount { Id = Guid.NewGuid(), Kind = kind };
        await _repository.AddAsync(account, CancellationToken.None);
        return account;
    }
}
