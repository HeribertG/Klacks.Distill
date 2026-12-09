// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Application.SetupPlaybooks;

/// <summary>
/// Reads the run of a setup playbook as the guide's bubble shows it, in one language (English for an unknown one). The provider picks
/// are offered only after the address step and only while the address chose no provider. While the Microsoft sign-in is switched off,
/// the step that would show a code is replaced by the playbook's step for that case, read at every call, and no next step is named
/// after it. A failure carries its explanation: the texts of the playbook's own stumble in the asked language, else the key of the
/// general text the browser translates, else nothing (<see cref="SetupExplanations"/>). <see cref="Current"/> gives the assistant's read skill a copy of where the
/// run stands, so the skill needs no access to the store.
/// </summary>
/// <param name="store">Holds the run</param>
/// <param name="catalogue">The shipped playbooks</param>
/// <param name="microsoftSignIn">Whether the Microsoft sign-in is switched on right now</param>
public sealed class SetupPlaybookRunReader(
    SetupPlaybookRunStore store, SetupPlaybookCatalogue catalogue, IOptions<MicrosoftSignInOptions> microsoftSignIn)
{
    public SetupPlaybookRunView? Read(string? language) => store.Read(run => run is null ? null : View(run, language));

    public SetupPlaybookRunState? Current() => store.Read(run => run is null
        ? null
        : new SetupPlaybookRunState(run.Playbook, Shown(run)?.Id, [.. run.RecentErrorCodes]));

    public SourceKind? KindAwaitingCheck() => store.Read(run => run is { AwaitsCheck: true } ? run.Playbook.Kind : (SourceKind?)null);

    public IReadOnlyList<SetupPlaybookStep> StepsShown(SetupPlaybook playbook) => playbook.StepsShown(microsoftSignIn.Value.IsConfigured);

    private SetupPlaybookStep? Shown(SetupPlaybookRun run)
    {
        var steps = StepsShown(run.Playbook);
        return run.Finished ? null : steps[Math.Min(run.StepIndex, steps.Count - 1)];
    }

    private SetupPlaybookRunView View(SetupPlaybookRun run, string? language)
    {
        var playbook = run.Playbook;
        var steps = StepsShown(playbook);
        var index = Math.Min(run.StepIndex, steps.Count - 1);
        var shown = run.Finished ? null : steps[index];
        var next = !run.Finished && index + 1 < steps.Count ? steps[index + 1] : null;
        var picks = catalogue.OfferedTo(run).Select(pick => new SetupPlaybookPickView(pick.Key, pick.Name.In(language))).ToList();
        return new SetupPlaybookRunView(
            playbook.Kind.ToString(),
            playbook.Key,
            playbook.Name.In(language),
            [.. playbook.Prepare.Select(line => line.In(language))],
            shown is null ? null : new SetupPlaybookStepView(shown.Id, shown.Title.In(language), shown.Text.In(language), shown.Why.In(language)),
            next?.Title.In(language),
            index + 1,
            steps.Count,
            run.Finished,
            picks,
            Failure(run, language),
            run.Halted,
            run.HaltedAccountId,
            run.LastFallback is { } reason ? new SetupPlaybookFallbackView(reason.ToString(), run.FallbackSerial, run.PendingFallback is not null) : null);
    }

    private static SetupPlaybookFailureView? Failure(SetupPlaybookRun run, string? language)
    {
        if (run.LastErrorCode is not { } error)
        {
            return null;
        }

        return SetupExplanations.StumbleOf(run.Playbook, error) is { } stumble
            ? new SetupPlaybookFailureView(error, run.SameErrorCount, stumble.Explain.In(language), stumble.Next.In(language), null)
            : new SetupPlaybookFailureView(error, run.SameErrorCount, null, null, SetupExplanationKeys.Find(run.Playbook.Kind, error));
    }
}
