// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Application.SetupPlaybooks;

/// <summary>
/// Reads the run of a setup playbook as the guide's bubble shows it, in one language (English for an unknown one). The provider picks
/// are offered only after the address step and only while the address chose no provider. While the Microsoft sign-in is switched off,
/// the step that would show a code is replaced by the playbook's step for that case, read at every call, and no next step is named
/// after it. The explanation of a failure stays empty here. <see cref="Current"/> gives the assistant's read skill a copy of where the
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
        : new SetupPlaybookRunState(run.Playbook, run.Step is { } step ? StepShown(run.Playbook, step).Id : null, [.. run.RecentErrorCodes]));

    public SetupPlaybookStep StepShown(SetupPlaybook playbook, SetupPlaybookStep step) =>
        playbook.StepShown(step, microsoftSignIn.Value.IsConfigured);

    private SetupPlaybookRunView View(SetupPlaybookRun run, string? language)
    {
        var playbook = run.Playbook;
        var shown = run.Step is { } current ? StepShown(playbook, current) : null;
        var next = ReferenceEquals(shown, run.Step) && run.Next is { } following ? StepShown(playbook, following) : null;
        var picks = playbook.Provider is null && run.StepIndex > 0
            ? catalogue.PickableOf(playbook.Kind).Select(pick => new SetupPlaybookPickView(pick.Key, pick.Name.In(language))).ToList()
            : [];
        return new SetupPlaybookRunView(
            playbook.Kind.ToString(),
            playbook.Key,
            playbook.Name.In(language),
            [.. playbook.Prepare.Select(line => line.In(language))],
            shown is null ? null : new SetupPlaybookStepView(shown.Id, shown.Title.In(language), shown.Text.In(language), shown.Why.In(language)),
            next?.Title.In(language),
            Math.Min(run.StepIndex + 1, playbook.Steps.Count),
            playbook.Steps.Count,
            run.Finished,
            picks,
            run.LastErrorCode is { } error ? new SetupPlaybookFailureView(error, run.SameErrorCount, null, null, null) : null);
    }
}
