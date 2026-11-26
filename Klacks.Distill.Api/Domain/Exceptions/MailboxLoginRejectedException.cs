// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Exceptions;

/// <summary>
/// The mail server refused the login with an access token. Carries neither the server reply nor the token and has no inner
/// exception, so it can be logged by type name and stored as the last error of an account. A refused password keeps the original
/// exception of the mail library.
/// </summary>
public sealed class MailboxLoginRejectedException() : Exception("The mail server rejected the access token");
