// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Exceptions;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// The model update, run only by the owner's button or right after the owner saved a provider's key (no timer), one at a time in this
/// process (null while another one runs). It goes through the enabled providers in list order (priority, then id), or only the one
/// enabled provider the command names (<see cref="SyncLlmModelsCommand.ProviderId"/>). Per provider:
/// - Not asked: a provider that needs a key and has none (<see cref="ProviderSyncSkip.NoKey"/>), or whose endpoint the endpoint rule
///   refuses (<see cref="ProviderSyncSkip.ProviderError"/>). A list that cannot be read changes nothing (NoKey for a key that cannot be
///   decrypted, Unreachable, ProviderError).
/// - Each listed model with a clean id (<see cref="SyncedModelRules"/>) that is not a non-chat model (<see cref="NonChatModelPatterns"/>)
///   and not stored enabled for this provider (compared without regard to case) gets one test call, new models first (in list order),
///   then the disabled ones, so failing retests never crowd new models out. Before each call the daily budget is
///   checked (<see cref="DailyTokenBudgetRule"/>; a closed usage gate of <see cref="UsageRecordingBreaker"/> counts as used up): when it is
///   used up no further call is made for this or any later provider (<see cref="ProviderSyncSkip.BudgetExhausted"/>), and at most
///   <see cref="LlmModelSyncLimits.MaxTestCallsPerProvider"/> calls are made (<see cref="ProviderSyncSkip.TestLimitReached"/>); a model
///   left untested is not stored, so the next update tests it. Every call's tokens are written to today's usage at once, never
///   cancelled; a test call cancelled with the update counts the estimate of <see cref="LlmModelSyncLimits"/>.
/// - A new model is stored enabled when its test passed, else disabled (failed). A disabled stored model is enabled when its test passes
///   and stays as it is when it fails (then it is neither counted nor logged). An enabled stored model is never tested or changed.
/// - Before every outbound call (the list and each test call) and once more after the last call, before anything is disabled, the
///   provider row is read again; when it is gone, disabled, or its key, endpoint or key requirement changed, the provider is stopped at
///   once (this wins over a budget or test-limit skip) (<see cref="ProviderSyncSkip.ChangedDuringSync"/>): no further
///   call, nothing disabled. A model of a provider deleted meanwhile is never stored (the foreign key refuses it).
/// - Only models the update itself stored (<see cref="LlmModelSetting.AddedBySync"/>) are retested when disabled and disabled when they
///   vanish; a model added by hand or switched by the owner is never tested, enabled or disabled by the update.
/// - With a complete, non-empty list, every enabled model the update stored that is no longer listed is disabled, never the default
///   model; an empty list or one the provider marks as incomplete (more pages, <see cref="ProviderModelList.Incomplete"/>) disables
///   nothing, and the incomplete one is reported (<see cref="ProviderSyncSummary.ListIncomplete"/>).
/// - A list the provider refuses with 401 or 403 is <see cref="ProviderSyncSkip.KeyRejected"/> (the key is wrong); nothing changes.
/// When no model is the default after the providers, the update makes one model the default, in one conditional statement (only while
/// no default exists and the model is enabled; a default the owner set, also one set meanwhile, is never changed), and only a model
/// whose provider is usable right then (<see cref="LlmProviderReadiness"/>, the rule of the manual default route): first among the
/// models it enabled in this run, then among the models that were already enabled at a provider whose list this run read and that was
/// not stopped (<see cref="ProviderSyncSkip.ChangedDuringSync"/>), so an owner whose models came before, or whose earlier update was cancelled,
/// still gets a default. Within each group a model of <see cref="RecommendedLlmModels"/> comes first in its order of preference, then the
/// order of the run (providers in list order, per provider the order of the tests, resp. of the stored list); its name is in
/// <see cref="LlmModelSyncResult.DefaultModelName"/>. The full update also names the providers that hold a key but are switched off
/// (<see cref="LlmModelSyncResult.SwitchedOffProvidersWithKey"/>), so the owner sees why they were not asked; the update of one provider
/// leaves that list empty.
/// A provider with any new, failed or disabled model gets one log row; the log keeps the newest
/// <see cref="LlmModelSyncLimits.LogRetentionRows"/> rows. Nothing of the owner's messages is ever sent.
/// </summary>
/// <param name="settings">Providers and models</param>
/// <param name="syncLog">The model update log</param>
/// <param name="endpoints">Lists and tests the models of a provider</param>
/// <param name="usage">Today's token usage</param>
/// <param name="clock">Time of the update and the installation's day</param>
/// <param name="distillSettings">The daily token budget</param>
/// <param name="breaker">The process-wide tally of unstored usage and the model gate it closes</param>
/// <param name="gate">Lets one update run at a time</param>
/// <param name="logger">Receives counts and failure kinds, never a key or provider text</param>
public sealed class SyncLlmModelsCommandHandler(
    ILlmSettingsRepository settings,
    ILlmModelSyncLogRepository syncLog,
    ILlmModelEndpointClient endpoints,
    ILlmUsageRepository usage,
    IDistillClock clock,
    IDistillSettingsProvider distillSettings,
    UsageRecordingBreaker breaker,
    ILlmModelSyncGate gate,
    ILogger<SyncLlmModelsCommandHandler> logger) : IRequestHandler<SyncLlmModelsCommand, LlmModelSyncResult?>
{
    public async Task<LlmModelSyncResult?> Handle(SyncLlmModelsCommand request, CancellationToken cancellationToken)
    {
        using var lease = gate.TryEnter();
        if (lease is null)
        {
            return null;
        }

        var syncedAt = clock.UtcNow;
        var budget = (await distillSettings.GetAsync(cancellationToken)).DailyTokenBudget;
        var stored = await settings.ListProvidersAsync(cancellationToken);
        var providers = stored
            .Where(provider => provider.IsEnabled && (request.ProviderId is null || provider.ProviderId == request.ProviderId))
            .ToList();
        var switchedOffWithKey = stored
            .Where(provider => request.ProviderId is null && !provider.IsEnabled && !string.IsNullOrEmpty(provider.ProtectedApiKey))
            .Select(provider => provider.ProviderId)
            .ToList();
        var models = await settings.ListModelsAsync(cancellationToken);
        var run = new SyncRun(budget, models.Select(model => model.ModelId).ToHashSet(StringComparer.Ordinal));

        var summaries = new List<ProviderSyncSummary>();
        var logs = new List<LlmModelSyncLog>();
        var enabledInRun = new List<LlmModelSetting>();
        var alreadyEnabled = new List<LlmModelSetting>();
        foreach (var provider in providers)
        {
            var changes = await SyncProviderSafelyAsync(provider, models, run, cancellationToken);
            enabledInRun.AddRange(changes.EnabledModels);
            if (changes.ListRead && changes.Skipped != ProviderSyncSkip.ChangedDuringSync)
            {
                alreadyEnabled.AddRange(models.Where(model => model.ProviderId == provider.ProviderId && model.IsEnabled));
            }

            summaries.Add(new ProviderSyncSummary(
                provider.ProviderId, changes.NewNames.Count, changes.FailedNames.Count, changes.DeactivatedNames.Count, changes.Skipped,
                changes.ListIncomplete));
            if (changes.HasChanges)
            {
                logs.Add(changes.ToLog(provider, syncedAt));
            }
        }

        await syncLog.AddAsync(logs, LlmModelSyncLimits.LogRetentionRows, cancellationToken);
        var defaultModelName = await SetDefaultWhenNoneAsync(enabledInRun, alreadyEnabled, cancellationToken);
        return new LlmModelSyncResult(syncedAt, summaries, defaultModelName, switchedOffWithKey);
    }

    private async Task<string?> SetDefaultWhenNoneAsync(
        List<LlmModelSetting> enabledInRun, List<LlmModelSetting> alreadyEnabled, CancellationToken cancellationToken)
    {
        if (enabledInRun.Count + alreadyEnabled.Count == 0 || await settings.FindDefaultModelAsync(cancellationToken) is not null)
        {
            return null;
        }

        var candidates = enabledInRun.OrderBy(model => RecommendedRank(model.ProviderId, model.ApiModelId))
            .Concat(alreadyEnabled.OrderBy(model => RecommendedRank(model.ProviderId, model.ApiModelId)));
        foreach (var model in candidates)
        {
            var provider = await settings.ReadProviderAsync(model.ProviderId, cancellationToken);
            if (provider is null || !LlmProviderReadiness.IsUsable(provider))
            {
                continue;
            }

            if (await settings.SetDefaultModelIfNoneAsync(model.ModelId, cancellationToken))
            {
                logger.LogInformation("The model update made model {ModelId} the default, because none was set", model.ModelId);
                return model.ModelName;
            }

            if (await settings.FindDefaultModelAsync(cancellationToken) is not null)
            {
                return null;
            }
        }

        return null;
    }

    private static int RecommendedRank(string providerId, string apiModelId)
    {
        if (!RecommendedLlmModels.ByProvider.TryGetValue(providerId, out var preferred))
        {
            return int.MaxValue;
        }

        for (var index = 0; index < preferred.Count; index++)
        {
            if (string.Equals(preferred[index], apiModelId, StringComparison.OrdinalIgnoreCase))
            {
                return index;
            }
        }

        return int.MaxValue;
    }

    private async Task<ProviderSyncChanges> SyncProviderSafelyAsync(
        LlmProviderSetting provider, List<LlmModelSetting> models, SyncRun run, CancellationToken cancellationToken)
    {
        try
        {
            var changes = await SyncProviderAsync(provider, models, run, cancellationToken);
            logger.LogInformation(
                "Model update of provider {ProviderId}: {New} new, {Failed} failed, {Deactivated} disabled, skipped {Skipped}",
                provider.ProviderId, changes.NewNames.Count, changes.FailedNames.Count, changes.DeactivatedNames.Count, changes.Skipped);
            return changes;
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("The model update of provider {ProviderId} failed ({ExceptionType})", provider.ProviderId, exception.GetType().Name);
            return new ProviderSyncChanges { Skipped = ProviderSyncSkip.ProviderError };
        }
    }

    private async Task<ProviderSyncChanges> SyncProviderAsync(
        LlmProviderSetting provider, List<LlmModelSetting> models, SyncRun run, CancellationToken cancellationToken)
    {
        var hasApiKey = !string.IsNullOrEmpty(provider.ProtectedApiKey);
        if (provider.RequiresApiKey && !hasApiKey)
        {
            return new ProviderSyncChanges { Skipped = ProviderSyncSkip.NoKey };
        }

        if (!LlmProviderEndpointRule.IsAllowed(provider.BaseUrl, provider.RequiresApiKey, hasApiKey))
        {
            return new ProviderSyncChanges { Skipped = ProviderSyncSkip.ProviderError };
        }

        if (await IsChangedAsync(provider, cancellationToken))
        {
            return new ProviderSyncChanges { Skipped = ProviderSyncSkip.ChangedDuringSync };
        }

        var list = await endpoints.ListModelsAsync(provider, cancellationToken);
        if (list.Outcome != ModelListOutcome.Listed)
        {
            return new ProviderSyncChanges { Skipped = SkipOf(list.Outcome) };
        }

        var changes = new ProviderSyncChanges { ListIncomplete = list.Incomplete, ListRead = true };
        var stored = models.Where(model => model.ProviderId == provider.ProviderId).ToList();
        await TestListedModelsAsync(provider, list.Models, stored, run, changes, cancellationToken);
        if (changes.Skipped != ProviderSyncSkip.ChangedDuringSync && await IsChangedAsync(provider, cancellationToken))
        {
            changes.Skipped = ProviderSyncSkip.ChangedDuringSync;
        }

        if (!list.Incomplete && changes.Skipped != ProviderSyncSkip.ChangedDuringSync)
        {
            await DisableVanishedModelsAsync(list.Models, stored, changes, cancellationToken);
        }

        return changes;
    }

    private async Task<bool> IsChangedAsync(LlmProviderSetting snapshot, CancellationToken cancellationToken)
    {
        var current = await settings.ReadProviderAsync(snapshot.ProviderId, cancellationToken);
        return current is null
            || !current.IsEnabled
            || current.RequiresApiKey != snapshot.RequiresApiKey
            || !string.Equals(current.BaseUrl, snapshot.BaseUrl, StringComparison.Ordinal)
            || !string.Equals(current.ProtectedApiKey, snapshot.ProtectedApiKey, StringComparison.Ordinal);
    }

    private async Task TestListedModelsAsync(
        LlmProviderSetting provider, IReadOnlyList<DiscoveredModel> listed, List<LlmModelSetting> stored, SyncRun run,
        ProviderSyncChanges changes, CancellationToken cancellationToken)
    {
        var candidates = listed
            .Where(model => SyncedModelRules.IsUsableApiModelId(model.ApiModelId) && !NonChatModelPatterns.IsLikelyNonChatModel(model.ApiModelId))
            .DistinctBy(model => model.ApiModelId, StringComparer.OrdinalIgnoreCase)
            .Select(model => (Candidate: model, Existing: stored.FirstOrDefault(known =>
                string.Equals(known.ApiModelId, model.ApiModelId, StringComparison.OrdinalIgnoreCase))))
            .Where(pair => pair.Existing is null || pair.Existing is { IsEnabled: false, AddedBySync: true })
            .OrderBy(pair => pair.Existing is not null)
            .ToList();
        var testCalls = 0;
        foreach (var (candidate, existing) in candidates)
        {
            if (testCalls >= LlmModelSyncLimits.MaxTestCallsPerProvider)
            {
                changes.Skipped = ProviderSyncSkip.TestLimitReached;
                break;
            }

            if (run.BudgetUsedUp || await IsBudgetUsedUpAsync(run.Budget, cancellationToken))
            {
                run.BudgetUsedUp = true;
                changes.Skipped = ProviderSyncSkip.BudgetExhausted;
                break;
            }

            if (await IsChangedAsync(provider, cancellationToken))
            {
                changes.Skipped = ProviderSyncSkip.ChangedDuringSync;
                break;
            }

            ModelProbeResult probe;
            try
            {
                probe = await endpoints.TestModelAsync(provider, candidate.ApiModelId, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                await RecordUsageAsync(LlmModelSyncLimits.EstimatedTestInputTokens, LlmModelSyncLimits.TestMaxOutputTokens);
                throw;
            }

            testCalls++;
            await RecordUsageAsync(probe.InputTokens, probe.OutputTokens);
            if (existing is null)
            {
                await AddTestedModelAsync(provider, candidate, probe, run, changes, cancellationToken);
            }
            else if (probe.Passed && await settings.EnableModelAsync(existing.ModelId, cancellationToken))
            {
                changes.EnabledModels.Add(existing);
                changes.NewNames.Add(existing.ModelName);
                changes.AddResult(candidate.ApiModelId, existing.ModelName, probe);
            }

            if (changes.Skipped == ProviderSyncSkip.ChangedDuringSync)
            {
                break;
            }
        }
    }

    private async Task AddTestedModelAsync(
        LlmProviderSetting provider, DiscoveredModel candidate, ModelProbeResult probe, SyncRun run, ProviderSyncChanges changes,
        CancellationToken cancellationToken)
    {
        var name = SyncedModelRules.CleanName(candidate.ModelName, candidate.ApiModelId);
        var modelId = SyncedModelRules.NewModelId(provider.ProviderId, candidate.ApiModelId, run.TakenModelIds.Contains);
        var model = new LlmModelSetting
        {
            Id = Guid.NewGuid(),
            ModelId = modelId,
            ModelName = name,
            ApiModelId = candidate.ApiModelId,
            ProviderId = provider.ProviderId,
            IsEnabled = probe.Passed,
            IsDefault = false,
            AddedBySync = true,
        };
        var added = await settings.TryAddModelAsync(model, cancellationToken);
        if (!added)
        {
            if (await settings.ReadProviderAsync(provider.ProviderId, cancellationToken) is null)
            {
                changes.Skipped = ProviderSyncSkip.ChangedDuringSync;
            }

            return;
        }

        run.TakenModelIds.Add(modelId);
        if (probe.Passed)
        {
            changes.EnabledModels.Add(model);
        }

        (probe.Passed ? changes.NewNames : changes.FailedNames).Add(name);
        changes.AddResult(candidate.ApiModelId, name, probe);
    }

    private async Task DisableVanishedModelsAsync(
        IReadOnlyList<DiscoveredModel> listed, List<LlmModelSetting> stored, ProviderSyncChanges changes, CancellationToken cancellationToken)
    {
        if (listed.Count == 0)
        {
            return;
        }

        var listedIds = listed.Select(model => model.ApiModelId).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var model in stored.Where(model =>
            model is { IsEnabled: true, IsDefault: false, AddedBySync: true } && !listedIds.Contains(model.ApiModelId)))
        {
            if (await settings.DisableNonDefaultModelAsync(model.ModelId, cancellationToken))
            {
                changes.DeactivatedNames.Add(model.ModelName);
            }
        }
    }

    private async Task<bool> IsBudgetUsedUpAsync(int budget, CancellationToken cancellationToken) =>
        breaker.GateClosed
        || DailyTokenBudgetRule.IsUsedUp(
            await usage.GetTotalTokensAsync(clock.Today, cancellationToken), breaker.UnwrittenTokens(clock.Today), budget);

    private async Task RecordUsageAsync(int inputTokens, int outputTokens)
    {
        try
        {
            await usage.AddAsync(clock.Today, inputTokens, outputTokens, CancellationToken.None);
            breaker.RecordSucceededWrite();
        }
        catch (UsageStorageException exception)
        {
            breaker.RecordFailedWrite(clock.Today, inputTokens, outputTokens);
            logger.LogWarning(
                "The token usage of a model test could not be stored ({ExceptionType}); its tokens are counted in memory",
                exception.InnerException?.GetType().Name);
        }
    }

    private static ProviderSyncSkip SkipOf(ModelListOutcome outcome) => outcome switch
    {
        ModelListOutcome.NoKey => ProviderSyncSkip.NoKey,
        ModelListOutcome.Unreachable => ProviderSyncSkip.Unreachable,
        ModelListOutcome.KeyRejected => ProviderSyncSkip.KeyRejected,
        ModelListOutcome.DestinationNotApproved => ProviderSyncSkip.DestinationNotApproved,
        _ => ProviderSyncSkip.ProviderError,
    };
}
