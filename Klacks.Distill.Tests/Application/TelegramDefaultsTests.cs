// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The bounds of the Telegram reader that only work together: a group is entered only while all its search calls are left, so the
/// calls reserved for the chats polled longest ago must hold one whole group search, or a group reached only through that turn could
/// never be searched.
/// </summary>
[TestFixture]
public class TelegramDefaultsTests
{
    [Test]
    public void The_calls_reserved_for_the_chats_polled_longest_ago_hold_one_whole_group_search()
    {
        var reserved = TelegramDefaults.ReservedOldestPolledCalls;
        var groupSearch = TelegramDefaults.MaxSearchCallsPerGroupPerPass;

        reserved.ShouldBeGreaterThanOrEqualTo(groupSearch);
        TelegramDefaults.MaxPriorityCallsPerPass.ShouldBe(TelegramDefaults.MaxPeerCallsPerPass - reserved);
    }
}
