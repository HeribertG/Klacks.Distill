// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

[TestFixture]
public class LlmSettingsRepositoryTests
{
    private const string FirstModelId = "first";
    private const string SecondModelId = "second";

    private DistillDbContext _context = null!;
    private LlmSettingsRepository _repository = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _context = TestDatabase.CreateContext();
        _repository = new LlmSettingsRepository(_context);
        await _repository.AddProvidersAsync(
        [
            new LlmProviderSetting
            {
                Id = Guid.NewGuid(), ProviderId = LlmProviderIds.Ollama, ProviderName = "Ollama (local)",
                BaseUrl = "http://localhost:11434/v1/", RequiresApiKey = false, IsEnabled = true,
            },
        ], CancellationToken.None);
        await _repository.AddModelAsync(NewModel(FirstModelId, isDefault: false), CancellationToken.None);
        await _repository.AddModelAsync(NewModel(SecondModelId, isDefault: false), CancellationToken.None);
    }

    [TearDown]
    public async Task TearDown() => await _context.DisposeAsync();

    [Test]
    public async Task Setting_a_new_default_replaces_the_old_one()
    {
        await _repository.SetDefaultModelAsync(FirstModelId, CancellationToken.None);
        await _repository.SetDefaultModelAsync(SecondModelId, CancellationToken.None);

        await using var check = TestDatabase.CreateContext();
        var defaults = await check.LlmModelSettings.Where(model => model.IsDefault).Select(model => model.ModelId).ToListAsync();
        defaults.ShouldBe([SecondModelId]);
        (await _repository.FindDefaultModelAsync(CancellationToken.None))!.ModelId.ShouldBe(SecondModelId);
    }

    [Test]
    public async Task The_database_refuses_a_second_default()
    {
        await _repository.SetDefaultModelAsync(FirstModelId, CancellationToken.None);
        await using var other = TestDatabase.CreateContext();
        other.LlmModelSettings.Add(NewModel("third", isDefault: true));

        await Should.ThrowAsync<DbUpdateException>(() => other.SaveChangesAsync());
    }

    private static LlmModelSetting NewModel(string modelId, bool isDefault) => new()
    {
        Id = Guid.NewGuid(), ModelId = modelId, ModelName = modelId, ApiModelId = modelId,
        ProviderId = LlmProviderIds.Ollama, IsEnabled = true, IsDefault = isDefault,
    };
}
