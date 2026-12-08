// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.Graph;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The choice among several copies of one mail (owner decision of 2026-12-08): the Inbox copy, else the first copy outside Deleted
/// Items (a copy without a folder id counts as outside), the trash copy only when every copy lies there, the oldest received among
/// the candidates of a step, and nothing without the folder id a step needs.
/// </summary>
[TestFixture]
public class GraphMailCopyChoiceTests
{
    private const string Inbox = "inbox-id";
    private const string Trash = "trash-id";

    private static readonly GraphMailCopy InTrash = new("https://outlook.live.com/owa/?ItemID=t", Trash);
    private static readonly GraphMailCopy InArchive = new("https://outlook.live.com/owa/?ItemID=a", "archive-id");
    private static readonly GraphMailCopy InInbox = new("https://outlook.live.com/owa/?ItemID=i", Inbox);

    [Test]
    public void The_inbox_copy_is_chosen_wherever_it_stands()
    {
        GraphMailCopyChoice.InInbox([InTrash, InArchive, InInbox], Inbox).ShouldBe(InInbox);
    }

    [Test]
    public void Without_an_inbox_copy_or_an_inbox_id_the_inbox_step_chooses_nothing()
    {
        GraphMailCopyChoice.InInbox([InTrash, InArchive], Inbox).ShouldBeNull();
        GraphMailCopyChoice.InInbox([InInbox], null).ShouldBeNull();
    }

    [Test]
    public void The_first_copy_outside_deleted_items_is_chosen()
    {
        GraphMailCopyChoice.OutsideDeletedItems([InTrash, InArchive, InInbox], Trash).ShouldBe(InArchive);
    }

    [Test]
    public void A_copy_in_deleted_items_is_chosen_only_when_every_copy_lies_there()
    {
        var second = InTrash with { WebLink = "https://outlook.live.com/owa/?ItemID=t2" };

        GraphMailCopyChoice.OutsideDeletedItems([InTrash, second], Trash).ShouldBe(InTrash);
    }

    [Test]
    public void Without_the_deleted_items_id_nothing_is_chosen()
    {
        GraphMailCopyChoice.OutsideDeletedItems([InTrash, InArchive], null).ShouldBeNull();
    }

    [Test]
    public void Of_several_inbox_copies_the_oldest_received_wins_and_a_copy_without_a_time_comes_last()
    {
        var older = InInbox with { WebLink = "https://outlook.live.com/owa/?ItemID=old", ReceivedUtc = new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero) };
        var newer = InInbox with { WebLink = "https://outlook.live.com/owa/?ItemID=new", ReceivedUtc = new DateTimeOffset(2026, 12, 8, 9, 0, 0, TimeSpan.Zero) };

        GraphMailCopyChoice.InInbox([InInbox, newer, older], Inbox).ShouldBe(older);
    }

    [Test]
    public void Outside_deleted_items_the_oldest_received_wins()
    {
        var older = InArchive with { ReceivedUtc = new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero) };
        var newer = InArchive with { WebLink = "https://outlook.live.com/owa/?ItemID=new", ReceivedUtc = new DateTimeOffset(2026, 12, 8, 9, 0, 0, TimeSpan.Zero) };

        GraphMailCopyChoice.OutsideDeletedItems([InTrash, newer, older], Trash).ShouldBe(older);
    }

    [Test]
    public void A_copy_without_a_folder_id_counts_as_outside_deleted_items()
    {
        var withoutFolder = new GraphMailCopy("https://outlook.live.com/owa/?ItemID=n", null);

        GraphMailCopyChoice.OutsideDeletedItems([InTrash, withoutFolder], Trash).ShouldBe(withoutFolder);
    }
}
