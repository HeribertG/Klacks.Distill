// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// What one start greeting request to the model carried, copied when it was made.
/// </summary>
/// <param name="Message">The message with the facts</param>
/// <param name="SystemPrompt">The fixed system text</param>
/// <param name="ThinkingBudget">The thinking budget; 0 switches thinking off</param>
/// <param name="MaxTokens">The output limit</param>
/// <param name="Temperature">The sampling temperature</param>
/// <param name="Stream">Whether the call asked for a stream</param>
/// <param name="HistoryCount">How many history messages it carried</param>
/// <param name="FunctionCount">How many skills it offered</param>
internal sealed record GreetingRecordedRequest(
    string Message, string SystemPrompt, int? ThinkingBudget, int MaxTokens, double Temperature, bool Stream, int HistoryCount, int FunctionCount);
