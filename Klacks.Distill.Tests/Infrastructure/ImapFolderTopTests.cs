// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.Mail;
using MailKit;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

[TestFixture]
public class ImapFolderTopTests
{
    [Test]
    public void The_top_is_one_below_the_next_uid()
    {
        ImapFolderTop.Of(new UniqueId(42)).ShouldBe(41);
    }

    [Test]
    public void An_empty_folder_has_top_zero()
    {
        ImapFolderTop.Of(new UniqueId(1)).ShouldBe(0);
    }

    [Test]
    public void The_largest_next_uid_gives_a_top_one_below_it_without_overflow()
    {
        ImapFolderTop.Of(new UniqueId(uint.MaxValue)).ShouldBe((long)uint.MaxValue - 1);
    }

    [Test]
    public void A_folder_without_a_next_uid_has_no_top()
    {
        ImapFolderTop.Of(null).ShouldBeNull();
    }

    [Test]
    public void An_invalid_next_uid_gives_no_top()
    {
        ImapFolderTop.Of(UniqueId.Invalid).ShouldBeNull();
    }
}
