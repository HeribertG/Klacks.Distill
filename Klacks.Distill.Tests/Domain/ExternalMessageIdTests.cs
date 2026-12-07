// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

[TestFixture]
public class ExternalMessageIdTests
{
    [Test]
    public void A_built_id_parses_back_into_its_uid_validity_and_uid()
    {
        var parsed = ExternalMessageId.TryParse(ExternalMessageId.Build(7, 4_294_967_295), out var uidValidity, out var uid);

        parsed.ShouldBeTrue();
        uidValidity.ShouldBe(7);
        uid.ShouldBe(4_294_967_295);
    }

    [TestCase("")]
    [TestCase("7")]
    [TestCase("7:")]
    [TestCase(":5")]
    [TestCase("7:5:1")]
    [TestCase("a:5")]
    [TestCase("7:b")]
    [TestCase("-7:5")]
    [TestCase("7:-5")]
    [TestCase(" 7:5")]
    [TestCase("7:0")]
    [TestCase("7:4294967296")]
    public void An_id_that_is_not_a_valid_mail_id_does_not_parse(string externalId)
    {
        ExternalMessageId.TryParse(externalId, out _, out _).ShouldBeFalse();
    }

    [Test]
    public void The_prefix_of_a_uid_validity_starts_every_id_built_with_it_and_no_id_of_another()
    {
        ExternalMessageId.PrefixOf(7).ShouldBe("7:");
        ExternalMessageId.Build(7, 5).ShouldStartWith(ExternalMessageId.PrefixOf(7));
        ExternalMessageId.Build(71, 5).ShouldNotStartWith(ExternalMessageId.PrefixOf(7));
    }
}
