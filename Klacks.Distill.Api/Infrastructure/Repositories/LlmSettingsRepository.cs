// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Klacks.Distill.Api.Infrastructure.Repositories;

/// <summary>
/// Stores LLM providers and models. Every add and the default switch commit immediately; the default switch
/// clears the old default before it sets the new one, inside one transaction, because the partial unique index
/// on <c>is_default</c> allows only one default at any moment. An unknown model id rolls the transaction back, so the
/// old default stays.
/// </summary>
/// <param name="context">Database context of the current scope</param>
public sealed class LlmSettingsRepository(DistillDbContext context) : ILlmSettingsRepository
{
    public Task<List<LlmProviderSetting>> ListProvidersAsync(CancellationToken cancellationToken) =>
        context.LlmProviderSettings.AsNoTracking().OrderBy(provider => provider.ProviderId).ToListAsync(cancellationToken);

    public Task<LlmProviderSetting?> FindProviderAsync(string providerId, CancellationToken cancellationToken) =>
        context.LlmProviderSettings.FirstOrDefaultAsync(provider => provider.ProviderId == providerId, cancellationToken);

    public async Task AddProvidersAsync(IReadOnlyCollection<LlmProviderSetting> providers, CancellationToken cancellationToken)
    {
        context.LlmProviderSettings.AddRange(providers);
        await context.SaveChangesAsync(cancellationToken);
    }

    public Task<List<LlmModelSetting>> ListModelsAsync(CancellationToken cancellationToken) =>
        context.LlmModelSettings.AsNoTracking()
            .OrderBy(model => model.ModelName)
            .ThenBy(model => model.ModelId)
            .ToListAsync(cancellationToken);

    public Task<LlmModelSetting?> FindModelAsync(string modelId, CancellationToken cancellationToken) =>
        context.LlmModelSettings.FirstOrDefaultAsync(model => model.ModelId == modelId, cancellationToken);

    public async Task AddModelAsync(LlmModelSetting model, CancellationToken cancellationToken)
    {
        context.LlmModelSettings.Add(model);
        await context.SaveChangesAsync(cancellationToken);
    }

    public Task<LlmModelSetting?> FindDefaultModelAsync(CancellationToken cancellationToken) =>
        context.LlmModelSettings.AsNoTracking().FirstOrDefaultAsync(model => model.IsDefault, cancellationToken);

    public async Task<bool> SetDefaultModelAsync(string modelId, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await context.LlmModelSettings
            .Where(model => model.IsDefault && model.ModelId != modelId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(model => model.IsDefault, false), cancellationToken);
        var updatedRows = await context.LlmModelSettings
            .Where(model => model.ModelId == modelId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(model => model.IsDefault, true), cancellationToken);
        if (updatedRows == 0)
        {
            await transaction.RollbackAsync(cancellationToken);
            return false;
        }

        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<bool> RemoveNonDefaultModelAsync(string modelId, CancellationToken cancellationToken) =>
        await context.LlmModelSettings.Where(model => model.ModelId == modelId && !model.IsDefault).ExecuteDeleteAsync(cancellationToken) == 1;

    public Task SaveChangesAsync(CancellationToken cancellationToken) => context.SaveChangesAsync(cancellationToken);
}
