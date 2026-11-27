// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.RegularExpressions;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Infrastructure.Slack;

/// <summary>
/// Replaces Slack's markup in a message text before the text is used (prompt or preview), without any call to Slack: a user mention
/// becomes "@" and the display name already in the name cache, otherwise <see cref="SomeoneToken"/>; a channel link becomes "#" and its
/// cleaned name, or <see cref="ChannelToken"/> without one; <c>here</c>, <c>channel</c> and <c>everyone</c> become their "@" words; any
/// other special mention its cleaned label or <see cref="GroupToken"/>; a link "label (address)" or the bare address. Anything else in
/// angle brackets becomes its cleaned label, or nothing. No raw user or channel id survives. The tokens are neutral, not words of a
/// language.
/// </summary>
internal static partial class SlackMarkup
{
    internal const string SomeoneToken = "@someone";
    internal const string ChannelToken = "#channel";
    internal const string GroupToken = "@group";

    private const char UserPrefix = '@';
    private const char ChannelPrefix = '#';
    private const char SpecialPrefix = '!';
    private const char LabelSeparator = '|';
    private const string HereKeyword = "here";
    private const string ChannelKeyword = "channel";
    private const string EveryoneKeyword = "everyone";
    private const string LinkFormat = "{0} ({1})";

    private static readonly string[] LinkSchemes = ["https://", "http://", "mailto:"];

    /// <param name="text">The message text as Slack sent it</param>
    /// <param name="cachedNameOf">The display name of a user id when it is already known (cache only), otherwise null</param>
    internal static string Render(string text, Func<string, string?> cachedNameOf) =>
        string.IsNullOrEmpty(text) ? text : Markup().Replace(text, match => Replace(match.Groups["inner"].Value, cachedNameOf));

    private static string Replace(string inner, Func<string, string?> cachedNameOf)
    {
        var separator = inner.IndexOf(LabelSeparator);
        var target = separator < 0 ? inner : inner[..separator];
        var label = separator < 0 ? string.Empty : Clean(inner[(separator + 1)..]);

        if (target.StartsWith(UserPrefix))
        {
            var name = Clean(cachedNameOf(target[1..]));
            return name.Length > 0 ? UserPrefix + name : SomeoneToken;
        }

        if (target.StartsWith(ChannelPrefix))
        {
            return label.Length > 0 ? ChannelPrefix + label : ChannelToken;
        }

        if (target.StartsWith(SpecialPrefix))
        {
            return target[1..] switch
            {
                HereKeyword => UserPrefix + HereKeyword,
                ChannelKeyword => UserPrefix + ChannelKeyword,
                EveryoneKeyword => UserPrefix + EveryoneKeyword,
                _ => label.Length > 0 ? label : GroupToken,
            };
        }

        if (LinkSchemes.Any(scheme => target.StartsWith(scheme, StringComparison.OrdinalIgnoreCase)))
        {
            return label.Length > 0 ? string.Format(CultureInfo.InvariantCulture, LinkFormat, label, target) : target;
        }

        return label;
    }

    private static string Clean(string? value) => TextSanitizer.CleanName(value, SlackDefaults.MaxNameChars);

    [GeneratedRegex("<(?<inner>[^<>]*)>")]
    private static partial Regex Markup();
}
