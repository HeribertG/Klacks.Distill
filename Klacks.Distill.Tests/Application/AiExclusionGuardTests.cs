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
/// Telegram reference is refused even when the account object claims Distill and the reference claims not to be excluded, so it can
/// never reach the chat prompt (<see cref="ChatDistillerPrompt"/>, built only after the guard).
/// </summary>
[TestFixture]
public class AiExclusionGuardTests
{
    private const int UndefinedKind = 7;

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
            _llm, account, messageRef, Message(), DistillerDefaults.DefaultNoteLanguage, new HashSet<string>(), CancellationToken.None));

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
    public void A_telegram_reference_never_passes_the_guard_whatever_mode_the_account_object_claims()
    {
        var (account, reference) = TelegramClaimingDistill();

        AiExclusionGuard.IsAllowed(account, reference).ShouldBeFalse();
        Should.Throw<AiExcludedMessageException>(() => AiExclusionGuard.EnsureAllowed(account, reference));
    }

    [Test]
    public async Task A_telegram_reply_never_reaches_the_chat_prompt_or_the_provider()
    {
        var (account, reference) = TelegramClaimingDistill();
        var reply = new SourceMessage(
            0, "s4000:7", "Cora", "u2002", "Team", DateTime.UtcNow, "an answer", false, MessagePlatform.Telegram, ChatContext.Reply);

        await Should.ThrowAsync<AiExcludedMessageException>(() => new MessageDistiller().DistillAsync(
            _llm, account, reference, reply, DistillerDefaults.DefaultNoteLanguage, new HashSet<string>(), CancellationToken.None));
        await Should.ThrowAsync<AiExcludedMessageException>(() => new BulkRelevanceChecker().CheckAsync(
            _llm, account, reference, reply with { IsBulk = true }, CancellationToken.None));

        _provider.ReceivedCalls().ShouldBeEmpty();
    }

    private static (SourceAccount Account, MessageRef Reference) TelegramClaimingDistill()
    {
        var account = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.Telegram, AuthKind = SourceAuthKind.TelegramSession, ProcessingMode = SourceProcessingMode.Distill,
        };
        var reference = new MessageRef
        {
            Id = Guid.NewGuid(), SourceAccountId = account.Id, Platform = MessagePlatform.Telegram, ExcludedFromAi = false,
            ChatContext = ChatContext.Reply,
        };
        return (account, reference);
    }

    private static SourceMessage Message() => new(
        1, "1:1", "Anna", "anna@example.org", "Subject", DateTime.UtcNow, "Body", true, MessagePlatform.Mail);
}
