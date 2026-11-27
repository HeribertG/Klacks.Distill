// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Application.Interfaces;

namespace Klacks.Distill.Api.Infrastructure.Slack;

/// <summary>
/// Reads the manifest from the resource embedded in the API assembly, once. A missing resource is a build mistake and throws.
/// </summary>
public sealed class EmbeddedSlackAppManifestSource : ISlackAppManifestSource
{
    internal const string ResourceName = "Klacks.Distill.Api.SlackAppManifest.yaml";

    private const string MissingResourceMessage = "The Slack app manifest is not embedded in the API assembly.";

    private static readonly Lazy<string> Manifest = new(Load);

    public string Read() => Manifest.Value;

    private static string Load()
    {
        using var stream = typeof(EmbeddedSlackAppManifestSource).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException(MissingResourceMessage);
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }
}
