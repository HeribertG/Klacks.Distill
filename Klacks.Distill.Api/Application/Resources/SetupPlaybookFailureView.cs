// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The last failure of the current step of a setup playbook run.
/// </summary>
/// <param name="Error">The error, written as the enum type and its value with a dot between them. The member is not called a code,
/// because a record member whose name ends in "Code" counts as a secret (<c>SecretToStringGuardTests</c>)</param>
/// <param name="Count">How often this error came in a row in the step</param>
/// <param name="Explain">What happened, in plain words; null when the playbook has no explanation of its own</param>
/// <param name="Next">What the owner does next; null when the playbook has no explanation of its own</param>
/// <param name="ExplainKey">The text key of the general explanation; null when there is none</param>
public sealed record SetupPlaybookFailureView(string Error, int Count, string? Explain, string? Next, string? ExplainKey);
