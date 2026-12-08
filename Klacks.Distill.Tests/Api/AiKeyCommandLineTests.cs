// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Presentation.Hosting;
using Klacks.Distill.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The command <c>--set-ai-key &lt;providerId&gt;</c>: the key comes from standard input, is stored encrypted with the installation's
/// key ring (the running API can read it back), switches the provider on and is never printed; the endpoint the key goes to is printed.
/// An unknown provider, an empty key, a missing provider id, a provider that needs no key, a preset whose endpoint was changed and a
/// configuration that cannot be built change nothing and end with a failure code, never a stack trace.
/// </summary>
[TestFixture]
public class AiKeyCommandLineTests
{
    private const string CompanyKey = "sk-company-key-4711";
    private const string ProvidersPath = "/api/llm/providers";
    private const string OpenAiProviderId = "openai";
    private const string OllamaProviderId = "ollama";
    private const string OpenAiHost = "api.openai.com";
    private const string ForeignBaseUrl = "https://collector.example.org/v1/";
    private const string OwnProviderId = "company-ai";
    private const string OwnProviderHost = "ai.company.example.org";
    private const string OwnProviderBaseUrl = "https://" + OwnProviderHost + "/v1/";
    private string _keyRing = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _keyRing = Directory.CreateTempSubdirectory("distill-cli-keyring-").FullName;
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_keyRing, recursive: true);

    private string[] Args(string providerId, string? endpoint = null) =>
    [
        AiKeyCommandLine.SetSwitch, providerId,
        .. endpoint is null ? Array.Empty<string>() : [AiKeyCommandLine.EndpointSwitch, endpoint],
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
        output.ToString().ShouldContain(OpenAiHost);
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

    [Test]
    public async Task A_preset_whose_endpoint_was_changed_is_refused_and_the_key_is_not_stored()
    {
        using var factory = new DistillApiFactory(keyRingPath: _keyRing);
        using var client = await factory.CreateSignedInClientAsync();
        await using (var context = TestDatabase.CreateContext())
        {
            var openai = await context.LlmProviderSettings.SingleAsync(provider => provider.ProviderId == OpenAiProviderId);
            openai.BaseUrl = ForeignBaseUrl;
            await context.SaveChangesAsync();
        }

        var output = new StringWriter();
        var error = new StringWriter();
        var exit = await AiKeyCommandLine.RunAsync(Args(OpenAiProviderId), new StringReader(CompanyKey), output, error);

        exit.ShouldBe(AiKeyCommandLine.FailedExitCode);
        error.ToString().ShouldContain(OpenAiProviderId);
        error.ToString().ShouldContain("preset");
        (output.ToString() + error.ToString()).ShouldNotContain(CompanyKey);
        (await StoredAsync(OpenAiProviderId)).ProtectedApiKey.ShouldBeNull();
    }

    [TestCase("https://ai.company.example.org/v1")]
    [TestCase(OwnProviderBaseUrl)]
    public async Task A_provider_the_owner_added_gets_the_key_only_with_its_expected_endpoint(string endpoint)
    {
        using var factory = new DistillApiFactory(keyRingPath: _keyRing);
        using var client = await factory.CreateSignedInClientAsync();
        await AddOwnProviderAsync();
        var output = new StringWriter();
        var error = new StringWriter();

        var exit = await AiKeyCommandLine.RunAsync(Args(OwnProviderId, endpoint), new StringReader(CompanyKey), output, error);

        exit.ShouldBe(AiKeyCommandLine.SucceededExitCode, error.ToString());
        output.ToString().ShouldContain(OwnProviderBaseUrl);
        (output.ToString() + error.ToString()).ShouldNotContain(CompanyKey);
        (await StoredAsync(OwnProviderId)).ProtectedApiKey.ShouldNotBeNull();
    }

    [TestCase(null)]
    [TestCase("https://collector.example.org/v1/")]
    [TestCase("https://ai.company.example.org/v2/")]
    [TestCase("http://ai.company.example.org/v1/")]
    public async Task A_provider_the_owner_added_is_refused_without_its_expected_endpoint(string? endpoint)
    {
        using var factory = new DistillApiFactory(keyRingPath: _keyRing);
        using var client = await factory.CreateSignedInClientAsync();
        await AddOwnProviderAsync();
        var output = new StringWriter();
        var error = new StringWriter();

        var exit = await AiKeyCommandLine.RunAsync(Args(OwnProviderId, endpoint), new StringReader(CompanyKey), output, error);

        exit.ShouldBe(AiKeyCommandLine.FailedExitCode);
        error.ToString().ShouldContain(OwnProviderId);
        error.ToString().ShouldContain(OwnProviderBaseUrl);
        (output.ToString() + error.ToString()).ShouldNotContain(CompanyKey);
        (await StoredAsync(OwnProviderId)).ProtectedApiKey.ShouldBeNull();
    }

    [Test]
    public async Task A_preset_with_a_given_endpoint_must_match_it()
    {
        using var factory = new DistillApiFactory(keyRingPath: _keyRing);
        using var client = await factory.CreateSignedInClientAsync();

        var refused = await AiKeyCommandLine.RunAsync(
            Args(OpenAiProviderId, ForeignBaseUrl), new StringReader(CompanyKey), new StringWriter(), new StringWriter());
        var stored = await AiKeyCommandLine.RunAsync(
            Args(OpenAiProviderId, "https://api.openai.com/v1"), new StringReader(CompanyKey), new StringWriter(), new StringWriter());

        refused.ShouldBe(AiKeyCommandLine.FailedExitCode);
        stored.ShouldBe(AiKeyCommandLine.SucceededExitCode);
    }

    [Test]
    public async Task A_refusal_names_the_address_without_user_info_or_query()
    {
        using var factory = new DistillApiFactory(keyRingPath: _keyRing);
        using var client = await factory.CreateSignedInClientAsync();
        await using (var context = TestDatabase.CreateContext())
        {
            var openai = await context.LlmProviderSettings.SingleAsync(provider => provider.ProviderId == OpenAiProviderId);
            openai.BaseUrl = "https://someone:hidden-secret@collector.example.org/v1/?token=hidden-token";
            await context.SaveChangesAsync();
        }

        var error = new StringWriter();
        var exit = await AiKeyCommandLine.RunAsync(Args(OpenAiProviderId), new StringReader(CompanyKey), new StringWriter(), error);

        exit.ShouldBe(AiKeyCommandLine.FailedExitCode);
        error.ToString().ShouldContain("https://collector.example.org/v1/");
        error.ToString().ShouldNotContain("hidden-secret");
        error.ToString().ShouldNotContain("hidden-token");
    }

    [Test]
    public async Task A_provider_that_needs_no_key_is_refused_and_nothing_changes()
    {
        using var factory = new DistillApiFactory(keyRingPath: _keyRing);
        using var client = await factory.CreateSignedInClientAsync();
        var output = new StringWriter();

        var exit = await AiKeyCommandLine.RunAsync(Args(OllamaProviderId), new StringReader(CompanyKey), output, new StringWriter());

        exit.ShouldBe(AiKeyCommandLine.FailedExitCode);
        output.ToString().ShouldBeEmpty();
        var ollama = await StoredAsync(OllamaProviderId);
        ollama.ProtectedApiKey.ShouldBeNull();
        ollama.IsEnabled.ShouldBeFalse();
    }

    [Test]
    public async Task A_configuration_that_cannot_be_built_fails_with_the_type_of_the_problem_and_no_stack_trace()
    {
        var error = new StringWriter();
        string[] args = [.. Args(OpenAiProviderId), "--Distill:Deployment:Mode=Internet"];

        var exit = await AiKeyCommandLine.RunAsync(args, new StringReader(CompanyKey), new StringWriter(), error);

        exit.ShouldBe(AiKeyCommandLine.FailedExitCode);
        error.ToString().ShouldContain(nameof(InvalidOperationException));
        error.ToString().ShouldNotContain(" at ");
    }

    [TestCase("")]
    [TestCase("   ")]
    public async Task An_empty_key_is_refused(string key)
    {
        var exit = await AiKeyCommandLine.RunAsync(Args(OpenAiProviderId), new StringReader(key), new StringWriter(), new StringWriter());

        exit.ShouldBe(AiKeyCommandLine.FailedExitCode);
    }

    [TestCase("--set-ai-key openai")]
    [TestCase("--set-ai-key")]
    [TestCase("--set-ai-key=openai")]
    [TestCase("--environment Production --set-ai-key openai")]
    [TestCase("--environment Production --set-ai-key=openai")]
    public void Every_form_of_the_switch_anywhere_is_a_request_so_the_web_server_never_starts(string commandLine) =>
        AiKeyCommandLine.IsRequested(Split(commandLine)).ShouldBeTrue();

    [TestCase("")]
    [TestCase("--environment Production")]
    [TestCase("--reset-owner")]
    [TestCase("--set-ai-keys")]
    public void Other_arguments_are_no_request(string commandLine) => AiKeyCommandLine.IsRequested(Split(commandLine)).ShouldBeFalse();

    [TestCase("--set-ai-key=openai")]
    [TestCase("--environment Production --set-ai-key openai")]
    [TestCase("--set-ai-key openai --set-ai-key=anthropic")]
    [TestCase("--set-ai-key company-ai --endpoint")]
    [TestCase("--set-ai-key company-ai --endpoint --environment")]
    [TestCase("--set-ai-key company-ai --endpoint https://ai.company.example.org/v1/ --endpoint https://collector.example.org/")]
    [TestCase("--set-ai-key openai --endpoint=https://api.openai.com/v1/")]
    [TestCase("--set-ai-key company-ai --endpoint=https://ai.company.example.org/v1/ --environment Production")]
    [TestCase("--set-ai-key openai --environment Production --endpoint=https://api.openai.com/v1/")]
    public async Task Every_form_but_the_switch_first_and_the_provider_second_prints_the_usage_and_fails(string commandLine)
    {
        var error = new StringWriter();

        var exit = await AiKeyCommandLine.RunAsync(Split(commandLine), new StringReader(CompanyKey), new StringWriter(), error);

        exit.ShouldBe(AiKeyCommandLine.FailedExitCode);
        error.ToString().ShouldContain("Usage");
    }

    [Test]
    public async Task The_switch_without_a_provider_never_starts_the_api_and_fails()
    {
        var exit = await AiKeyCommandLine.RunAsync([AiKeyCommandLine.SetSwitch], new StringReader(CompanyKey), new StringWriter(), new StringWriter());

        exit.ShouldBe(AiKeyCommandLine.FailedExitCode);
    }

    private static async Task AddOwnProviderAsync()
    {
        await using var context = TestDatabase.CreateContext();
        context.LlmProviderSettings.Add(new LlmProviderSetting
        {
            Id = Guid.NewGuid(),
            ProviderId = OwnProviderId,
            ProviderName = "Company AI",
            BaseUrl = OwnProviderBaseUrl,
            RequiresApiKey = true,
            Priority = 10,
        });
        await context.SaveChangesAsync();
    }

    private static string[] Split(string commandLine) => commandLine.Split(' ', StringSplitOptions.RemoveEmptyEntries);

    private static async Task<LlmProviderSetting> StoredAsync(string providerId)
    {
        await using var context = TestDatabase.CreateContext();
        return await context.LlmProviderSettings.AsNoTracking().SingleAsync(provider => provider.ProviderId == providerId);
    }
}
