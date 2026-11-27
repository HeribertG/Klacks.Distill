// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

[TestFixture]
public class SourceProcessingRulesTests
{
    private const SourceKind UnknownKind = (SourceKind)99;
    private const SourceProcessingMode UnknownMode = (SourceProcessingMode)7;

    [TestCase(SourceKind.Imap)]
    [TestCase(SourceKind.Slack)]
    public void The_current_kinds_allow_ai_and_keep_the_stored_mode(SourceKind kind)
    {
        SourceProcessingRules.AllowsAi(kind).ShouldBeTrue();
        SourceProcessingRules.EffectiveMode(kind, SourceProcessingMode.Distill).ShouldBe(SourceProcessingMode.Distill);
        SourceProcessingRules.EffectiveMode(kind, SourceProcessingMode.NotifyOnly).ShouldBe(SourceProcessingMode.NotifyOnly);
    }

    [Test]
    public void A_kind_without_a_rule_allows_no_ai_whatever_is_stored()
    {
        SourceProcessingRules.AllowsAi(UnknownKind).ShouldBeFalse();
        SourceProcessingRules.EffectiveMode(UnknownKind, SourceProcessingMode.Distill).ShouldBe(SourceProcessingMode.NotifyOnly);
    }

    [Test]
    public void A_stored_mode_that_is_not_distill_counts_as_notify_only()
    {
        SourceProcessingRules.EffectiveMode(SourceKind.Slack, UnknownMode).ShouldBe(SourceProcessingMode.NotifyOnly);
    }

    [Test]
    public void Only_chat_kinds_offer_a_mode_choice()
    {
        SourceProcessingRules.AllowsModeChoice(SourceKind.Imap).ShouldBeFalse();
        SourceProcessingRules.AllowsModeChoice(SourceKind.Slack).ShouldBeTrue();
    }
}
