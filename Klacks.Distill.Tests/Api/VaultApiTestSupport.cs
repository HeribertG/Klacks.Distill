// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Klacks.Distill.Api.Application.Vault;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Klacks.Distill.Api.Presentation.Constants;
using Klacks.Distill.Tests.Integration;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Net.Http.Headers;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// What the vault API tests share: the requests the browser extension sends (its origin, the guard header, the bearer token, no cookie
/// and no followed redirect), a pairing code seeded straight into the test database (the owner route that creates one is a later
/// task), the pairing itself and the check of a refusal body. The refusal words are written out here and in the tests on purpose: the
/// extension reads these exact words, so a renamed enum member must fail a test.
/// </summary>
internal static class VaultApiTestSupport
{
    internal const string ExtensionOrigin = "chrome-extension://abcdefghijklmnopabcdefghijklmnop";
    internal const string OtherExtensionOrigin = "chrome-extension://bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";
    internal const string WebOrigin = "https://evil.example";
    internal const string PairPath = "/api/vault/device/pair";
    internal const string VaultPath = "/api/vault/device/vault";
    internal const string KeyPath = "/api/vault/device/vault/key";
    internal const string EntriesPath = "/api/vault/device/entries";
    internal const string PairingCode = "ABCD-EFGH";
    internal const string WrongPairingCode = "ZZZZ-ZZZZ";
    internal const string DeviceName = "Chrome Büro";
    internal const string TokenPrefix = "distill_vault_";
    internal const string BearerScheme = "Bearer";
    internal const string KdfAlgorithm = "PBKDF2-SHA256";
    internal const int KdfIterations = 1_000_000;
    internal const int SaltBytes = 16;
    internal const int IvBytes = 12;
    internal const int WrappedKeyBytes = 48;

    private const string ResultProperty = "result";
    private const string PlainKeyProperty = "plainKey";

    internal static HttpClient CreateExtensionClient(DistillApiFactory factory) =>
        factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = factory.ClientOptions.BaseAddress,
            AllowAutoRedirect = false,
            HandleCookies = false,
        });

    internal static async Task SeedPairingCodeAsync(string code = PairingCode)
    {
        await using var context = TestDatabase.CreateContext();
        var now = DateTime.UtcNow;
        await new ChannelVaultRepository(context).SetPairingCodeAsync(
            VaultSecretGenerator.HashPairingCode(VaultSecretGenerator.NormalizePairingCode(code)!),
            now.AddMinutes(VaultDefaults.PairingCodeLifetimeMinutes),
            now,
            CancellationToken.None);
    }

    /// <param name="plainKey">The device token, or null for a request without an <c>Authorization</c> header</param>
    /// <param name="body">The JSON body, or null for none</param>
    /// <param name="origin">The <c>Origin</c> header, or null for none</param>
    /// <param name="guardHeader">False leaves out the header the request guard asks of every write</param>
    internal static HttpRequestMessage Request(
        HttpMethod method, string path, string? plainKey = null, object? body = null, string? origin = ExtensionOrigin, bool guardHeader = true)
    {
        var request = new HttpRequestMessage(method, path);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        if (plainKey is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue(BearerScheme, plainKey);
        }

        if (origin is not null)
        {
            request.Headers.Add(HeaderNames.Origin, origin);
        }

        if (guardHeader)
        {
            request.Headers.Add(RequestGuardHeaders.RequiredHeaderName, RequestGuardHeaders.RequiredHeaderValue);
        }

        return request;
    }

    internal static Task<HttpResponseMessage> SendPairAsync(
        HttpClient client, string code = PairingCode, string deviceName = DeviceName, string? origin = ExtensionOrigin, bool guardHeader = true) =>
        client.SendAsync(Request(HttpMethod.Post, PairPath, body: new { code, deviceName }, origin: origin, guardHeader: guardHeader));

    internal static async Task<string> PairAsync(HttpClient client, string? origin = ExtensionOrigin)
    {
        await SeedPairingCodeAsync();
        var response = await SendPairAsync(client, origin: origin);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await ReadJsonAsync(response)).GetProperty(PlainKeyProperty).GetString()!;
    }

    internal static object KeyBody(
        int expectedKeyVersion = 0,
        string algorithm = KdfAlgorithm,
        int iterations = KdfIterations,
        int saltBytes = SaltBytes,
        int wrapIvBytes = IvBytes,
        int wrappedKeyBytes = WrappedKeyBytes) => new
        {
            expectedKeyVersion,
            kdf = new { algorithm, iterations, salt = Bytes(saltBytes, 1) },
            wrapIv = Bytes(wrapIvBytes, 2),
            wrappedKey = Bytes(wrappedKeyBytes, 3),
        };

    /// <param name="length">How many bytes</param>
    /// <param name="seed">The first byte; every further byte is one higher, so two arrays of one test differ</param>
    internal static byte[] Bytes(int length, byte seed) => Enumerable.Range(0, length).Select(index => unchecked((byte)(seed + index))).ToArray();

    internal static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    internal static async Task ShouldBeRefusedAsync(HttpResponseMessage response, HttpStatusCode status, string result)
    {
        response.StatusCode.ShouldBe(status);
        var body = await ReadJsonAsync(response);
        body.GetProperty(ResultProperty).GetString().ShouldBe(result);
        body.EnumerateObject().Count().ShouldBe(1);
    }
}
