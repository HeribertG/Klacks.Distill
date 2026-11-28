// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <param name="Removed">False when no account has this id</param>
/// <param name="RemoteLogout">For a Telegram account whether its session was ended at Telegram first</param>
public sealed record DeleteSourceAccountOutcome(bool Removed, RemoteLogoutResult RemoteLogout);
