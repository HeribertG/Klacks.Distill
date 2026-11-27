// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

public enum ChangeSourceAccountPasswordResult
{
    Changed = 0,
    UnknownAccount = 1,
    NotPasswordAccount = 2,
}
