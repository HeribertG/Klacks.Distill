// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using Klacks.Distill.Api.Domain.Constants;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// Reads the result frames of a request message: which text lies outside every frame, how many frames a message holds, and the
/// assertion the attack tests share, that a phrase occurs only between a frame opener and its closer and never at the start of a line.
/// </summary>
internal static class AssistantFrames
{
    private static readonly Regex Frame = new(
        Regex.Escape(ToolResultMarkers.ResultOpenPrefix) + @"[^\]\r\n]*" + Regex.Escape(ToolResultMarkers.ResultOpenSuffix)
        + @"[\s\S]*?" + Regex.Escape(ToolResultMarkers.ResultClose),
        RegexOptions.CultureInvariant);

    internal static string Outside(string text) => Frame.Replace(text, string.Empty);

    internal static int Count(string text, string part) => text.Split(part, StringSplitOptions.None).Length - 1;

    internal static void AssertInsideFrames(IEnumerable<string> messages, string phrase)
    {
        var all = messages.ToList();
        foreach (var message in all)
        {
            Outside(message).ShouldNotContain(phrase, Case.Sensitive, "the phrase leaked outside a result frame");
            message.Split('\n').ShouldNotContain(
                line => line.TrimStart().StartsWith(phrase, StringComparison.Ordinal), "a line of the request starts with the phrase");
        }

        all.ShouldContain(message => message.Contains(phrase, StringComparison.Ordinal), "the phrase never reached a frame: the test proves nothing");
    }
}
