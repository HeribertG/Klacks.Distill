// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Security;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public class CreateLlmProviderCommandHandlerTests
{
    private const string ApiKey = "llm-create-key-3c9a";
    private const string ProviderId = "groq";
    private const string BaseUrl = "https://api.groq.com/openai/v1";

    private static readonly SignInDevice Device = new(DevicePlatform.Windows, DeviceBrowser.Edge, "203.0.113.7");

    private ILlmSettingsRepository _repository = null!;
    private DataProtectionSecretProtector _protector = null!;
    private CreateLlmProviderCommandHandler _handler = null!;
    private LlmProviderSetting? _added;
    private InMemorySignInEventRepository _events = null!;

    [SetUp]
    public void SetUp()
    {
        _repository = Substitute.For<ILlmSettingsRepository>();
        _repository.TryAddProviderAsync(Arg.Do<LlmProviderSetting>(provider => _added = provider), Arg.Any<CancellationToken>())
            .Returns(true);
        _protector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());
        _events = new InMemorySignInEventRepository();
        _handler = new CreateLlmProviderCommandHandler(
            _repository, _protector, new SignInEventRecorder(_events, TimeProvider.System, NullLogger<SignInEventRecorder>.Instance));
        _added = null;
    }

    [Test]
    public async Task A_new_provider_is_stored_with_its_encrypted_key_and_a_normalised_endpoint()
    {
        var result = await _handler.Handle(new CreateLlmProviderCommand(NewInput(), Device, null), CancellationToken.None);

        result.ShouldBe(CreateLlmProviderResult.Created);
        var added = _added.ShouldNotBeNull();
        (added.ProviderId, added.ProviderName, added.BaseUrl, added.ApiVersion, added.RequiresApiKey, added.IsEnabled, added.Priority)
            .ShouldBe((ProviderId, "Groq", BaseUrl + "/", "v1", true, true, 7));
        added.ProtectedApiKey.ShouldNotBeNull().ShouldNotContain(ApiKey);
        _protector.Unprotect(added.ProtectedApiKey).ShouldBe(ApiKey);
    }

    [Test]
    public async Task A_blank_key_stores_no_key()
    {
        var input = NewInput();
        input.ApiKey = "   ";

        await _handler.Handle(new CreateLlmProviderCommand(input, Device, null), CancellationToken.None);

        _added.ShouldNotBeNull().ProtectedApiKey.ShouldBeNull();
    }

    [Test]
    public async Task An_empty_api_version_stores_none()
    {
        var input = NewInput();
        input.ApiVersion = string.Empty;

        await _handler.Handle(new CreateLlmProviderCommand(input, Device, null), CancellationToken.None);

        _added.ShouldNotBeNull().ApiVersion.ShouldBeNull();
    }

    [Test]
    public async Task The_name_is_cleaned_of_control_and_format_characters()
    {
        var input = NewInput();
        input.ProviderName = " Gr‮o\u0007q ";

        await _handler.Handle(new CreateLlmProviderCommand(input, Device, null), CancellationToken.None);

        _added.ShouldNotBeNull().ProviderName.ShouldBe("Groq");
    }

    [Test]
    public async Task A_name_that_is_empty_after_cleaning_is_refused_and_nothing_is_stored()
    {
        var input = NewInput();
        input.ProviderName = "‮​";

        var result = await _handler.Handle(new CreateLlmProviderCommand(input, Device, null), CancellationToken.None);

        result.ShouldBe(CreateLlmProviderResult.InvalidProviderName);
        await _repository.DidNotReceive().TryAddProviderAsync(Arg.Any<LlmProviderSetting>(), Arg.Any<CancellationToken>());
    }

    [TestCase("http://llm.example.org/v1/")]
    [TestCase("https://llm.example.org/v1/#x")]
    public async Task An_endpoint_the_rule_refuses_is_reported_and_nothing_is_stored(string baseUrl)
    {
        var input = NewInput();
        input.BaseUrl = baseUrl;

        var result = await _handler.Handle(new CreateLlmProviderCommand(input, Device, null), CancellationToken.None);

        result.ShouldBe(CreateLlmProviderResult.InvalidBaseUrl);
        await _repository.DidNotReceive().TryAddProviderAsync(Arg.Any<LlmProviderSetting>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task A_provider_that_needs_no_key_stores_no_key_and_may_use_plain_http_in_the_home_network()
    {
        var input = NewInput();
        input.RequiresApiKey = false;
        input.BaseUrl = "http://192.168.1.20:11434/v1";

        var result = await _handler.Handle(new CreateLlmProviderCommand(input, Device, null), CancellationToken.None);

        result.ShouldBe(CreateLlmProviderResult.Created);
        var added = _added.ShouldNotBeNull();
        added.ProtectedApiKey.ShouldBeNull();
        added.BaseUrl.ShouldBe("http://192.168.1.20:11434/v1/");
    }

    [Test]
    public async Task A_provider_without_an_endpoint_is_stored_without_one()
    {
        var input = NewInput();
        input.BaseUrl = null;

        var result = await _handler.Handle(new CreateLlmProviderCommand(input, Device, null), CancellationToken.None);

        result.ShouldBe(CreateLlmProviderResult.Created);
        _added.ShouldNotBeNull().BaseUrl.ShouldBeNull();
    }

    [Test]
    public async Task An_id_the_repository_refuses_as_taken_is_reported_as_a_duplicate()
    {
        _repository.TryAddProviderAsync(Arg.Any<LlmProviderSetting>(), Arg.Any<CancellationToken>()).Returns(false);

        var result = await _handler.Handle(new CreateLlmProviderCommand(NewInput(), Device, null), CancellationToken.None);

        result.ShouldBe(CreateLlmProviderResult.DuplicateProviderId);
        _events.Rows.ShouldBeEmpty();
    }

    [Test]
    public async Task A_provider_with_an_endpoint_of_its_own_is_logged_for_a_security_alert_and_one_without_is_not()
    {
        await _handler.Handle(new CreateLlmProviderCommand(NewInput(), Device, null), CancellationToken.None);
        var known = NewInput();
        known.BaseUrl = null;
        await _handler.Handle(new CreateLlmProviderCommand(known, Device, null), CancellationToken.None);

        var row = _events.Rows.ShouldHaveSingleItem();
        (row.Kind, row.Outcome, row.Ip).ShouldBe((SignInEventKind.LlmProviderEndpointChanged, SignInEventOutcome.Succeeded, Device.Ip));
    }

    [Test]
    public async Task A_new_provider_with_a_key_is_switched_on_and_one_without_a_key_keeps_the_switch_as_sent()
    {
        var withKey = NewInput();
        withKey.IsEnabled = false;
        await _handler.Handle(new CreateLlmProviderCommand(withKey, Device, null), CancellationToken.None);
        _added.ShouldNotBeNull().IsEnabled.ShouldBeTrue();

        var withoutKey = NewInput();
        withoutKey.ApiKey = null;
        withoutKey.IsEnabled = false;
        await _handler.Handle(new CreateLlmProviderCommand(withoutKey, Device, null), CancellationToken.None);
        _added.ShouldNotBeNull().IsEnabled.ShouldBeFalse();
    }

    private static LlmProviderCreateInput NewInput() => new()
    {
        ProviderId = ProviderId,
        ProviderName = "Groq",
        ApiKey = $"  {ApiKey}  ",
        RequiresApiKey = true,
        BaseUrl = BaseUrl,
        ApiVersion = "v1",
        IsEnabled = true,
        Priority = 7,
    };
}
