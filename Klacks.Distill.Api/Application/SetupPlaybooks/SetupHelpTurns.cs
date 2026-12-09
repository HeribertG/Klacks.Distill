// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.SetupPlaybooks;

/// <summary>
/// What a turn of the assistant does with the run of a setup playbook before the model is asked. A setup-help turn takes the pending
/// fallback of the run (so it is used once), gets the brief for the model and is counted with the reason of the fallback; without a
/// pending fallback it is refused, and the turn can ask for that beforehand without changing the run, so a refused turn touches
/// nothing else. Any other turn while a playbook is still running (not after its last step) is a question of the owner: it is counted
/// as such and changes nothing. A counter that fails stops no turn; the log names the type of the failure only.
/// </summary>
/// <param name="store">Holds the run</param>
/// <param name="uses">Counts the fallback uses, without content</param>
/// <param name="clock">Names the moment of a use</param>
/// <param name="logger">Receives the type of a counting failure</param>
public sealed class SetupHelpTurns(
    SetupPlaybookRunStore store, ISetupFallbackUseRepository uses, IDistillClock clock, ILogger<SetupHelpTurns> logger)
{
    public bool HasNothingToTake(bool setupHelp) => setupHelp && store.Read(run => run?.PendingFallback is null);

    public async Task<SetupHelpPreparation> PrepareAsync(bool setupHelp, CancellationToken cancellationToken)
    {
        if (!setupHelp)
        {
            var asked = store.Read(run => run is { Finished: false }
                ? (run.Playbook.Kind, run.Playbook.Key, run.LastErrorCode ?? SetupHelpBrief.NoError)
                : ((SourceKind Kind, string Key, string Error)?)null);
            if (asked is { } question)
            {
                await CountAsync(question.Kind, question.Key, question.Error, SetupFallbackReason.Question, cancellationToken);
            }

            return SetupHelpPreparation.NormalTurn;
        }

        (SourceKind Kind, string Key, string? StepId, SetupFallbackTaken Taken, IReadOnlyList<string> Recent)? pending = null;
        store.Change(run =>
        {
            if (run.TakeFallback() is { } taken)
            {
                pending = (run.Playbook.Kind, run.Playbook.Key, run.Step?.Id, taken, [.. run.RecentErrorCodes]);
            }
        });
        if (pending is not { } help)
        {
            return SetupHelpPreparation.NothingPending;
        }

        await CountAsync(help.Kind, help.Key, help.Taken.Error, help.Taken.Reason, cancellationToken);
        return new SetupHelpPreparation(false, SetupHelpBrief.Build(help.Kind, help.Key, help.StepId, help.Taken.Reason, help.Recent));
    }

    private async Task CountAsync(SourceKind kind, string key, string error, SetupFallbackReason reason, CancellationToken cancellationToken)
    {
        try
        {
            await uses.CountAsync(kind, key, error, reason, clock.UtcNow, cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("A fallback use could not be counted: {ExceptionType}", exception.GetType().Name);
        }
    }
}
