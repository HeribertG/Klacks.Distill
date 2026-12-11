// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Exceptions;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Domain.Services.Assistant.Providers;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The AI exclusion is structural: the distiller and the bulk checker refuse, before any provider call (also before the provider
/// probe), a reference excluded from AI, a reference of another account, and every account whose effective mode is not Distill. A
/// Telegram reference is refused when it is flagged excluded (captured in preview mode) even though its account is Distill now, and
/// when its account is NotifyOnly even though the reference claims not to be excluded, so neither can reach the chat prompt
/// (<see cref="ChatDistillerPrompt"/>, built only after the guard); only an unflagged reference of a Distill Telegram account passes
/// (<see cref="SourceProcessingRules.HandsOutText"/>), and the guard decides every combination of account mode and reference flag.
/// </summary>
[TestFixture]
public class AiExclusionGuardTests
{
    private const int UndefinedKind = 99;

    private ILLMProvider _provider = null!;
    private ConfiguredLlm _llm = null!;

    [SetUp]
    public void SetUp()
    {
        _provider = Substitute.For<ILLMProvider>();
        _llm = new ConfiguredLlm(_provider, "test-model");
    }

    private static IEnumerable<TestCaseData> RefusedTargets()
    {
        var mail = AiTestTargets.MailAccount();
        yield return new TestCaseData(mail, AiTestTargets.RefOf(mail, excludedFromAi: true)).SetName("{m}(excluded reference)");
        var notifyOnly = AiTestTargets.SlackAccount(SourceProcessingMode.NotifyOnly);
        yield return new TestCaseData(notifyOnly, AiTestTargets.RefOf(notifyOnly)).SetName("{m}(notify-only account)");
        var unknownKind = AiTestTargets.MailAccount();
        unknownKind.Kind = (SourceKind)UndefinedKind;
        yield return new TestCaseData(unknownKind, AiTestTargets.RefOf(unknownKind)).SetName("{m}(kind without AI)");
        var unknownMode = AiTestTargets.SlackAccount((SourceProcessingMode)UndefinedKind);
        yield return new TestCaseData(unknownMode, AiTestTargets.RefOf(unknownMode)).SetName("{m}(undefined mode)");
        yield return new TestCaseData(AiTestTargets.MailAccount(), AiTestTargets.RefOf(AiTestTargets.MailAccount()))
            .SetName("{m}(reference of another account)");
    }

    [TestCaseSource(nameof(RefusedTargets))]
    public async Task The_distiller_refuses_before_any_provider_call(SourceAccount account, MessageRef messageRef)
    {
        var exception = await Should.ThrowAsync<AiExcludedMessageException>(() => new MessageDistiller().DistillAsync(
            _llm, account, messageRef, Message(), DistillerDefaults.DefaultNoteLanguage, false, new HashSet<string>(), CancellationToken.None));

        exception.MessageRefId.ShouldBe(messageRef.Id);
        _provider.ReceivedCalls().ShouldBeEmpty();
    }

    [TestCaseSource(nameof(RefusedTargets))]
    public async Task The_bulk_checker_refuses_before_any_provider_call(SourceAccount account, MessageRef messageRef)
    {
        var exception = await Should.ThrowAsync<AiExcludedMessageException>(() => new BulkRelevanceChecker().CheckAsync(
            _llm, account, messageRef, Message(), CancellationToken.None));

        exception.MessageRefId.ShouldBe(messageRef.Id);
        _provider.ReceivedCalls().ShouldBeEmpty();
    }

    [Test]
    public async Task A_slack_account_in_distill_mode_reaches_the_provider()
    {
        var account = AiTestTargets.SlackAccount(SourceProcessingMode.Distill);
        _provider.ProcessAsync(Arg.Any<LLMProviderRequest>(), Arg.Any<CancellationToken>())
            .Returns(new LLMProviderResponse { Success = true, Content = """{"deservesFullLook":true}""", Usage = new LLMUsage() });

        await new BulkRelevanceChecker().CheckAsync(_llm, account, AiTestTargets.RefOf(account), Message(), CancellationToken.None);

        await _provider.ReceivedWithAnyArgs(1).ProcessAsync(default!, default);
    }

    [Test]
    public void A_telegram_reference_flagged_excluded_never_passes_the_guard_even_when_the_account_is_distill()
    {
        var (account, reference) = TelegramOf(SourceProcessingMode.Distill, excludedFromAi: true);

        AiExclusionGuard.IsAllowed(account, reference).ShouldBeFalse();
        Should.Throw<AiExcludedMessageException>(() => AiExclusionGuard.EnsureAllowed(account, reference));
    }

    [Test]
    public void A_telegram_reference_of_a_notify_only_account_never_passes_the_guard()
    {
        var (account, reference) = TelegramOf(SourceProcessingMode.NotifyOnly, excludedFromAi: false);

        AiExclusionGuard.IsAllowed(account, reference).ShouldBeFalse();
        Should.Throw<AiExcludedMessageException>(() => AiExclusionGuard.EnsureAllowed(account, reference));
    }

    [Test]
    public void An_unflagged_telegram_reference_of_a_distill_account_passes_the_guard()
    {
        var (account, reference) = TelegramOf(SourceProcessingMode.Distill, excludedFromAi: false);

        AiExclusionGuard.IsAllowed(account, reference).ShouldBeTrue();
        Should.NotThrow(() => AiExclusionGuard.EnsureAllowed(account, reference));
    }

    [TestCase(SourceProcessingMode.Distill, false, true)]
    [TestCase(SourceProcessingMode.Distill, true, false)]
    [TestCase(SourceProcessingMode.NotifyOnly, false, false)]
    [TestCase(SourceProcessingMode.NotifyOnly, true, false)]
    public void The_guard_decides_a_telegram_reference_by_the_account_mode_and_the_reference_flag(
        SourceProcessingMode mode, bool excludedFromAi, bool allowed)
    {
        var (account, reference) = TelegramOf(mode, excludedFromAi);

        AiExclusionGuard.IsAllowed(account, reference).ShouldBe(allowed);
    }

    [Test]
    public void A_telegram_reference_of_another_account_never_passes_the_guard()
    {
        var (account, reference) = TelegramOf(SourceProcessingMode.Distill, excludedFromAi: false);
        reference.SourceAccountId = Guid.NewGuid();

        AiExclusionGuard.IsAllowed(account, reference).ShouldBeFalse();
    }

    [TestCase(SourceProcessingMode.Distill, true)]
    [TestCase(SourceProcessingMode.NotifyOnly, false)]
    [TestCase(SourceProcessingMode.NotifyOnly, true)]
    public async Task A_telegram_reply_the_guard_refuses_never_reaches_the_chat_prompt_or_the_provider(
        SourceProcessingMode mode, bool excludedFromAi)
    {
        var (account, reference) = TelegramOf(mode, excludedFromAi);
        var reply = new SourceMessage(
            0, "s4000:7", "Cora", "u2002", "Team", DateTime.UtcNow, "an answer", false, MessagePlatform.Telegram, ChatContext.Reply);

        await Should.ThrowAsync<AiExcludedMessageException>(() => new MessageDistiller().DistillAsync(
            _llm, account, reference, reply, DistillerDefaults.DefaultNoteLanguage, false, new HashSet<string>(), CancellationToken.None));
        await Should.ThrowAsync<AiExcludedMessageException>(() => new BulkRelevanceChecker().CheckAsync(
            _llm, account, reference, reply with { IsBulk = true }, CancellationToken.None));

        _provider.ReceivedCalls().ShouldBeEmpty();
    }

    private static (SourceAccount Account, MessageRef Reference) TelegramOf(SourceProcessingMode mode, bool excludedFromAi)
    {
        var account = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.Telegram, AuthKind = SourceAuthKind.TelegramSession, ProcessingMode = mode,
        };
        var reference = new MessageRef
        {
            Id = Guid.NewGuid(), SourceAccountId = account.Id, Platform = MessagePlatform.Telegram, ExcludedFromAi = excludedFromAi,
            ChatContext = ChatContext.Reply,
        };
        return (account, reference);
    }

    private static SourceMessage Message() => new(
        1, "1:1", "Anna", "anna@example.org", "Subject", DateTime.UtcNow, "Body", true, MessagePlatform.Mail);
}
