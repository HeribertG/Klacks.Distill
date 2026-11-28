// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Infrastructure.Telegram;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The config callback (decision D5, Amendment B item 1): it answers the api_id, the api_hash, the device name and the app version, passes
/// exactly the library's harmless defaults (null) for the session key and the connection keys, and throws for every other key, so the
/// library's console prompts and its session file are never reached.
/// </summary>
[TestFixture]
public class TelegramClientConfigTests
{
    private const int ApiId = 12345;
    private const string ApiHash = "0123456789abcdef0123456789abcdef";
    private const string AppVersion = "1.2.3";

    private static readonly string[] DefaultedKeys =
        ["session_key", "server_address", "init_params", "system_version", "system_lang_code", "lang_pack", "lang_code"];

    private static readonly string[] RefusedKeys =
    [
        "phone_number", "verification_code", "email", "email_verification_code", "password", "first_name", "last_name", "bot_token",
        "firebase", "session_pathname", "user_id", "test_server", "something_new", string.Empty,
    ];

    [Test]
    public void The_config_answers_the_credentials_the_device_and_the_version()
    {
        var config = new TelegramClientConfig(ApiId, ApiHash, AppVersion);

        config.Answer("api_id").ShouldBe("12345");
        config.Answer("api_hash").ShouldBe(ApiHash);
        config.Answer("device_model").ShouldBe(TelegramDefaults.DeviceModel);
        config.Answer("app_version").ShouldBe(AppVersion);
    }

    [TestCaseSource(nameof(DefaultedKeys))]
    public void A_harmless_key_gets_the_library_default(string key)
    {
        new TelegramClientConfig(ApiId, ApiHash, AppVersion).Answer(key).ShouldBeNull();
    }

    [TestCaseSource(nameof(RefusedKeys))]
    public void Every_other_key_throws_and_never_returns_null(string key)
    {
        var exception = Should.Throw<InvalidOperationException>(() => new TelegramClientConfig(ApiId, ApiHash, AppVersion).Answer(key));

        exception.Message.ShouldNotContain(ApiHash);
    }

    [Test]
    public void The_text_form_shows_no_credential()
    {
        new TelegramClientConfig(ApiId, ApiHash, AppVersion).ToString()!.ShouldNotContain(ApiHash);
    }
}
