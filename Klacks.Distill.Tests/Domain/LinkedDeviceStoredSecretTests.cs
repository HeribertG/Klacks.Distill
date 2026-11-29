// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

[TestFixture]
public class LinkedDeviceStoredSecretTests
{
    private static readonly byte[] Key = Enumerable.Range(0, 32).Select(value => (byte)value).ToArray();
    private static readonly Guid LinkId = Guid.Parse("0f0f0f0f-0000-4000-8000-000000000001");

    [Test]
    public void A_secret_round_trips_through_its_json()
    {
        var json = LinkedDeviceStoredSecret.Create(Key, LinkId).Serialize();

        LinkedDeviceStoredSecret.TryParse(json, out var parsed).ShouldBeTrue();
        parsed!.StoreKey.ShouldBe(Key);
        parsed.LinkId.ShouldBe(LinkId);
    }

    [Test]
    public void Its_string_form_shows_neither_value()
    {
        var text = LinkedDeviceStoredSecret.Create(Key, LinkId).ToString();

        text.ShouldNotContain(Convert.ToBase64String(Key));
        text.ShouldNotContain(LinkId.ToString());
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("{")]
    [TestCase("{\"storeKey\":\"AAEC\",\"linkId\":\"0f0f0f0f-0000-4000-8000-000000000001\"}")]
    [TestCase("{\"storeKey\":\"not base64!\",\"linkId\":\"0f0f0f0f-0000-4000-8000-000000000001\"}")]
    [TestCase("{\"storeKey\":\"AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHh8=\",\"linkId\":\"00000000-0000-0000-0000-000000000000\"}")]
    [TestCase("{\"storeKey\":\"AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHh8=\"}")]
    public void A_malformed_secret_does_not_parse(string? json)
    {
        LinkedDeviceStoredSecret.TryParse(json, out _).ShouldBeFalse();
    }

    [Test]
    public void A_key_that_is_not_32_bytes_cannot_be_created()
    {
        Should.Throw<ArgumentException>(() => LinkedDeviceStoredSecret.Create(new byte[16], LinkId));
        Should.Throw<ArgumentException>(() => LinkedDeviceStoredSecret.Create(Key, Guid.Empty));
    }
}
