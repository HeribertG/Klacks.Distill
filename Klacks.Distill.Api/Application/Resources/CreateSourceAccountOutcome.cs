// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <param name="Result">The kind of outcome</param>
/// <param name="AccountId">The id of the new account, only when it was created</param>
public sealed record CreateSourceAccountOutcome(CreateSourceAccountResult Result, Guid? AccountId);
