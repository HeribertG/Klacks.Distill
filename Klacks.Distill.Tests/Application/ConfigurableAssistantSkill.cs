// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Skills;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// A read-only skill double that states its MCP exposure and runs what the test gave it, with the cancellation token of the call, so a
/// test can block it, delay it or make it throw. It records how many calls started and the largest number running at once.
/// </summary>
/// <param name="name">The skill name</param>
/// <param name="exposure">What the skill declares for MCP</param>
/// <param name="run">Runs the skill</param>
/// <param name="parameters">The declared parameters; none when omitted</param>
internal class ConfigurableAssistantSkill(
    string name,
    McpExposure exposure,
    Func<IReadOnlyDictionary<string, object?>, CancellationToken, Task<SkillResult>> run,
    IReadOnlyList<SkillParameter>? parameters = null) : IAssistantSkill
{
    private int _running;
    private int _highestRunning;
    private int _started;

    internal int Started => Volatile.Read(ref _started);

    internal int HighestRunning => Volatile.Read(ref _highestRunning);

    public string Name => name;

    public string Description => "A configurable skill.";

    public IReadOnlyList<SkillParameter> Parameters => parameters ?? [];

    public virtual bool IsReadOnly => true;

    public McpExposure McpExposure => exposure;

    public async Task<SkillResult> ExecuteAsync(IReadOnlyDictionary<string, object?> arguments, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _started);
        var running = Interlocked.Increment(ref _running);
        InterlockedMax(ref _highestRunning, running);
        try
        {
            return await run(arguments, cancellationToken);
        }
        finally
        {
            Interlocked.Decrement(ref _running);
        }
    }

    private static void InterlockedMax(ref int target, int value)
    {
        int seen;
        do
        {
            seen = Volatile.Read(ref target);
        }
        while (value > seen && Interlocked.CompareExchange(ref target, value, seen) != seen);
    }
}
