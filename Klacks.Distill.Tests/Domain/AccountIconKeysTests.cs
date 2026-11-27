// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

[TestFixture]
public class AccountIconKeysTests
{
    private static readonly string[] Expected =
    [
        "mail-at", "mail-unread", "mail-envelope", "mail-alert", "chat-lines", "chat-dots", "chat-smile",
        "network-professional", "network-forum", "network-community", "network-video", "network-feed",
    ];

    [Test]
    public void The_allowed_keys_are_exactly_the_twelve_in_their_order_and_none_exceeds_the_column()
    {
        AccountIconKeys.All.ShouldBe(Expected);
        AccountIconKeys.All.ShouldAllBe(key => key.Length <= FieldLimits.IconKeyLength);
    }

    [TestCase("mail-at", true)]
    [TestCase("network-feed", true)]
    [TestCase("Mail-At", false)]
    [TestCase("MAIL-AT", false)]
    [TestCase(" mail-at", false)]
    [TestCase("mail-at ", false)]
    [TestCase("", false)]
    [TestCase(null, false)]
    [TestCase("chat", false)]
    public void The_comparison_is_ordinal_and_case_sensitive(string? key, bool allowed)
    {
        AccountIconKeys.IsAllowed(key).ShouldBe(allowed);
        AccountIconKeys.OrNull(key).ShouldBe(allowed ? key : null);
    }
}
