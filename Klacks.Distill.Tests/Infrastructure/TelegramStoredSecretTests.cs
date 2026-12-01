// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Exceptions;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Telegram;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The stored Telegram secret round-trips and refuses damaged values; it and the other Telegram classes that hold a secret (the
/// connection request, the sent code, the call exception, the refusal) print none of it. These are classes, which the record guards do
/// not see.
/// </summary>
[TestFixture]
public class TelegramStoredSecretTests
{
    private const string ApiHash = "0123456789abcdef0123456789abcdef";
    private const string PhoneCodeHash = "phone-code-hash-marker-91c2";

    [Test]
    public void The_secret_round_trips_and_its_text_form_shows_nothing()
    {
        var secret = TelegramStoredSecret.From(ApiHash, [1, 2, 3, 250]);

        TelegramStoredSecret.TryParse(secret.Serialize(), out var parsed).ShouldBeTrue();
        parsed!.ApiHash.ShouldBe(ApiHash);
        parsed.Session.ShouldBe(new byte[] { 1, 2, 3, 250 });
        secret.ToString()!.ShouldNotContain(ApiHash);
        secret.ToString()!.ShouldNotContain(secret.SessionBase64);
    }

    [Test]
    public void The_authorization_id_round_trips_survives_a_rotation_and_is_absent_from_a_value_stored_before_it_existed()
    {
        var authorization = Guid.NewGuid();
        var secret = TelegramStoredSecret.From(ApiHash, [1, 2, 3], authorization);

        TelegramStoredSecret.TryParse(secret.Serialize(), out var parsed).ShouldBeTrue();
        parsed!.AuthorizationId.ShouldBe(authorization);
        var rotated = parsed.WithSession([4, 5]);
        rotated.AuthorizationId.ShouldBe(authorization);
        rotated.ApiHash.ShouldBe(ApiHash);
        rotated.Session.ShouldBe(new byte[] { 4, 5 });
        TelegramStoredSecret.TryParse("{\"apiHash\":\"x\",\"session\":\"AQID\"}", out var legacy).ShouldBeTrue();
        legacy!.AuthorizationId.ShouldBeNull();
        TelegramStoredSecret.From(ApiHash, [1]).Serialize().ShouldNotContain("authorization");
        secret.ToString()!.ShouldNotContain(authorization.ToString());
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("not json")]
    [TestCase("{\"apiHash\":\"\",\"session\":\"AQID\"}")]
    [TestCase("{\"apiHash\":\"x\",\"session\":\"%%%\"}")]
    [TestCase("{\"apiHash\":\"x\"}")]
    [TestCase("{\"session\":\"AQID\"}")]
    [TestCase("[]")]
    public void A_damaged_secret_is_refused(string? json)
    {
        TelegramStoredSecret.TryParse(json, out _).ShouldBeFalse();
    }

    [Test]
    public void The_telegram_classes_that_hold_a_secret_print_none_of_it()
    {
        var session = new byte[] { 9, 8, 7 };
        var request = new TelegramConnectionRequest(Guid.NewGuid(), 1, ApiHash, session, TelegramConnectionPurpose.Pass, NotificationReadMode.None, 0);
        var sentCode = new TelegramSentCode(PhoneCodeHash, TelegramCodeDelivery.App, false);

        request.ToString()!.ShouldNotContain(ApiHash);
        request.ToString()!.ShouldNotContain(Convert.ToBase64String(session));
        sentCode.ToString()!.ShouldNotContain(PhoneCodeHash);
        new TelegramCallException(TelegramErrorKind.FloodWait, 30).ToString().ShouldNotContain(ApiHash);
        new TelegramMethodRefusedException("Auth_LogOut").Message.ShouldBe("Telegram request refused by the read-only allow-list: Auth_LogOut");
    }
}
