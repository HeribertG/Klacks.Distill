// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Self-committing: every add and <see cref="SetDefaultModelAsync"/> is saved immediately.
/// <see cref="FindProviderAsync"/> and <see cref="FindModelAsync"/> return tracked entities; change them and call
/// <see cref="SaveChangesAsync"/>. <see cref="SetDefaultModelAsync"/> writes past the change tracker, so a model
/// entity loaded before it keeps its old <c>IsDefault</c> value.
/// </summary>
public interface ILlmSettingsRepository
{
    Task<List<LlmProviderSetting>> ListProvidersAsync(CancellationToken cancellationToken);

    Task<LlmProviderSetting?> FindProviderAsync(string providerId, CancellationToken cancellationToken);

    /// <summary>
    /// Reads the provider as it is stored at this moment, untracked (never a cached entity). Null when it does not exist.
    /// </summary>
    /// <param name="providerId">Id of the stored provider, compared exactly</param>
    Task<LlmProviderSetting?> ReadProviderAsync(string providerId, CancellationToken cancellationToken);

    Task AddProvidersAsync(IReadOnlyCollection<LlmProviderSetting> providers, CancellationToken cancellationToken);

    /// <summary>
    /// Adds one provider. Returns false and stores nothing when a provider with the same id exists, compared without regard to case.
    /// </summary>
    /// <param name="provider">The new provider</param>
    Task<bool> TryAddProviderAsync(LlmProviderSetting provider, CancellationToken cancellationToken);

    Task<List<LlmModelSetting>> ListModelsAsync(CancellationToken cancellationToken);

    Task<LlmModelSetting?> FindModelAsync(string modelId, CancellationToken cancellationToken);

    Task AddModelAsync(LlmModelSetting model, CancellationToken cancellationToken);

    Task<LlmModelSetting?> FindDefaultModelAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Adds a model. Returns false and stores nothing when its model id is taken (also by a parallel insert) or its provider does not
    /// exist (also when a parallel removal deleted it).
    /// </summary>
    Task<bool> TryAddModelAsync(LlmModelSetting model, CancellationToken cancellationToken);

    /// <summary>
    /// Enables the model, in one statement. Returns false when no model has that id.
    /// </summary>
    Task<bool> EnableModelAsync(string modelId, CancellationToken cancellationToken);

    /// <summary>
    /// Disables the model unless it is the default model, in one statement. Returns false when nothing was disabled.
    /// </summary>
    Task<bool> DisableNonDefaultModelAsync(string modelId, CancellationToken cancellationToken);

    /// <summary>
    /// Switches a model on or off for the owner and marks it as not stored by the model update, in one statement; switching off leaves
    /// the default model as it is. Returns false when nothing was changed (unknown model, or the default model to be switched off).
    /// </summary>
    /// <param name="modelId">Model id of the stored model</param>
    /// <param name="isEnabled">Whether the model may be used</param>
    Task<bool> SetModelEnabledByOwnerAsync(string modelId, bool isEnabled, CancellationToken cancellationToken);

    /// <summary>
    /// Makes the model with the given model id the only default. Returns false and changes nothing when no model has that id.
    /// </summary>
    /// <param name="modelId">Model id of the stored model that becomes the default</param>
    Task<bool> SetDefaultModelAsync(string modelId, CancellationToken cancellationToken);

    /// <summary>
    /// Makes the model the default only when no model is the default and the model is enabled, in one statement. Returns false and
    /// changes nothing otherwise, also when a parallel default switch won the race.
    /// </summary>
    /// <param name="modelId">Model id of the stored model that becomes the default</param>
    Task<bool> SetDefaultModelIfNoneAsync(string modelId, CancellationToken cancellationToken);

    /// <summary>
    /// Removes a model that is not the default, in one statement. Returns false when no such model was removed (unknown or default).
    /// </summary>
    /// <param name="modelId">Model id of the stored model to remove</param>
    Task<bool> RemoveNonDefaultModelAsync(string modelId, CancellationToken cancellationToken);

    /// <summary>
    /// Removes a provider and all its models in one transaction, unless one of its models is the default model: then nothing is removed.
    /// </summary>
    /// <param name="providerId">Id of the stored provider</param>
    Task<DeleteLlmProviderResult> RemoveProviderAsync(string providerId, CancellationToken cancellationToken);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
