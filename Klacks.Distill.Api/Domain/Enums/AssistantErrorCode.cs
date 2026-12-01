// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// The reason an assistant turn did not run or did not finish, as a code the client can translate. A code is all the client ever
/// learns: never the text of an exception, a provider answer or a message. Before the stream starts InvalidRequest, TurnRunning and
/// NoModel are answered with a status code; after it starts every code arrives as an error event.
/// </summary>
public enum AssistantErrorCode
{
    NoModel,
    BudgetUsedUp,
    TurnRunning,
    ProviderFailed,
    ProviderRateLimited,
    TooManyRounds,
    InvalidRequest,
    PseudonymRefused,
    Internal,
}
