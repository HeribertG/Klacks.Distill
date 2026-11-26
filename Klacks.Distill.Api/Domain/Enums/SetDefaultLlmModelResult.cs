// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

public enum SetDefaultLlmModelResult
{
    Done = 0,
    UnknownModel = 1,
    ProviderNotReady = 2,
}
