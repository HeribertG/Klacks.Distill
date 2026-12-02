// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using System.Text;
using Klacks.Distill.Api.Infrastructure.DiscourseAuthorisation;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The decryption and checks of the Discourse key payload (F7): OAEP with SHA-1 as OpenSSL's default, base64 with Ruby's line breaks,
/// the nonce, the api version and the key shape. The fixed vector was made once with
/// <c>openssl pkeyutl -encrypt -pkeyopt rsa_padding_mode:oaep</c> (OpenSSL 3.5.7) under a throwaway test key.
/// </summary>
[TestFixture]
public class DiscourseKeyPayloadTests
{
    private const string Key = "a1b2c3d4e5f60718293a4b5c6d7e8f90";
    private const string Nonce = "00112233445566778899aabbccddeeff";
    private const string ValidPlain = "{\"key\":\"" + Key + "\",\"nonce\":\"" + Nonce + "\",\"api\":4}";
    private const string InvalidInKey = "{\"key\":\"#\",\"nonce\":\"" + Nonce + "\",\"api\":4}";
    private const string InvalidInNonce = "{\"key\":\"" + Key + "\",\"nonce\":\"#\",\"api\":4}";
    private const byte InvalidByte = 0xFF;

    private const string OpenSslCipher =
        "SrBzrFJBLQFwUqcsFxrhddv49n+0OJ7fNWqinVMFbknKmSkqXNcnt/RhgLlXtb/K\n" +
        "pbyuyomPYHN5ey4otbcZngOFOmbuXZZdtMuTv499G6bcNlZ+QgELTicRBxqqi2Vv\n" +
        "iF7TnSq/BEeiFLyEtploI0A+WYcqvhRBWxDmM06+M/TqE4qJvYy6PwXn4G491cER\n" +
        "DsibzLnHaV41MnhZzTx/j9RZVils0TrhFZAMwios2s+uok/LNfOEEMqxIBoeWs0x\n" +
        "NsBC3mk25/zRI9nhmw8azx6r+VAMfU2mZ1jB3BniZEQAkVKRgk7KHYrbAMhzcQLA\n" +
        "i5q2rama6TqkRA5fue1tGg==\n";

    private const string OpenSslPrivateKey = """
        -----BEGIN PRIVATE KEY-----
        MIIEvQIBADANBgkqhkiG9w0BAQEFAASCBKcwggSjAgEAAoIBAQCTNqZJOSPZP0zK
        d4ouJ6s0pnWiuUF4Q9mRHzDGox3/fEPHd1J9qCmvimugcVGsFhfls4aR4Bx0Hwyw
        RkuJlDYXxHlq2n0JactSYUc1o2dEeAbN9WqjFBk3osjoaCFUj/s5X158V9aa+Yvr
        q9FlZKt7GcDYVTH7NF72OFNzi3uVrK/ZaE4ao2qimFX1WsA1oKamsUTOL1lt+w5i
        We2uIyGGZyMIp+eHgiRHdfr67Fc8kgvc0Pgl/aKIm9WPddhERxAfQQ1lHrbTUIUM
        AEFcuH3NpQYMEHBRreXUjp0t+GdpH+o3oYoHRlIXvH5cCdkA4YEEZQ46dEL1VJJl
        4lADTfdXAgMBAAECggEAALydSHCIxWWTtM+0WVbJfJH4tL/InBl61Ucar2PRmp28
        mRr3xrk4vDAtKbhneD0EEZo8ai589ffR0HAJoL6lJqlNEkPVrF5jLh5ehN40fhs7
        rXw09Gv9VFH0P3WF9S5jS342stidsljdYmiRu7gtQ4h1dp+2iFNSxlix0jo4fB9H
        MAizQco8MFrcprm84Xu5BB/qj2XuIr0l6gTnRs416AfevqZbOvXBV9Xlo8sl/A5b
        6yqGCnKK7yVcmldJCKUDL8aJ0dZEkP3qW+26jSSVQ3Tmz11d2AdiPD7acKYzguLW
        8stW0vnqwDBq+5q0qs6ubBeSX1gCt8qZQQ/GC06aAQKBgQDLWToIRT+iUKHegtm7
        HSYHk4gimfQWthDZzgZR+xKUh4Ga6WjNKMqpU3sm9JLW8vDhbzc6p4Cyqj5xc6x3
        qcJpLC2z0kzt1iF9NFpB/F7+Wobrj/qkoPC62aMadoHhCsI5lytqOT/+7oibbVo5
        FVVqCg+w1yNnsuTYKZBcQq3L4QKBgQC5VI+bTfs2sFy0pbZme+kPlY4QAeXFUXMP
        xBQoahlcasdEmCSo880Y7lQ2m5aNZXV6aJKN6C3PVMSciSRm5vhLzEQOWo5ZLTKo
        vpqyNVFgMv0dZhf5bjhHXfkGOhWeft9hTYFZUJF2+wW0FfQYfsmRsPjnmaapdntm
        NUYpiwxqNwKBgAYfMI0RMKI9VTIytEVa0ktGGMIZ6mxInOdBuZT8PwnzrmYwgrQy
        dy9z0PBSSp1oAPJ4e6wrYMeAMpMNzXJozO6HovSX7zL10FpJmjIEXAPCS++JjR0p
        rzWg2bUxPiW9Qi2jrG3tPUz6d2heeWngh4rCtMg5Idq8WwFa9vqgE0VhAoGAa3WM
        jxB4SQ2Zs2UijenrCQ4+gSmYgQDpJosa5RQgAGYphKxzFUPH+Fy4l7E/al0Z8RAR
        ahbl+QG9vsYGRWRHNCwMigYX471BUnayXAJuXMkz2ogH/qjaGQd0DRhA0NXf0BuQ
        lKkSr1p9xB22mz1owwFKUX/WEwyQIINjW1M0r6ECgYEAw6wPERSpBoABYc+dY8zT
        Ek4QQABh+FmxODhjIjKNBM2ef25/4tOzBXMH6BkZ6tbGfCzbEin8rVatk9MRbtmN
        UD8XYRcJtZ+KQFTOdHvbU+R5+UT5QLsioatXVjTx5sZh7y4wHaHkWHOANKCIUnKV
        8lEMOuerKz4df0FcM9BeXR0=
        -----END PRIVATE KEY-----
        """;

    private RSA _rsa = null!;

    [SetUp]
    public void SetUp() => _rsa = RSA.Create(3072);

    [TearDown]
    public void TearDown() => _rsa.Dispose();

    [Test]
    public void A_payload_encrypted_with_oaep_sha1_round_trips()
    {
        var payload = Encrypt(_rsa, Json(Key, Nonce, 4), RSAEncryptionPadding.OaepSHA1);

        DiscourseKeyPayload.DecryptKey(_rsa, payload, Nonce).ShouldBe(Key);
    }

    [Test]
    public void A_fixed_vector_made_by_openssl_oaep_decrypts()
    {
        using var openSslKey = RSA.Create();
        openSslKey.ImportFromPem(OpenSslPrivateKey);

        DiscourseKeyPayload.DecryptKey(openSslKey, OpenSslCipher, Nonce).ShouldBe(Key);
    }

    [Test]
    public void Line_breaks_inside_the_base64_are_ignored()
    {
        var payload = Encrypt(_rsa, Json(Key, Nonce, 4), RSAEncryptionPadding.OaepSHA1);
        var rubyStyle = string.Join("\n", payload.Chunk(60).Select(chunk => new string(chunk))) + "\n";

        DiscourseKeyPayload.DecryptKey(_rsa, rubyStyle, Nonce).ShouldBe(Key);
        DiscourseKeyPayload.DecryptKey(_rsa, rubyStyle.Replace("\n", "\r\n"), Nonce).ShouldBe(Key);
    }

    [TestCase(InvalidInKey, true)]
    [TestCase(InvalidInNonce, true)]
    [TestCase(ValidPlain, false)]
    public void Invalid_utf8_in_a_string_gives_no_key_and_no_exception(string json, bool broken)
    {
        var plain = Encoding.UTF8.GetBytes(json);
        if (broken)
        {
            plain[Array.IndexOf(plain, (byte)'#')] = InvalidByte;
        }

        var payload = Convert.ToBase64String(_rsa.Encrypt(plain, RSAEncryptionPadding.OaepSHA1));

        var result = Should.NotThrow(() => DiscourseKeyPayload.DecryptKey(_rsa, payload, Nonce));

        result.ShouldBe(broken ? null : Key);
    }

    private static string Json(string key, string nonce, int api) =>
        $"{{\"key\":\"{key}\",\"nonce\":\"{nonce}\",\"push\":false,\"api\":{api}}}";

    private static string Encrypt(RSA rsa, string plain, RSAEncryptionPadding padding) =>
        Convert.ToBase64String(rsa.Encrypt(Encoding.UTF8.GetBytes(plain), padding));
}
