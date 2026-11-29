// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text;
using Klacks.Distill.Tests.Integration;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// A request body that is refused (malformed JSON, wrong type, too long) must never come back in the 400 answer, because the same
/// bodies carry the owner password, a mailbox password or an API key. Malformed JSON is the dangerous case: the framework quotes the
/// offending character of the body in its parse error.
/// </summary>
[TestFixture]
public class RefusedBodyEchoTests
{
    private const string SecretStart = "Z";
    private const string Secret = SecretStart + "q-secret-6d1e";
    private const string QuotedSecretStart = "'" + SecretStart + "'";
    private const string JsonMediaType = "application/json";
    private const int TooLongLength = 6000;
    private const string FieldPlaceholder = "@field@";

    private static readonly string[] BodyTemplates =
    [
        "{\"@field@\":" + Secret + "}",
        "{\"@field@\":\"abc\\" + SecretStart + "\"}",
        "{\"@field@\":[\"" + Secret + "\"]}",
        "{\"@field@\":{\"x\":\"" + Secret + "\"}}",
        "{\"@field@\":\"" + Secret,
        "{\"@field@\":\"" + Secret + new string('x', TooLongLength) + "\"}",
        "{\"@field@\":123" + SecretStart + "}",
    ];

    private DistillApiFactory _factory = null!;
    private HttpClient _client = null!;
    private Guid _accountId;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _factory = new DistillApiFactory();
        _client = await _factory.CreateSignedInClientAsync();
        var created = await _client.PostAsync(
            "/api/source-accounts",
            new StringContent(
                "{\"displayName\":\"A\",\"host\":\"imap.echo-test.example\",\"port\":993,\"useSsl\":true,\"userName\":\"u\",\"password\":\"p\"}",
                Encoding.UTF8,
                JsonMediaType));
        _accountId = Guid.Parse((await created.Content.ReadAsStringAsync()).Trim('"'));
    }

    [TearDown]
    public void TearDown()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    private static IEnumerable<TestCaseData> Routes()
    {
        yield return new TestCaseData("POST", "/api/session/login", "password");
        yield return new TestCaseData("POST", "/api/session/setup", "password");
        yield return new TestCaseData("POST", "/api/session/password", "newPassword");
        yield return new TestCaseData("POST", "/api/session/password", "currentPassword");
        yield return new TestCaseData("POST", "/api/source-accounts", "password");
        yield return new TestCaseData("PUT", "/api/source-accounts/{id}/password", "password");
        yield return new TestCaseData("PUT", "/api/llm/providers/deepseek", "apiKey");
        yield return new TestCaseData("POST", "/api/llm/providers", "apiKey");
        yield return new TestCaseData("PUT", "/api/speech/settings", "apiKey");
        yield return new TestCaseData("PUT", "/api/speech/settings", "localSttUrl");
        yield return new TestCaseData("POST", "/api/slack-accounts", "userToken");
        yield return new TestCaseData("PUT", "/api/slack-accounts/{id}/token", "userToken");
        yield return new TestCaseData("POST", "/api/telegram-sign-ins", "apiHash");
        yield return new TestCaseData("POST", "/api/telegram-sign-ins", "phoneNumber");
        yield return new TestCaseData("POST", "/api/telegram-sign-ins/accounts/{id}", "phoneNumber");
        yield return new TestCaseData("POST", "/api/telegram-sign-ins/11111111-2222-3333-4444-555555555555/code", "code");
        yield return new TestCaseData("POST", "/api/telegram-sign-ins/11111111-2222-3333-4444-555555555555/password", "password");
        yield return new TestCaseData("POST", "/api/linked-device-links", "phone");
        yield return new TestCaseData("POST", "/api/linked-device-links/accounts/{id}", "phone");
    }

    [TestCaseSource(nameof(Routes))]
    public async Task A_refused_body_is_a_bad_request_that_never_repeats_what_was_sent(string method, string route, string field)
    {
        var bodies = BodyTemplates.Select(template => template.Replace(FieldPlaceholder, field)).ToList();

        foreach (var body in bodies)
        {
            using var request = new HttpRequestMessage(new HttpMethod(method), route.Replace("{id}", _accountId.ToString()))
            {
                Content = new StringContent(body, Encoding.UTF8, JsonMediaType),
            };

            var response = await _client.SendAsync(request);
            var text = await response.Content.ReadAsStringAsync();

            response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, $"{route} {body[..Math.Min(40, body.Length)]}");
            text.ShouldNotContain(Secret, customMessage: route);
            text.ShouldNotContain(QuotedSecretStart, customMessage: $"{route} {body[..Math.Min(40, body.Length)]}");
        }
    }
}
