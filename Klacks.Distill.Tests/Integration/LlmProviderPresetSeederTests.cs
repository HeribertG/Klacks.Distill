// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

[TestFixture]
public class LlmProviderPresetSeederTests
{
    private const int PresetCount = 7;
    private const string ExistingProtectedKey = "protected-key-kept";

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [Test]
    public async Task Seeding_twice_adds_each_preset_once_disabled_and_without_key()
    {
        await SeedAsync();
        await SeedAsync();

        await using var check = TestDatabase.CreateContext();
        var providers = await check.LlmProviderSettings.ToListAsync();
        providers.Count.ShouldBe(PresetCount);
        providers.ShouldAllBe(provider => !provider.IsEnabled && provider.ProtectedApiKey == null);
        providers.Single(provider => provider.ProviderId == LlmProviderIds.Ollama).RequiresApiKey.ShouldBeFalse();
        providers.Single(provider => provider.ProviderId == LlmProviderIds.Anthropic).ApiVersion.ShouldBe("2023-06-01");
        var qwen = providers.Single(provider => provider.ProviderId == LlmProviderIds.Qwen);
        qwen.ProviderName.ShouldBe("Qwen Cloud");
        qwen.BaseUrl.ShouldBe("https://ap-southeast-1.maas.qwencloudapi.com/compatible-mode/v1/");
        qwen.RequiresApiKey.ShouldBeTrue();
        providers.ShouldAllBe(provider => provider.Priority == LlmProviderRules.DefaultPriority);
        (await check.LlmModelSettings.CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task A_preset_the_owner_deleted_is_not_added_again_by_the_next_start()
    {
        await SeedAsync();
        await using (var context = TestDatabase.CreateContext())
        {
            await context.LlmProviderSettings.Where(provider => provider.ProviderId == LlmProviderIds.OpenAi).ExecuteDeleteAsync();
        }

        await SeedAsync();

        await using var check = TestDatabase.CreateContext();
        (await check.LlmProviderSettings.CountAsync()).ShouldBe(PresetCount - 1);
        (await check.LlmProviderSettings.AnyAsync(provider => provider.ProviderId == LlmProviderIds.OpenAi)).ShouldBeFalse();
    }

    [Test]
    public async Task An_existing_provider_is_left_untouched_and_no_preset_is_added_beside_it()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            context.LlmProviderSettings.Add(new LlmProviderSetting
            {
                Id = Guid.NewGuid(), ProviderId = LlmProviderIds.DeepSeek, ProviderName = "DeepSeek",
                BaseUrl = "https://api.deepseek.com/v1/", ProtectedApiKey = ExistingProtectedKey, RequiresApiKey = true, IsEnabled = true,
            });
            await context.SaveChangesAsync();
        }

        await SeedAsync();

        await using var check = TestDatabase.CreateContext();
        var deepSeek = await check.LlmProviderSettings.SingleAsync(provider => provider.ProviderId == LlmProviderIds.DeepSeek);
        deepSeek.ProtectedApiKey.ShouldBe(ExistingProtectedKey);
        deepSeek.IsEnabled.ShouldBeTrue();
        (await check.LlmProviderSettings.CountAsync()).ShouldBe(1);
    }

    [Test]
    public async Task All_seven_presets_pass_the_endpoint_rule_with_and_without_a_key()
    {
        await SeedAsync();

        await using var check = TestDatabase.CreateContext();
        var providers = await check.LlmProviderSettings.ToListAsync();
        providers.Count.ShouldBe(PresetCount);
        foreach (var provider in providers)
        {
            LlmProviderEndpointRule.IsAllowed(provider.BaseUrl, provider.RequiresApiKey, hasApiKey: false)
                .ShouldBeTrue(provider.ProviderId);
            LlmProviderEndpointRule.IsAllowed(provider.BaseUrl, provider.RequiresApiKey, hasApiKey: provider.RequiresApiKey)
                .ShouldBeTrue(provider.ProviderId);
        }
    }

    private static async Task SeedAsync()
    {
        await using var context = TestDatabase.CreateContext();
        await new LlmProviderPresetSeeder(new LlmSettingsRepository(context)).SeedAsync(CancellationToken.None);
    }
}
