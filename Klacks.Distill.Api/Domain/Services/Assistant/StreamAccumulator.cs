// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Accumulates streamed text content and tool-call deltas of one provider call. Ported from Klacks.Api; logs lengths only.
/// @param logger - Optional logger that reports tool arguments which are not valid JSON (by length, never by content)
/// </summary>

using System.Text;
using System.Text.Json;
using Klacks.Distill.Api.Domain.Logging;
using Klacks.Distill.Api.Domain.Services.Assistant.Providers;

namespace Klacks.Distill.Api.Domain.Services.Assistant;

public class StreamAccumulator(ILogger? logger = null)
{
    private readonly StringBuilder _contentBuffer = new();
    private readonly Dictionary<int, (StringBuilder Name, StringBuilder Arguments)> _toolCalls = new();
    private readonly List<LLMFunctionCall> _finalizedCalls = new();

    public string AccumulatedContent => _contentBuffer.ToString();

    public IReadOnlyList<LLMFunctionCall> FunctionCalls => _finalizedCalls;

    public bool HasFunctionCalls => _finalizedCalls.Count > 0;

    public void AppendContent(string text)
    {
        _contentBuffer.Append(text);
    }

    public void AppendToolCallDelta(int index, string? name, string? arguments)
    {
        if (!_toolCalls.TryGetValue(index, out var buffers))
        {
            buffers = (new StringBuilder(), new StringBuilder());
            _toolCalls[index] = buffers;
        }

        if (!string.IsNullOrEmpty(name))
        {
            buffers.Name.Append(name);
        }

        if (!string.IsNullOrEmpty(arguments))
        {
            buffers.Arguments.Append(arguments);
        }
    }

    public void FinalizeFunctionCalls()
    {
        foreach (var (_, (nameBuf, argsBuf)) in _toolCalls.OrderBy(entry => entry.Key))
        {
            var functionName = nameBuf.ToString();
            if (string.IsNullOrEmpty(functionName))
            {
                continue;
            }

            var argsString = argsBuf.ToString();
            Dictionary<string, object> parameters;

            try
            {
                parameters = string.IsNullOrEmpty(argsString)
                    ? new Dictionary<string, object>()
                    : JsonSerializer.Deserialize<Dictionary<string, object>>(
                          argsString,
                          new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                      ?? new Dictionary<string, object>();
            }
            catch (JsonException)
            {
                logger?.LogWarning(
                    "A tool call carried arguments that are not valid JSON (name length {NameLength}, arguments length {ArgumentsLength}); empty parameters are used",
                    functionName.LengthForLog(), argsString.LengthForLog());
                parameters = new Dictionary<string, object>();
            }

            _finalizedCalls.Add(new LLMFunctionCall
            {
                FunctionName = functionName,
                Parameters = parameters,
            });
        }
    }
}
