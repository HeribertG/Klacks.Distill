// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public class NoteImportanceFloorTests
{
    [TestCase(NoteKind.Request, 1, 3)]
    [TestCase(NoteKind.Request, 2, 3)]
    [TestCase(NoteKind.Reply, 1, 3)]
    [TestCase(NoteKind.Reply, 2, 3)]
    [TestCase(NoteKind.Request, 3, 3)]
    [TestCase(NoteKind.Reply, 3, 3)]
    [TestCase(NoteKind.Request, 4, 4)]
    [TestCase(NoteKind.Request, 5, 5)]
    [TestCase(NoteKind.Reply, 4, 4)]
    [TestCase(NoteKind.Reply, 5, 5)]
    [TestCase(NoteKind.Notification, 1, 1)]
    [TestCase(NoteKind.Notification, 2, 2)]
    [TestCase(NoteKind.Notification, 3, 3)]
    [TestCase(NoteKind.Notification, 4, 4)]
    [TestCase(NoteKind.Notification, 5, 5)]
    public void A_request_or_a_reply_never_falls_below_three_and_nothing_else_changes(NoteKind kind, int importance, int expected)
    {
        NoteImportanceFloor.Apply(kind, importance).ShouldBe(expected);
    }
}
