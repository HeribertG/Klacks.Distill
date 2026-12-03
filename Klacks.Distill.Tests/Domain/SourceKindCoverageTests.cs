// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

/// <summary>
/// The tripwire for a new source kind: every defined <see cref="SourceKind"/> is either read by a pass (it has a valid pair with a
/// sign-in kind and that pair is a mailbox or a chat account, Slack or Telegram) or, for WhatsApp and Signal, delivered by the helper
/// intake (a linked-device pair), or listed below as "not read yet" with a reason. A kind added to the enum without either fails here,
/// before its accounts are silently skipped.
/// </summary>
[TestFixture]
public class SourceKindCoverageTests
{
    private static readonly Dictionary<SourceKind, string> NotReadYet = new();

    [Test]
    public void Every_defined_source_kind_is_read_by_a_pass_or_listed_as_not_read_yet()
    {
        var uncovered = Enum.GetValues<SourceKind>()
            .Where(kind => !IsReadByAPass(kind) && !NotReadYet.ContainsKey(kind))
            .ToList();

        uncovered.ShouldBeEmpty("Give the kind a pass (mail or chat) or list it in NotReadYet with the reason.");
    }

    [Test]
    public void Telegram_is_read_by_the_chat_pass()
    {
        IsReadByAPass(SourceKind.Telegram).ShouldBeTrue();
        NotReadYet.ShouldBeEmpty();
        NotReadYet.ShouldNotContainKey(SourceKind.Telegram);
    }

    [Test]
    public void Mastodon_is_read_by_the_chat_pass()
    {
        IsReadByAPass(SourceKind.Mastodon).ShouldBeTrue();
        NotReadYet.ShouldNotContainKey(SourceKind.Mastodon);
    }

    [Test]
    public void Hacker_news_is_read_by_the_chat_pass()
    {
        IsReadByAPass(SourceKind.HackerNews).ShouldBeTrue();
        NotReadYet.ShouldNotContainKey(SourceKind.HackerNews);
    }

    [Test]
    public void Discourse_is_read_by_the_chat_pass()
    {
        IsReadByAPass(SourceKind.Discourse).ShouldBeTrue();
        NotReadYet.ShouldNotContainKey(SourceKind.Discourse);
    }

    [Test]
    public void Misskey_is_read_by_the_chat_pass()
    {
        IsReadByAPass(SourceKind.Misskey).ShouldBeTrue();
        NotReadYet.ShouldNotContainKey(SourceKind.Misskey);
    }

    [Test]
    public void Whatsapp_and_signal_are_delivered_by_the_helper_intake()
    {
        IsReadByAPass(SourceKind.WhatsApp).ShouldBeTrue();
        IsReadByAPass(SourceKind.Signal).ShouldBeTrue();
        NotReadYet.ShouldBeEmpty();
    }

    private static bool IsReadByAPass(SourceKind kind) =>
        SourceAccountKinds.ValidPairs
            .Where(pair => pair.Kind == kind)
            .Select(pair => new SourceAccount { Kind = pair.Kind, AuthKind = pair.AuthKind })
            .Any(account => SourceAccountKinds.IsMailbox(account) || SourceAccountKinds.IsChat(account) || SourceAccountKinds.IsLinkedDevice(account));
}
