// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

public enum UpdateSpeechSettingsResult
{
    Updated = 0,
    InvalidAddress = 1,
    AddressRequired = 2,
    ReplyVoiceNotAllowed = 3,
}
