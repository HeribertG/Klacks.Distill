// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// A scripted Discourse forum for the four authorisation routes, in memory. By default it is a forum with the device flow: basic-info
/// answers a title, the HEAD probe answers version 4 with the device code, the device request answers fixed well-formed codes, and a
/// poll answers <see cref="PollStatus"/>; for <c>authorized</c> it encrypts <see cref="PayloadJson"/> (or a payload with
/// <see cref="Key"/> and the posted nonce) with the posted public key (OAEP SHA-1, base64 with a line break every 60 characters like
/// Ruby). Every field can be changed per test; <see cref="Http"/> records every request.
/// </summary>
internal sealed class FakeDiscourseAuthorisationHandler : IDisposable
{
    internal const string Host = "forum.example";
    internal const string DeviceCode = "aa11bb22cc33dd44ee55ff6677889900aa11bb22cc33dd44ee55ff6677889900";
    internal const string UserCode = "ABCD-EFGH";
    internal const string RequestToken = "Ab-_9xYz";
    internal const string Key = "0123456789abcdef0123456789abcdef";
    internal const string ProbePath = "user-api-key/new";
    internal const string InfoPath = "site/basic-info.json";
    internal const string DevicePath = "user-api-key/device.json";
    internal const string PollPath = "user-api-key/device/poll.json";
    private const int Base64LineLength = 60;

    internal FakeDiscourseAuthorisationHandler()
    {
        Http.On(InfoPath, _ => FakeHttpAnswer.Json(InfoJson));
        Http.On(ProbePath, _ => FakeHttpAnswer.WithStatus(HttpStatusCode.OK, ProbeHeaders));
        Http.On(DevicePath, request =>
        {
            var body = JsonNode.Parse(request.Body)!.AsObject();
            PostedNonce = body["nonce"]?.GetValue<string>();
            PostedPublicKey = body["public_key"]?.GetValue<string>();
            return DeviceAnswer ?? FakeHttpAnswer.Json(DeviceJson);
        });
        Http.On(PollPath, _ => PollAnswer ?? FakeHttpAnswer.Json(PollJson()));
    }

    internal FakeDiscourseHttpHandler Http { get; } = new();

    internal string InfoJson { get; set; } = "{\"title\":\"Forum Title\",\"description\":\"d\",\"login_required\":false,\"locale\":\"en\"}";

    internal Dictionary<string, string> ProbeHeaders { get; } = new(StringComparer.OrdinalIgnoreCase)
    {
        ["auth-api-version"] = "4",
        ["auth-api-device-code"] = "true",
    };

    internal string DeviceJson { get; set; } = new JsonObject
    {
        ["device_code"] = DeviceCode,
        ["user_code"] = UserCode,
        ["verification_uri"] = $"https://{Host}/user-api-key/activate",
        ["verification_uri_with_request"] = $"https://{Host}/user-api-key/activate?request={RequestToken}",
        ["expires_in"] = 600,
        ["interval"] = 5,
    }.ToJsonString();

    internal FakeHttpAnswer? DeviceAnswer { get; set; }

    internal FakeHttpAnswer? PollAnswer { get; set; }

    internal string PollStatus { get; set; } = "authorization_pending";

    internal string? PayloadJson { get; set; }

    internal RSAEncryptionPadding Padding { get; set; } = RSAEncryptionPadding.OaepSHA1;

    internal string? PostedNonce { get; private set; }

    internal string? PostedPublicKey { get; private set; }

    internal IReadOnlyList<FakeHttpRequest> PollRequests => Http.RequestsFor(PollPath);

    public void Dispose() => Http.Dispose();

    private string PollJson()
    {
        var answer = new JsonObject { ["status"] = PollStatus };
        if (PollStatus == "authorized")
        {
            answer["payload"] = EncryptedPayload();
        }

        return answer.ToJsonString();
    }

    private string EncryptedPayload()
    {
        using var rsa = RSA.Create();
        rsa.ImportFromPem(PostedPublicKey!);
        var plain = PayloadJson ?? JsonSerializer.Serialize(new { key = Key, nonce = PostedNonce, push = false, api = 4 });
        var base64 = Convert.ToBase64String(rsa.Encrypt(Encoding.UTF8.GetBytes(plain), Padding));
        return string.Join("\n", base64.Chunk(Base64LineLength).Select(chunk => new string(chunk))) + "\n";
    }
}
