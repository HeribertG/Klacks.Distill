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
    private const string UnknownModelId = "does-not-exist";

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
    public async Task An_unknown_model_id_leaves_the_old_default_in_place()
    {
        (await _repository.SetDefaultModelAsync(FirstModelId, CancellationToken.None)).ShouldBeTrue();

        (await _repository.SetDefaultModelAsync(UnknownModelId, CancellationToken.None)).ShouldBeFalse();

        (await DefaultModelIdsAsync()).ShouldBe([FirstModelId]);
    }

    [Test]
    public async Task Setting_the_same_default_twice_leaves_exactly_one_default()
    {
        (await _repository.SetDefaultModelAsync(FirstModelId, CancellationToken.None)).ShouldBeTrue();
        (await _repository.SetDefaultModelAsync(FirstModelId, CancellationToken.None)).ShouldBeTrue();

        (await DefaultModelIdsAsync()).ShouldBe([FirstModelId]);
    }

    [Test]
    public async Task Switching_the_default_back_and_forth_leaves_exactly_one_default()
    {
        await _repository.SetDefaultModelAsync(FirstModelId, CancellationToken.None);
        await _repository.SetDefaultModelAsync(SecondModelId, CancellationToken.None);
        await _repository.SetDefaultModelAsync(FirstModelId, CancellationToken.None);

        (await DefaultModelIdsAsync()).ShouldBe([FirstModelId]);
    }

    [Test]
    public async Task The_database_refuses_a_second_default()
    {
        await _repository.SetDefaultModelAsync(FirstModelId, CancellationToken.None);
        await using var other = TestDatabase.CreateContext();
        other.LlmModelSettings.Add(NewModel("third", isDefault: true));

        await Should.ThrowAsync<DbUpdateException>(() => other.SaveChangesAsync());
    }

    [Test]
    public async Task A_model_that_is_not_the_default_is_removed()
    {
        await _repository.SetDefaultModelAsync(FirstModelId, CancellationToken.None);

        (await _repository.RemoveNonDefaultModelAsync(SecondModelId, CancellationToken.None)).ShouldBeTrue();

        (await _repository.ListModelsAsync(CancellationToken.None)).Select(model => model.ModelId).ShouldBe([FirstModelId]);
    }

    [Test]
    public async Task The_default_model_and_an_unknown_model_are_not_removed()
    {
        await _repository.SetDefaultModelAsync(FirstModelId, CancellationToken.None);

        (await _repository.RemoveNonDefaultModelAsync(FirstModelId, CancellationToken.None)).ShouldBeFalse();
        (await _repository.RemoveNonDefaultModelAsync(UnknownModelId, CancellationToken.None)).ShouldBeFalse();

        (await DefaultModelIdsAsync()).ShouldBe([FirstModelId]);
        (await _repository.ListModelsAsync(CancellationToken.None)).Count.ShouldBe(2);
    }

    private async Task<List<string>> DefaultModelIdsAsync()
    {
        await using var check = TestDatabase.CreateContext();
        return await check.LlmModelSettings.Where(model => model.IsDefault).Select(model => model.ModelId).ToListAsync();
    }

    private static LlmModelSetting NewModel(string modelId, bool isDefault) => new()
    {
        Id = Guid.NewGuid(), ModelId = modelId, ModelName = modelId, ApiModelId = modelId,
        ProviderId = LlmProviderIds.Ollama, IsEnabled = true, IsDefault = isDefault,
    };
}
