// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Presentation.Hosting;
using Klacks.Distill.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The command <c>--set-ai-key &lt;providerId&gt;</c>: the key comes from standard input, is stored encrypted with the installation's
/// key ring (the running API can read it back), switches the provider on and is never printed; an unknown provider, an empty key and a
/// missing provider id change nothing.
/// </summary>
[TestFixture]
public class AiKeyCommandLineTests
{
    private const string CompanyKey = "sk-company-key-4711";
    private const string ProvidersPath = "/api/llm/providers";
    private const string OpenAiProviderId = "openai";
    private string _keyRing = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _keyRing = Directory.CreateTempSubdirectory("distill-cli-keyring-").FullName;
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_keyRing, recursive: true);

    private string[] Args(string providerId) =>
    [
        AiKeyCommandLine.SetSwitch, providerId,
        TestDatabase.ConnectionArgument,
        $"--Security:KeyRingPath={_keyRing}",
    ];

    [Test]
    public async Task The_key_is_stored_the_provider_switched_on_and_the_key_is_never_printed()
    {
        using var factory = new DistillApiFactory(keyRingPath: _keyRing);
        using var client = await factory.CreateSignedInClientAsync();
        var output = new StringWriter();
        var error = new StringWriter();

        var exit = await AiKeyCommandLine.RunAsync(Args(OpenAiProviderId), new StringReader(CompanyKey + "\n"), output, error);

        exit.ShouldBe(AiKeyCommandLine.SucceededExitCode, error.ToString());
        (output.ToString() + error.ToString()).ShouldNotContain(CompanyKey);
        var openai = JsonDocument.Parse(await client.GetStringAsync(ProvidersPath)).RootElement.EnumerateArray()
            .Single(provider => provider.GetProperty("providerId").GetString() == OpenAiProviderId);
        openai.GetProperty("hasApiKey").GetBoolean().ShouldBeTrue();
        openai.GetProperty("isEnabled").GetBoolean().ShouldBeTrue();
        await using var context = TestDatabase.CreateContext();
        var stored = await context.LlmProviderSettings.SingleAsync(provider => provider.ProviderId == OpenAiProviderId);
        factory.Services.GetRequiredService<ISecretProtector>().Unprotect(stored.ProtectedApiKey!).ShouldBe(CompanyKey);
    }

    [Test]
    public async Task An_unknown_provider_changes_nothing()
    {
        using var factory = new DistillApiFactory(keyRingPath: _keyRing);
        using var client = await factory.CreateSignedInClientAsync();

        var exit = await AiKeyCommandLine.RunAsync(Args("nobody"), new StringReader(CompanyKey), new StringWriter(), new StringWriter());

        exit.ShouldBe(AiKeyCommandLine.UnknownProviderExitCode);
        JsonDocument.Parse(await client.GetStringAsync(ProvidersPath)).RootElement.EnumerateArray()
            .ShouldAllBe(provider => !provider.GetProperty("hasApiKey").GetBoolean());
    }

    [TestCase("")]
    [TestCase("   ")]
    public async Task An_empty_key_is_refused(string key)
    {
        var exit = await AiKeyCommandLine.RunAsync(Args(OpenAiProviderId), new StringReader(key), new StringWriter(), new StringWriter());

        exit.ShouldBe(AiKeyCommandLine.FailedExitCode);
    }

    [Test]
    public void Only_the_exact_switch_starts_the_command()
    {
        AiKeyCommandLine.IsRequested([AiKeyCommandLine.SetSwitch, OpenAiProviderId]).ShouldBeTrue();
        AiKeyCommandLine.IsRequested([AiKeyCommandLine.SetSwitch]).ShouldBeTrue();
        AiKeyCommandLine.IsRequested(["--set-ai-key=openai"]).ShouldBeFalse();
    }

    [Test]
    public async Task The_switch_without_a_provider_never_starts_the_api_and_fails()
    {
        var exit = await AiKeyCommandLine.RunAsync([AiKeyCommandLine.SetSwitch], new StringReader(CompanyKey), new StringWriter(), new StringWriter());

        exit.ShouldBe(AiKeyCommandLine.FailedExitCode);
    }
}
