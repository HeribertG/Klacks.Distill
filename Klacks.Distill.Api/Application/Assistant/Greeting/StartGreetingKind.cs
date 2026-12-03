// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Assistant.Greeting;

/// <summary>
/// Which of the two greetings of an installation day this one is: <see cref="Full"/> is the first of the day (with facts), every
/// further one is <see cref="Short"/> (a template without facts, never a model).
/// </summary>
public enum StartGreetingKind
{
    Full,
    Short,
}
