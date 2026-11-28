// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// What became of the conditional write of a Telegram renewal: <see cref="Written"/> (the account holds the new session, also when the
/// write threw after it committed), <see cref="NotWritten"/> (the account no longer held the secret the write was conditional on), or
/// <see cref="Unknown"/> (the write threw and the read that should tell the two apart threw too: either session may be the stored one).
/// </summary>
public enum TelegramRenewalWrite
{
    Written = 0,
    NotWritten = 1,
    Unknown = 2,
}
