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

    [Test]
    public void Slack_allows_ai_and_keeps_the_stored_mode()
    {
        SourceProcessingRules.AllowsAi(SourceKind.Slack).ShouldBeTrue();
        SourceProcessingRules.EffectiveMode(SourceKind.Slack, SourceProcessingMode.Distill).ShouldBe(SourceProcessingMode.Distill);
        SourceProcessingRules.EffectiveMode(SourceKind.Slack, SourceProcessingMode.NotifyOnly).ShouldBe(SourceProcessingMode.NotifyOnly);
    }

    [TestCase(SourceProcessingMode.Distill)]
    [TestCase(SourceProcessingMode.NotifyOnly)]
    [TestCase(UnknownMode)]
    public void Mail_is_always_distill_whatever_is_stored(SourceProcessingMode stored)
    {
        SourceProcessingRules.AllowsAi(SourceKind.Imap).ShouldBeTrue();
        SourceProcessingRules.EffectiveMode(SourceKind.Imap, stored).ShouldBe(SourceProcessingMode.Distill);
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
    public void Telegram_hands_out_text_only_for_an_account_the_owner_switched_to_ai()
    {
        SourceProcessingRules.AllowsAi(SourceKind.Telegram).ShouldBeTrue();
        SourceProcessingRules.AllowsModeChoice(SourceKind.Telegram).ShouldBeTrue();
        SourceProcessingRules.HandsOutText(SourceKind.Telegram).ShouldBeTrue();
        SourceProcessingRules.EffectiveMode(SourceKind.Telegram, SourceProcessingMode.Distill).ShouldBe(SourceProcessingMode.Distill);
        SourceProcessingRules.EffectiveMode(SourceKind.Telegram, SourceProcessingMode.NotifyOnly).ShouldBe(SourceProcessingMode.NotifyOnly);
    }

    [Test]
    public void Telegram_with_an_unknown_stored_mode_is_notify_only() =>
        SourceProcessingRules.EffectiveMode(SourceKind.Telegram, UnknownMode).ShouldBe(SourceProcessingMode.NotifyOnly);

    [TestCase(SourceKind.WhatsApp)]
    [TestCase(SourceKind.Signal)]
    public void Linked_device_kinds_never_allow_ai_but_offer_the_notify_only_choice(SourceKind kind)
    {
        SourceProcessingRules.AllowsAi(kind).ShouldBeFalse();
        SourceProcessingRules.AllowsModeChoice(kind).ShouldBeTrue();
        SourceProcessingRules.EffectiveMode(kind, SourceProcessingMode.Distill).ShouldBe(SourceProcessingMode.NotifyOnly);
        SourceProcessingRules.EffectiveMode(kind, SourceProcessingMode.NotifyOnly).ShouldBe(SourceProcessingMode.NotifyOnly);
        SourceProcessingRules.EffectiveMode(kind, UnknownMode).ShouldBe(SourceProcessingMode.NotifyOnly);
    }

    [Test]
    public void Mastodon_allows_ai_and_offers_the_mode_choice()
    {
        SourceProcessingRules.AllowsAi(SourceKind.Mastodon).ShouldBeTrue();
        SourceProcessingRules.AllowsModeChoice(SourceKind.Mastodon).ShouldBeTrue();
    }

    [Test]
    public void A_stored_distill_mastodon_account_is_distill() =>
        SourceProcessingRules.EffectiveMode(SourceKind.Mastodon, SourceProcessingMode.Distill).ShouldBe(SourceProcessingMode.Distill);

    [Test]
    public void A_stored_notify_only_mastodon_account_is_notify_only() =>
        SourceProcessingRules.EffectiveMode(SourceKind.Mastodon, SourceProcessingMode.NotifyOnly).ShouldBe(SourceProcessingMode.NotifyOnly);

    [Test]
    public void An_undefined_stored_mode_of_a_mastodon_account_is_notify_only() =>
        SourceProcessingRules.EffectiveMode(SourceKind.Mastodon, UnknownMode).ShouldBe(SourceProcessingMode.NotifyOnly);

    [Test]
    public void Hacker_news_allows_ai_and_hands_out_text()
    {
        SourceProcessingRules.AllowsAi(SourceKind.HackerNews).ShouldBeTrue();
        SourceProcessingRules.HandsOutText(SourceKind.HackerNews).ShouldBeTrue();
        SourceProcessingRules.AllowsModeChoice(SourceKind.HackerNews).ShouldBeTrue();
        SourceProcessingRules.EffectiveMode(SourceKind.HackerNews, SourceProcessingMode.Distill).ShouldBe(SourceProcessingMode.Distill);
    }

    [Test]
    public void A_stored_notify_only_hacker_news_account_is_notify_only()
    {
        SourceProcessingRules.EffectiveMode(SourceKind.HackerNews, SourceProcessingMode.NotifyOnly).ShouldBe(SourceProcessingMode.NotifyOnly);
        SourceProcessingRules.EffectiveMode(SourceKind.HackerNews, UnknownMode).ShouldBe(SourceProcessingMode.NotifyOnly);
    }

    [Test]
    public void Discourse_allows_ai_and_hands_out_text()
    {
        SourceProcessingRules.AllowsAi(SourceKind.Discourse).ShouldBeTrue();
        SourceProcessingRules.HandsOutText(SourceKind.Discourse).ShouldBeTrue();
        SourceProcessingRules.AllowsModeChoice(SourceKind.Discourse).ShouldBeTrue();
        SourceProcessingRules.EffectiveMode(SourceKind.Discourse, SourceProcessingMode.Distill).ShouldBe(SourceProcessingMode.Distill);
        SourceProcessingRules.EffectiveMode(SourceKind.Discourse, SourceProcessingMode.NotifyOnly).ShouldBe(SourceProcessingMode.NotifyOnly);
        SourceProcessingRules.EffectiveMode(SourceKind.Discourse, UnknownMode).ShouldBe(SourceProcessingMode.NotifyOnly);
    }

    [Test]
    public void Misskey_allows_ai_and_hands_out_text()
    {
        SourceProcessingRules.AllowsAi(SourceKind.Misskey).ShouldBeTrue();
        SourceProcessingRules.HandsOutText(SourceKind.Misskey).ShouldBeTrue();
        SourceProcessingRules.AllowsModeChoice(SourceKind.Misskey).ShouldBeTrue();
        SourceProcessingRules.EffectiveMode(SourceKind.Misskey, SourceProcessingMode.Distill).ShouldBe(SourceProcessingMode.Distill);
        SourceProcessingRules.EffectiveMode(SourceKind.Misskey, SourceProcessingMode.NotifyOnly).ShouldBe(SourceProcessingMode.NotifyOnly);
        SourceProcessingRules.EffectiveMode(SourceKind.Misskey, UnknownMode).ShouldBe(SourceProcessingMode.NotifyOnly);
    }

    [Test]
    public void Only_chat_kinds_offer_a_mode_choice()
    {
        SourceProcessingRules.AllowsModeChoice(SourceKind.Imap).ShouldBeFalse();
        SourceProcessingRules.AllowsModeChoice(SourceKind.Slack).ShouldBeTrue();
    }
}
