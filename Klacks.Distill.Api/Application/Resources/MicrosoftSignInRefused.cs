// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The body of a complete answer that needs a kind to be told apart from another answer with the same status: Distill's own kind,
/// never Microsoft's text.
/// </summary>
/// <param name="Kind">The result kind, sent as its name</param>
public sealed record MicrosoftSignInRefused(CompleteMicrosoftSignInResult Kind);
