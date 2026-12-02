// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// What a trigger text in a skill result makes <see cref="WriterFakeProvider"/> do.
/// </summary>
/// <param name="Trigger">The text that, found in a list result, starts the rule</param>
/// <param name="Skill">The skill the fake then calls</param>
/// <param name="Arguments">The JSON arguments of the call, built from the note ids found in the result</param>
/// <param name="Text">What the fake writes before the call, or null</param>
internal sealed record WriterRule(string Trigger, string Skill, Func<IReadOnlyList<Guid>, string> Arguments, string? Text = null);
