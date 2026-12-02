// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// What started an executed action. The numbers are stored in the audit table and never change.
/// </summary>
public enum AssistantActionOrigin
{
    Direct = 1,
    ConfirmIcon = 2,
    ConfirmMessage = 3,
    Undo = 4,
}
