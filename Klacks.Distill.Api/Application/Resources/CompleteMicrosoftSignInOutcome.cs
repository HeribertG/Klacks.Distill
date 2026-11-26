// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <param name="Result">The kind of outcome</param>
/// <param name="AccountId">The created or renewed account, only when completed</param>
public sealed record CompleteMicrosoftSignInOutcome(CompleteMicrosoftSignInResult Result, Guid? AccountId);
