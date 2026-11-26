// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Security;
using Microsoft.AspNetCore.DataProtection;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public class UpdateLlmProviderCommandHandlerTests
{
    private const string ApiKey = "llm-test-key";
    private const char WidestSecretCharacter = '€';

    private ILlmSettingsRepository _repository = null!;
    private DataProtectionSecretProtector _protector = null!;
    private LlmProviderSetting _provider = null!;
    private UpdateLlmProviderCommandHandler _handler = null!;

    [SetUp]
    public void SetUp()
    {
        _repository = Substitute.For<ILlmSettingsRepository>();
        _protector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());
        _provider = new LlmProviderSetting
        {
            Id = Guid.NewGuid(), ProviderId = LlmProviderIds.DeepSeek, ProviderName = "DeepSeek",
            BaseUrl = "https://api.deepseek.com/v1/", RequiresApiKey = true,
        };
        _repository.FindProviderAsync(LlmProviderIds.DeepSeek, Arg.Any<CancellationToken>()).Returns(_provider);
        _handler = new UpdateLlmProviderCommandHandler(_repository, _protector);
    }

    [Test]
    public async Task The_key_is_stored_encrypted_and_round_trips()
    {
        var updated = await _handler.Handle(
            new UpdateLlmProviderCommand(LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { ApiKey = ApiKey, IsEnabled = true }),
            CancellationToken.None);

        updated.ShouldBeTrue();
        _provider.IsEnabled.ShouldBeTrue();
        _provider.ProtectedApiKey.ShouldNotBeNull();
        _provider.ProtectedApiKey.ShouldNotContain(ApiKey);
        _protector.Unprotect(_provider.ProtectedApiKey).ShouldBe(ApiKey);
        await _repository.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Without_a_new_key_the_stored_key_and_endpoint_stay()
    {
        _provider.ProtectedApiKey = _protector.Protect(ApiKey);

        await _handler.Handle(
            new UpdateLlmProviderCommand(LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { IsEnabled = false }),
            CancellationToken.None);

        _protector.Unprotect(_provider.ProtectedApiKey!).ShouldBe(ApiKey);
        _provider.BaseUrl.ShouldBe("https://api.deepseek.com/v1/");
        _provider.IsEnabled.ShouldBeFalse();
    }

    [Test]
    public async Task Clearing_removes_the_key()
    {
        _provider.ProtectedApiKey = _protector.Protect(ApiKey);

        await _handler.Handle(
            new UpdateLlmProviderCommand(LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { ClearApiKey = true, IsEnabled = true }),
            CancellationToken.None);

        _provider.ProtectedApiKey.ShouldBeNull();
    }

    [Test]
    public async Task An_unknown_provider_is_reported_and_nothing_is_saved()
    {
        var updated = await _handler.Handle(
            new UpdateLlmProviderCommand("nonexistent", new LlmProviderUpdateInput { ApiKey = ApiKey, IsEnabled = true }),
            CancellationToken.None);

        updated.ShouldBeFalse();
        await _repository.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Test]
    public void The_longest_accepted_secret_still_fits_the_column_once_encrypted()
    {
        var longest = new string(WidestSecretCharacter, FieldLimits.SecretInputLength);

        _protector.Protect(longest).Length.ShouldBeLessThanOrEqualTo(FieldLimits.SecretLength);
    }
}
