// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.SetupPlaybooks;

/// <summary>
/// A provider-specific explanation of one error inside a setup playbook.
/// </summary>
/// <param name="Error">The error, written as the enum type and its value with a dot between them. The member is not called a code,
/// because a record member whose name ends in "Code" counts as a secret (<c>SecretToStringGuardTests</c>)</param>
/// <param name="Explain">What happened, in plain words</param>
/// <param name="Next">What the owner does next</param>
public sealed record SetupPlaybookStumble(string Error, SetupPlaybookText Explain, SetupPlaybookText Next);
