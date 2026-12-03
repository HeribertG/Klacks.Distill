// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Assistant.Greeting;

/// <summary>
/// Where the text of a greeting comes from: the <see cref="Model"/> worded it, or the UI builds it from a fixed
/// <see cref="Template"/> out of the daypart, the kind and the facts.
/// </summary>
public enum StartGreetingSource
{
    Model,
    Template,
}
