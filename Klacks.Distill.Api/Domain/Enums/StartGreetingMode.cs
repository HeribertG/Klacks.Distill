// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// What the start greeting of the assistant may do, as the owner chose it in the settings: <see cref="Off"/> shows none,
/// <see cref="TemplateOnly"/> only the fixed template of the UI, <see cref="Model"/> lets the model word it (the default). Stored as
/// its number: never reorder or renumber.
/// </summary>
public enum StartGreetingMode : short
{
    Off = 0,
    TemplateOnly = 1,
    Model = 2,
}
