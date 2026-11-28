// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Frozen;
using System.Globalization;
using Klacks.Distill.Api.Application.Constants;

namespace Klacks.Distill.Api.Infrastructure.Telegram;

/// <summary>
/// The config callback of the WTelegram client (decision D5, T0 result R2). It answers the api_id, the api_hash, the device name and the
/// app version itself. It answers null (the library's harmless default) for exactly the keys the library asks on Distill's paths and
/// that need no value from Distill: <c>session_key</c> (asked at construction; null makes the library use the api_hash as the AES key
/// of the session bytes, which is acceptable because Distill protects those bytes again with its own secret protector before it
/// stores them, and the api_hash is stored only inside that same protected value), <c>server_address</c> (Telegram's default data
/// centre) and the connection keys <c>init_params</c>, <c>system_version</c>, <c>system_lang_code</c>, <c>lang_pack</c>,
/// <c>lang_code</c>. It throws for every other key, in particular the interactive ones (phone number, code, password, e-mail, names,
/// bot token), whose library default would prompt on the console, and the session file path, whose default would write the session
/// to disk; it never returns null for any of them. The api_hash is a secret: this class has no text form beyond its type name.
/// </summary>
/// <param name="apiId">The user's own api_id</param>
/// <param name="apiHash">The user's own api_hash</param>
/// <param name="appVersion">Distill's version, shown with the device in Telegram's Devices list</param>
public sealed class TelegramClientConfig(int apiId, string apiHash, string appVersion)
{
    private const string ApiIdKey = "api_id";
    private const string ApiHashKey = "api_hash";
    private const string DeviceModelKey = "device_model";
    private const string AppVersionKey = "app_version";
    private const string SessionKeyKey = "session_key";
    private const string ServerAddressKey = "server_address";
    private const string InitParamsKey = "init_params";
    private const string SystemVersionKey = "system_version";
    private const string SystemLangCodeKey = "system_lang_code";
    private const string LangPackKey = "lang_pack";
    private const string LangCodeKey = "lang_code";

    private static readonly FrozenSet<string> DefaultedKeys = new[]
    {
        SessionKeyKey, ServerAddressKey, InitParamsKey, SystemVersionKey, SystemLangCodeKey, LangPackKey, LangCodeKey,
    }.ToFrozenSet(StringComparer.Ordinal);

    public string? Answer(string what) => what switch
    {
        ApiIdKey => apiId.ToString(CultureInfo.InvariantCulture),
        ApiHashKey => apiHash,
        DeviceModelKey => TelegramDefaults.DeviceModel,
        AppVersionKey => appVersion,
        _ when DefaultedKeys.Contains(what) => null,
        _ => throw new InvalidOperationException($"The Telegram client asked for a configuration value Distill never gives: {what}"),
    };
}
