// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The Qwen entry of the provider catalog points to Qwen Cloud (pay-as-you-go, Singapore), which issues the Qwen keys now, and the
/// catalog never offers the Token Plan endpoint: Qwen Cloud allows Token Plan keys only in interactive coding and agent tools. The
/// Qwen Cloud preset is seeded with the same endpoint.
/// </summary>
[TestFixture]
public class KnownLlmProviderCatalogTests
{
    private const string QwenId = "qwen";
    private const string TokenPlanHostPart = "token-plan";

    [Test]
    public void The_qwen_entry_is_qwen_cloud_with_the_singapore_pay_as_you_go_endpoint()
    {
        var qwen = KnownLlmProviderCatalog.Entries.Single(entry => entry.ProviderId == QwenId);

        qwen.ProviderName.ShouldBe("Qwen Cloud");
        qwen.BaseUrl.ShouldBe("https://ap-southeast-1.maas.qwencloudapi.com/compatible-mode/v1/");
        qwen.DocsUrl.ShouldBe("https://docs.qwencloud.com/developer-guides/getting-started/introduction");
        qwen.RequiresApiKey.ShouldBeTrue();
    }

    [Test]
    public void No_entry_uses_a_token_plan_endpoint()
    {
        KnownLlmProviderCatalog.Entries.ShouldAllBe(entry => !entry.BaseUrl.Contains(TokenPlanHostPart, StringComparison.OrdinalIgnoreCase));
    }

    [Test]
    public void The_qwen_preset_uses_the_catalog_endpoint_and_never_a_token_plan_endpoint()
    {
        var preset = LlmProviderPresetSeeder.PresetBaseUrl(LlmProviderIds.Qwen).ShouldNotBeNull();

        preset.ShouldBe(KnownLlmProviderCatalog.Entries.Single(entry => entry.ProviderId == QwenId).BaseUrl);
        preset.ShouldNotContain(TokenPlanHostPart, Case.Insensitive);
    }
}
