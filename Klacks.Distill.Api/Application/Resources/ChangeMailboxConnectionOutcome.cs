// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// What a change of the connection settings came to: the connection test with the new settings and whether they were stored, or why
/// nothing was tried.
/// </summary>
/// <param name="Result">Tested, or why nothing was tried</param>
/// <param name="Change">The test and whether the settings were stored; null unless <paramref name="Result"/> is Tested</param>
public sealed record ChangeMailboxConnectionOutcome(ChangeMailboxConnectionResult Result, MailboxConnectionChange? Change);
