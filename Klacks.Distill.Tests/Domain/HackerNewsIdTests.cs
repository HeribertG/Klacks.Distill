// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

[TestFixture]
public class HackerNewsIdTests
{
    [TestCase("1")]
    [TestCase("8863")]
    [TestCase("123456789012345678")]
    public void Ids_of_1_to_18_digits_without_leading_zero_are_accepted(string value) => HackerNewsId.IsItemId(value).ShouldBeTrue();

    [TestCase("0")]
    [TestCase("08863")]
    [TestCase("-1")]
    [TestCase("+1")]
    [TestCase("12a")]
    [TestCase("1234567890123456789")]
    [TestCase("")]
    [TestCase(" 1")]
    [TestCase("١٢")]
    [TestCase(null)]
    public void Zero_leading_zero_sign_letters_and_19_digits_are_refused(string? value) => HackerNewsId.IsItemId(value).ShouldBeFalse();

    [Test]
    public void An_external_id_round_trips()
    {
        var externalId = HackerNewsId.BuildExternalId("2921983", "2921506");

        externalId.ShouldBe("2921983:2921506");
        HackerNewsId.TryParseExternalId(externalId, out var replyId, out var parentId).ShouldBeTrue();
        replyId.ShouldBe("2921983");
        parentId.ShouldBe("2921506");
    }

    [TestCase("2921983")]
    [TestCase("1:2:3")]
    [TestCase("0:1")]
    [TestCase("1:")]
    [TestCase(":1")]
    [TestCase("")]
    [TestCase(null)]
    public void A_malformed_external_id_is_not_parsed(string? value)
    {
        HackerNewsId.TryParseExternalId(value, out var replyId, out var parentId).ShouldBeFalse();
        replyId.ShouldBeNull();
        parentId.ShouldBeNull();
    }

    [TestCase("0", "1")]
    [TestCase("1", "x")]
    [TestCase("", "1")]
    public void Building_with_a_bad_id_throws(string replyId, string parentId) =>
        Should.Throw<ArgumentException>(() => HackerNewsId.BuildExternalId(replyId, parentId));
}
