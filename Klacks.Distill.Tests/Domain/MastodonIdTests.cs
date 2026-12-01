// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

[TestFixture]
public class MastodonIdTests
{
    private static readonly string MaxId = new('9', 24);

    [TestCase("1")]
    [TestCase("109876543210987654")]
    public void An_id_of_digits_up_to_24_is_accepted(string value) => MastodonId.IsId(value).ShouldBeTrue();

    [Test]
    public void An_id_of_24_nines_is_accepted() => MastodonId.IsId(MaxId).ShouldBeTrue();

    [TestCase(null)]
    [TestCase("")]
    [TestCase("0")]
    [TestCase("012")]
    [TestCase("-1")]
    [TestCase("+1")]
    [TestCase(" 1")]
    [TestCase("1 ")]
    [TestCase("1a")]
    [TestCase("abc")]
    [TestCase("1.5")]
    [TestCase("1_000")]
    public void Empty_null_zero_leading_zero_sign_space_letter_and_other_forms_are_refused(string? value) =>
        MastodonId.IsId(value).ShouldBeFalse();

    [Test]
    public void An_id_of_25_digits_is_refused() => MastodonId.IsId(new string('9', MastodonId.MaxLength + 1)).ShouldBeFalse();

    [Test]
    public void An_external_id_round_trips_and_stays_under_100_characters()
    {
        var externalId = MastodonId.BuildExternalId(MaxId, MaxId);

        externalId.Length.ShouldBeLessThan(FieldLimits.ExternalIdLength);
        MastodonId.TryParseExternalId(externalId, out var notificationId, out var statusId).ShouldBeTrue();
        notificationId.ShouldBe(MaxId);
        statusId.ShouldBe(MaxId);
        MastodonId.BuildExternalId("12", "34").ShouldBe("12:34");
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("12")]
    [TestCase("12:34:56")]
    [TestCase("12:")]
    [TestCase(":34")]
    [TestCase(":")]
    [TestCase("ab:cd")]
    [TestCase("12:3x")]
    [TestCase("012:34")]
    [TestCase("12:0")]
    public void A_malformed_external_id_is_not_parsed(string? externalId) =>
        MastodonId.TryParseExternalId(externalId, out _, out _).ShouldBeFalse();

    [TestCase("x", "1")]
    [TestCase("1", "x")]
    [TestCase("", "1")]
    [TestCase("1", "")]
    [TestCase("0", "1")]
    public void Building_with_a_bad_id_throws(string notificationId, string statusId) =>
        Should.Throw<ArgumentException>(() => MastodonId.BuildExternalId(notificationId, statusId));
}
