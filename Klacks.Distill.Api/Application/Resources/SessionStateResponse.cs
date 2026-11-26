// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// What the sign-in page needs before anything else: whether an owner exists and whether this request carries a valid session.
/// </summary>
/// <param name="State">Setup still open, signed out or signed in</param>
/// <param name="PasswordMinLength">Shortest allowed owner password</param>
/// <param name="PasswordMaxLength">Longest allowed owner password</param>
public sealed record SessionStateResponse(SessionState State, int PasswordMinLength, int PasswordMaxLength);
