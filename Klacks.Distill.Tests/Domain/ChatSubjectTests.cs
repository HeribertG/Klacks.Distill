// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

[TestFixture]
public class ChatSubjectTests
{
    [Test]
    public void A_thread_subject_carries_the_suffix_and_gives_back_its_label()
    {
        var subject = ChatSubject.Build(ChatSubject.Channel("general"), inThread: true);

        subject.ShouldBe("#general (Thread)");
        ChatSubject.LabelOf(subject).ShouldBe("#general");
    }

    [Test]
    public void A_subject_outside_a_thread_is_the_label_itself()
    {
        ChatSubject.Build("Anna Muster", inThread: false).ShouldBe("Anna Muster");
        ChatSubject.LabelOf("Anna Muster").ShouldBe("Anna Muster");
    }

    [TestCase("")]
    [TestCase("   ")]
    public void An_empty_label_stays_empty_in_a_thread_and_as_a_channel(string label)
    {
        ChatSubject.Build(label, inThread: true).ShouldBeEmpty();
        ChatSubject.Build(label, inThread: false).ShouldBeEmpty();
        ChatSubject.Channel(label).ShouldBeEmpty();
        ChatSubject.LabelOf(string.Empty).ShouldBeEmpty();
    }
}
