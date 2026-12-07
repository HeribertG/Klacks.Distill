// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Security;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public class UpdateLlmProviderCommandHandlerTests
{
    private const string ApiKey = "llm-test-key";
    private const string NewApiKey = "llm-new-key";
    private const string StoredBaseUrl = "https://api.deepseek.com/v1/";
    private const string HomeNetworkUrl = "http://192.168.1.20:11434/v1/";
    private const char WidestSecretCharacter = '€';

    private static readonly SignInDevice Device = new(DevicePlatform.Windows, DeviceBrowser.Edge, "203.0.113.7");

    private ILlmSettingsRepository _repository = null!;
    private DataProtectionSecretProtector _protector = null!;
    private LlmProviderSetting _provider = null!;
    private UpdateLlmProviderCommandHandler _handler = null!;
    private InMemorySignInEventRepository _events = null!;

    [SetUp]
    public void SetUp()
    {
        _repository = Substitute.For<ILlmSettingsRepository>();
        _protector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());
        _provider = new LlmProviderSetting
        {
            Id = Guid.NewGuid(), ProviderId = LlmProviderIds.DeepSeek, ProviderName = "DeepSeek",
            BaseUrl = StoredBaseUrl, RequiresApiKey = true,
        };
        _repository.FindProviderAsync(LlmProviderIds.DeepSeek, Arg.Any<CancellationToken>()).Returns(_provider);
        _events = new InMemorySignInEventRepository();
        _handler = new UpdateLlmProviderCommandHandler(
            _repository, _protector, new SignInEventRecorder(_events, TimeProvider.System, NullLogger<SignInEventRecorder>.Instance));
    }

    [Test]
    public async Task Only_an_endpoint_on_another_host_is_logged_for_a_security_alert()
    {
        await _handler.Handle(
            new UpdateLlmProviderCommand(LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { BaseUrl = StoredBaseUrl, IsEnabled = true }, Device, null),
            CancellationToken.None);
        _events.Rows.ShouldBeEmpty();

        var updated = await _handler.Handle(
            new UpdateLlmProviderCommand(
                LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { BaseUrl = "https://llm.example.net/v1/", ApiKey = NewApiKey, IsEnabled = true }, Device, null),
            CancellationToken.None);

        updated.ShouldBe(UpdateLlmProviderResult.Updated);
        var row = _events.Rows.ShouldHaveSingleItem();
        (row.Kind, row.Outcome).ShouldBe((SignInEventKind.LlmProviderEndpointChanged, SignInEventOutcome.Succeeded));
    }

    [Test]
    public async Task The_key_is_stored_encrypted_and_round_trips()
    {
        var updated = await _handler.Handle(
            new UpdateLlmProviderCommand(LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { ApiKey = ApiKey, IsEnabled = true }, Device, null),
            CancellationToken.None);

        updated.ShouldBe(UpdateLlmProviderResult.Updated);
        _provider.IsEnabled.ShouldBeTrue();
        _provider.ProtectedApiKey.ShouldNotBeNull();
        _provider.ProtectedApiKey.ShouldNotContain(ApiKey);
        _protector.Unprotect(_provider.ProtectedApiKey).ShouldBe(ApiKey);
        await _repository.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task A_key_sent_for_a_provider_that_needs_none_is_not_stored()
    {
        _provider.RequiresApiKey = false;

        var updated = await _handler.Handle(
            new UpdateLlmProviderCommand(LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { ApiKey = ApiKey, IsEnabled = true }, Device, null),
            CancellationToken.None);

        updated.ShouldBe(UpdateLlmProviderResult.Updated);
        _provider.ProtectedApiKey.ShouldBeNull();
        _provider.RequiresApiKey.ShouldBeFalse();
    }

    [Test]
    public async Task Without_a_new_key_the_stored_key_and_endpoint_stay()
    {
        _provider.ProtectedApiKey = _protector.Protect(ApiKey);

        await _handler.Handle(
            new UpdateLlmProviderCommand(LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { IsEnabled = false }, Device, null),
            CancellationToken.None);

        _protector.Unprotect(_provider.ProtectedApiKey!).ShouldBe(ApiKey);
        _provider.BaseUrl.ShouldBe(StoredBaseUrl);
        _provider.IsEnabled.ShouldBeFalse();
    }

    [Test]
    public async Task Clearing_removes_the_key()
    {
        _provider.ProtectedApiKey = _protector.Protect(ApiKey);

        await _handler.Handle(
            new UpdateLlmProviderCommand(LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { ClearApiKey = true, IsEnabled = true }, Device, null),
            CancellationToken.None);

        _provider.ProtectedApiKey.ShouldBeNull();
    }

    [Test]
    public async Task An_unknown_provider_is_reported_and_nothing_is_saved()
    {
        var updated = await _handler.Handle(
            new UpdateLlmProviderCommand("nonexistent", new LlmProviderUpdateInput { ApiKey = ApiKey, IsEnabled = true }, Device, null),
            CancellationToken.None);

        updated.ShouldBe(UpdateLlmProviderResult.UnknownProvider);
        await _repository.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [TestCase("ftp://llm.example.org/v1/")]
    [TestCase("http://llm.example.org/v1/")]
    [TestCase("https://user:pass@llm.example.org/v1/")]
    [TestCase("/relative/v1/")]
    public async Task A_base_url_the_rule_refuses_is_reported_and_nothing_changes_or_is_saved(string baseUrl)
    {
        _provider.ProtectedApiKey = _protector.Protect(ApiKey);

        var result = await _handler.Handle(
            new UpdateLlmProviderCommand(
                LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { BaseUrl = baseUrl, ApiKey = NewApiKey, IsEnabled = true }, Device, null),
            CancellationToken.None);

        result.ShouldBe(UpdateLlmProviderResult.InvalidBaseUrl);
        _provider.BaseUrl.ShouldBe(StoredBaseUrl);
        _protector.Unprotect(_provider.ProtectedApiKey!).ShouldBe(ApiKey);
        _provider.IsEnabled.ShouldBeFalse();
        await _repository.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task A_stored_url_the_rule_refuses_is_reported_when_the_request_does_not_replace_it()
    {
        _provider.BaseUrl = "http://llm.example.org/v1/";

        var result = await _handler.Handle(
            new UpdateLlmProviderCommand(LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { ApiKey = ApiKey, IsEnabled = true }, Device, null),
            CancellationToken.None);

        result.ShouldBe(UpdateLlmProviderResult.InvalidBaseUrl);
        _provider.ProtectedApiKey.ShouldBeNull();
        await _repository.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task A_stored_bad_url_is_repaired_by_a_request_that_brings_a_valid_one()
    {
        _provider.BaseUrl = "ftp://llm.example.org/v1/";

        var result = await _handler.Handle(
            new UpdateLlmProviderCommand(
                LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { BaseUrl = "  https://llm.example.org/v1/  ", IsEnabled = true }, Device, null),
            CancellationToken.None);

        result.ShouldBe(UpdateLlmProviderResult.Updated);
        _provider.BaseUrl.ShouldBe("https://llm.example.org/v1/");
    }

    [Test]
    public async Task A_key_free_provider_may_use_plain_http_to_another_machine_while_it_has_no_key()
    {
        _provider.RequiresApiKey = false;

        var result = await _handler.Handle(
            new UpdateLlmProviderCommand(
                LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { BaseUrl = HomeNetworkUrl, IsEnabled = true }, Device, null),
            CancellationToken.None);

        result.ShouldBe(UpdateLlmProviderResult.Updated);
        _provider.BaseUrl.ShouldBe(HomeNetworkUrl);
    }

    [Test]
    public async Task A_key_sent_with_plain_http_to_another_machine_for_a_key_free_provider_is_dropped_and_never_stored()
    {
        _provider.RequiresApiKey = false;

        var result = await _handler.Handle(
            new UpdateLlmProviderCommand(
                LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { BaseUrl = HomeNetworkUrl, ApiKey = ApiKey, IsEnabled = true }, Device, null),
            CancellationToken.None);

        result.ShouldBe(UpdateLlmProviderResult.Updated);
        _provider.BaseUrl.ShouldBe(HomeNetworkUrl);
        _provider.ProtectedApiKey.ShouldBeNull();
    }

    [Test]
    public async Task A_stored_key_of_a_key_free_provider_is_deleted_by_any_change_so_plain_http_stays_valid()
    {
        _provider.RequiresApiKey = false;
        _provider.BaseUrl = HomeNetworkUrl;
        _provider.ProtectedApiKey = _protector.Protect(ApiKey);

        var changed = await _handler.Handle(
            new UpdateLlmProviderCommand(LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { IsEnabled = true }, Device, null),
            CancellationToken.None);

        changed.ShouldBe(UpdateLlmProviderResult.Updated);
        _provider.ProtectedApiKey.ShouldBeNull();
        _provider.BaseUrl.ShouldBe(HomeNetworkUrl);
    }

    [Test]
    public async Task A_stored_key_is_cleared_when_the_endpoint_moves_to_plain_http_on_another_machine()
    {
        _provider.RequiresApiKey = false;
        _provider.ProtectedApiKey = _protector.Protect(ApiKey);

        var result = await _handler.Handle(
            new UpdateLlmProviderCommand(
                LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { BaseUrl = HomeNetworkUrl, IsEnabled = true }, Device, null),
            CancellationToken.None);

        result.ShouldBe(UpdateLlmProviderResult.Updated);
        _provider.BaseUrl.ShouldBe(HomeNetworkUrl);
        _provider.ProtectedApiKey.ShouldBeNull();
    }

    [TestCase("https://llm.example.org/v1/")]
    [TestCase("http://localhost:11434/v1/")]
    [TestCase("https://api.deepseek.com:8443/v1/")]
    public async Task Moving_to_another_host_scheme_or_port_clears_the_stored_key_unless_a_key_comes_with_it(string baseUrl)
    {
        _provider.ProtectedApiKey = _protector.Protect(ApiKey);

        var cleared = await _handler.Handle(
            new UpdateLlmProviderCommand(LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { BaseUrl = baseUrl, IsEnabled = true }, Device, null),
            CancellationToken.None);

        cleared.ShouldBe(UpdateLlmProviderResult.Updated);
        _provider.BaseUrl.ShouldBe(baseUrl);
        _provider.ProtectedApiKey.ShouldBeNull();
    }

    [Test]
    public async Task Changing_only_the_scheme_of_the_same_host_clears_the_stored_key()
    {
        _provider.BaseUrl = "http://localhost:11434/v1/";
        _provider.ProtectedApiKey = _protector.Protect(ApiKey);

        await _handler.Handle(
            new UpdateLlmProviderCommand(
                LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { BaseUrl = "https://localhost:11434/v1/", IsEnabled = true }, Device, null),
            CancellationToken.None);

        _provider.ProtectedApiKey.ShouldBeNull();
    }

    [Test]
    public async Task A_key_in_the_same_request_replaces_the_cleared_key_when_the_host_changes()
    {
        _provider.ProtectedApiKey = _protector.Protect(ApiKey);

        var result = await _handler.Handle(
            new UpdateLlmProviderCommand(
                LlmProviderIds.DeepSeek,
                new LlmProviderUpdateInput { BaseUrl = "https://llm.example.org/v1/", ApiKey = NewApiKey, IsEnabled = true }, Device, null),
            CancellationToken.None);

        result.ShouldBe(UpdateLlmProviderResult.Updated);
        _protector.Unprotect(_provider.ProtectedApiKey!).ShouldBe(NewApiKey);
    }

    [TestCase("https://api.deepseek.com/v2/other")]
    [TestCase("HTTPS://API.DEEPSEEK.COM/v1/")]
    [TestCase("https://api.deepseek.com:443/v1/")]
    public async Task Changing_only_the_path_keeps_the_stored_key(string baseUrl)
    {
        _provider.ProtectedApiKey = _protector.Protect(ApiKey);

        await _handler.Handle(
            new UpdateLlmProviderCommand(LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { BaseUrl = baseUrl, IsEnabled = true }, Device, null),
            CancellationToken.None);

        _protector.Unprotect(_provider.ProtectedApiKey!).ShouldBe(ApiKey);
    }

    [Test]
    public async Task A_first_endpoint_for_a_provider_without_one_clears_the_stored_key()
    {
        _provider.BaseUrl = null;
        _provider.ProtectedApiKey = _protector.Protect(ApiKey);

        await _handler.Handle(
            new UpdateLlmProviderCommand(
                LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { BaseUrl = "https://llm.example.org/v1/", IsEnabled = true }, Device, null),
            CancellationToken.None);

        _provider.ProtectedApiKey.ShouldBeNull();
    }

    [Test]
    public async Task The_stored_key_is_kept_when_no_endpoint_is_sent()
    {
        _provider.ProtectedApiKey = _protector.Protect(ApiKey);

        await _handler.Handle(
            new UpdateLlmProviderCommand(LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { BaseUrl = "  ", IsEnabled = true }, Device, null),
            CancellationToken.None);

        _protector.Unprotect(_provider.ProtectedApiKey!).ShouldBe(ApiKey);
    }


    [Test]
    public async Task Plain_http_to_this_machine_is_accepted_with_a_key()
    {
        var result = await _handler.Handle(
            new UpdateLlmProviderCommand(
                LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { BaseUrl = "http://localhost:11434/v1/", ApiKey = ApiKey, IsEnabled = true }, Device, null),
            CancellationToken.None);

        result.ShouldBe(UpdateLlmProviderResult.Updated);
        _provider.BaseUrl.ShouldBe("http://localhost:11434/v1/");
    }

    [Test]
    public async Task Name_key_requirement_version_and_priority_are_stored_when_sent()
    {
        var result = await _handler.Handle(
            new UpdateLlmProviderCommand(
                LlmProviderIds.DeepSeek,
                new LlmProviderUpdateInput
                {
                    ProviderName = " Deep‮Seek\u0007 ", RequiresApiKey = false, ApiVersion = "v2", Priority = 3, IsEnabled = true,
                }, Device, null),
            CancellationToken.None);

        result.ShouldBe(UpdateLlmProviderResult.Updated);
        (_provider.ProviderName, _provider.RequiresApiKey, _provider.ApiVersion, _provider.Priority)
            .ShouldBe(("DeepSeek", false, "v2", 3));
    }

    [Test]
    public async Task Name_key_requirement_version_and_priority_stay_when_not_sent()
    {
        _provider.ApiVersion = "v1";
        _provider.Priority = 9;

        await _handler.Handle(
            new UpdateLlmProviderCommand(LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { IsEnabled = true }, Device, null),
            CancellationToken.None);

        (_provider.ProviderName, _provider.RequiresApiKey, _provider.ApiVersion, _provider.Priority)
            .ShouldBe(("DeepSeek", true, "v1", 9));
    }

    [Test]
    public async Task Setting_the_key_requirement_to_false_deletes_the_stored_key_and_stores_no_new_one()
    {
        _provider.ProtectedApiKey = _protector.Protect(ApiKey);

        var cleared = await _handler.Handle(
            new UpdateLlmProviderCommand(LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { RequiresApiKey = false, IsEnabled = true }, Device, null),
            CancellationToken.None);
        var notStored = await _handler.Handle(
            new UpdateLlmProviderCommand(
                LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { RequiresApiKey = false, ApiKey = NewApiKey, IsEnabled = true }, Device, null),
            CancellationToken.None);

        (cleared, notStored).ShouldBe((UpdateLlmProviderResult.Updated, UpdateLlmProviderResult.Updated));
        _provider.ProtectedApiKey.ShouldBeNull();
    }

    [Test]
    public async Task Turning_the_key_requirement_off_allows_plain_http_in_the_home_network_because_the_key_goes()
    {
        _provider.ProtectedApiKey = _protector.Protect(ApiKey);

        var result = await _handler.Handle(
            new UpdateLlmProviderCommand(
                LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { RequiresApiKey = false, BaseUrl = HomeNetworkUrl, IsEnabled = true }, Device, null),
            CancellationToken.None);

        result.ShouldBe(UpdateLlmProviderResult.Updated);
        (_provider.BaseUrl, _provider.ProtectedApiKey).ShouldBe((HomeNetworkUrl, (string?)null));
    }

    [TestCase("https://llm.example.org/v1/?key=abc")]
    [TestCase("https://llm.example.org/v1/#part")]
    public async Task A_sent_endpoint_with_a_query_or_fragment_is_refused(string baseUrl)
    {
        var result = await _handler.Handle(
            new UpdateLlmProviderCommand(LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { BaseUrl = baseUrl, IsEnabled = true }, Device, null),
            CancellationToken.None);

        result.ShouldBe(UpdateLlmProviderResult.InvalidBaseUrl);
        _provider.BaseUrl.ShouldBe(StoredBaseUrl);
    }

    [Test]
    public async Task A_sent_endpoint_is_stored_with_a_trailing_slash()
    {
        await _handler.Handle(
            new UpdateLlmProviderCommand(
                LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { BaseUrl = "https://api.deepseek.com/v2", IsEnabled = true }, Device, null),
            CancellationToken.None);

        _provider.BaseUrl.ShouldBe("https://api.deepseek.com/v2/");
    }

    [Test]
    public async Task An_empty_api_version_clears_the_stored_one()
    {
        _provider.ApiVersion = "v1";

        await _handler.Handle(
            new UpdateLlmProviderCommand(LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { ApiVersion = string.Empty, IsEnabled = true }, Device, null),
            CancellationToken.None);

        _provider.ApiVersion.ShouldBeNull();
    }

    [Test]
    public async Task A_name_that_is_empty_after_cleaning_is_refused_and_nothing_is_saved()
    {
        var result = await _handler.Handle(
            new UpdateLlmProviderCommand(
                LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { ProviderName = "‮​", Priority = 3, IsEnabled = true }, Device, null),
            CancellationToken.None);

        result.ShouldBe(UpdateLlmProviderResult.InvalidProviderName);
        (_provider.ProviderName, _provider.Priority).ShouldBe(("DeepSeek", 0));
        await _repository.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Requiring_a_key_on_plain_http_to_another_machine_is_refused_by_the_endpoint_rule()
    {
        _provider.RequiresApiKey = false;
        _provider.BaseUrl = HomeNetworkUrl;

        var result = await _handler.Handle(
            new UpdateLlmProviderCommand(
                LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { RequiresApiKey = true, IsEnabled = true }, Device, null),
            CancellationToken.None);

        result.ShouldBe(UpdateLlmProviderResult.InvalidBaseUrl);
        _provider.RequiresApiKey.ShouldBeFalse();
    }

    [Test]
    public async Task Saving_a_new_key_switches_the_provider_on_also_when_it_was_switched_off_by_hand()
    {
        _provider.ProtectedApiKey = _protector.Protect(ApiKey);
        _provider.IsEnabled = false;

        var result = await _handler.Handle(
            new UpdateLlmProviderCommand(LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { ApiKey = NewApiKey, IsEnabled = false }, Device, null),
            CancellationToken.None);

        result.ShouldBe(UpdateLlmProviderResult.Updated);
        _provider.IsEnabled.ShouldBeTrue();
        _protector.Unprotect(_provider.ProtectedApiKey!).ShouldBe(NewApiKey);
    }

    [Test]
    public async Task Saving_without_a_new_key_keeps_a_provider_switched_off()
    {
        _provider.ProtectedApiKey = _protector.Protect(ApiKey);
        _provider.IsEnabled = false;

        await _handler.Handle(
            new UpdateLlmProviderCommand(
                LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { ProviderName = "DeepSeek EU", ApiKey = "   ", IsEnabled = false }, Device, null),
            CancellationToken.None);

        _provider.IsEnabled.ShouldBeFalse();
    }

    [Test]
    public async Task A_key_that_is_not_stored_does_not_switch_the_provider_on()
    {
        await _handler.Handle(
            new UpdateLlmProviderCommand(
                LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { ApiKey = NewApiKey, ClearApiKey = true, IsEnabled = false }, Device, null),
            CancellationToken.None);
        _provider.IsEnabled.ShouldBeFalse();

        await _handler.Handle(
            new UpdateLlmProviderCommand(
                LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { ApiKey = NewApiKey, RequiresApiKey = false, IsEnabled = false }, Device, null),
            CancellationToken.None);
        _provider.IsEnabled.ShouldBeFalse();
    }

    [Test]
    public void The_longest_accepted_secret_still_fits_the_column_once_encrypted()
    {
        var longest = new string(WidestSecretCharacter, FieldLimits.SecretInputLength);

        _protector.Protect(longest).Length.ShouldBeLessThanOrEqualTo(FieldLimits.SecretLength);
    }
}
