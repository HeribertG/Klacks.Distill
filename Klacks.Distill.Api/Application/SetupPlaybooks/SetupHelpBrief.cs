// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.SetupPlaybooks;

/// <summary>
/// The brief of a setup-help turn: what Distill tells the model when a setup playbook ends. It is written by Distill alone from the
/// state of the run (the key of the playbook, the kind of channel, the id of the step, the reason and the last errors, all of them
/// names Distill ships) and carries no text of the owner, of a provider or of an account, and no credential.
/// </summary>
public static class SetupHelpBrief
{
    public const string Separator = "\n\n";
    public const string NoError = "none";
    private const string ErrorSeparator = ", ";
    private const string Format =
        "The owner is setting up a channel with the setup playbook '{0}' (channel kind {1}) and is stuck at step '{2}'. "
        + "Reason for this help: {3}. Last error codes, newest last: {4}.\n"
        + "Read the playbook and the current step with {5} before you answer.\n"
        + "In this turn you have only read skills and the navigation skill. You type nothing, send nothing and store nothing.\n"
        + "Never ask for a password, a code or a token, and never repeat one.\n"
        + "If you are not sure, say so, and propose a way out: another channel, later, or the provider's own guide.\n"
        + "Answer in the owner's language, in simple words, without error codes.";

    public static string Build(SourceKind kind, string playbookKey, string? stepId, SetupFallbackReason reason, IReadOnlyList<string> recentErrors) =>
        string.Format(
            CultureInfo.InvariantCulture,
            Format,
            playbookKey,
            kind,
            stepId ?? NoError,
            reason,
            recentErrors.Count == 0 ? NoError : string.Join(ErrorSeparator, recentErrors),
            AssistantSkillNames.GetSetupPlaybook);
}
