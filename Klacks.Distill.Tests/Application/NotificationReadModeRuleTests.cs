// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public class NotificationReadModeRuleTests
{
    [TestCase(SourceProcessingMode.Distill, SourceProcessingMode.Distill, SourceProcessingMode.Distill)]
    [TestCase(SourceProcessingMode.Distill, SourceProcessingMode.NotifyOnly, SourceProcessingMode.NotifyOnly)]
    [TestCase(SourceProcessingMode.NotifyOnly, SourceProcessingMode.Distill, SourceProcessingMode.NotifyOnly)]
    [TestCase(SourceProcessingMode.NotifyOnly, SourceProcessingMode.NotifyOnly, SourceProcessingMode.NotifyOnly)]
    public void Distill_needs_both_the_given_and_the_stored_mode(
        SourceProcessingMode given, SourceProcessingMode stored, SourceProcessingMode expected) =>
        NotificationReadModeRule.StricterMode(given, Account(stored, notifyPreview: true)).ShouldBe(expected);

    [TestCase(true, NotificationReadMode.Preview)]
    [TestCase(false, NotificationReadMode.None)]
    public void Notify_only_gives_preview_or_none_by_the_switch(bool notifyPreview, NotificationReadMode expected)
    {
        var account = Account(SourceProcessingMode.NotifyOnly, notifyPreview);

        NotificationReadModeRule.ReadModeOf(SourceProcessingMode.NotifyOnly, account).ShouldBe(expected);
        NotificationReadModeRule.ReadModeOf(SourceProcessingMode.Distill, account).ShouldBe(NotificationReadMode.Text);
    }

    private static SourceAccount Account(SourceProcessingMode mode, bool notifyPreview) => new()
    {
        Kind = SourceKind.Mastodon,
        AuthKind = SourceAuthKind.MastodonToken,
        ProcessingMode = mode,
        NotifyPreviewEnabled = notifyPreview,
    };
}
