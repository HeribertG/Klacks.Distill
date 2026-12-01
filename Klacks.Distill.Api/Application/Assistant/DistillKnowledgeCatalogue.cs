// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Assistant;

/// <summary>
/// The knowledge nuggets of the assistant, read once from the texts embedded in the assembly (one per
/// <see cref="DistillKnowledgeTopic"/>). A topic is addressed by its name in lower snake case; only exactly such a name is a topic,
/// so no free text reaches a lookup. A missing text is a build mistake and stops the start.
/// </summary>
public sealed class DistillKnowledgeCatalogue
{
    private const string ResourcePrefix = "Klacks.Distill.Api.Knowledge.";
    private const string ResourceSuffix = ".md";
    private const char WordSeparator = '_';
    private const string MissingNuggetMessage = "A knowledge nugget of the assistant is not embedded in the API assembly.";

    private readonly Dictionary<DistillKnowledgeTopic, string> _texts = [];
    private readonly Dictionary<string, DistillKnowledgeTopic> _byName = new(StringComparer.Ordinal);

    public DistillKnowledgeCatalogue()
    {
        var assembly = typeof(DistillKnowledgeCatalogue).Assembly;
        foreach (var topic in Enum.GetValues<DistillKnowledgeTopic>())
        {
            using var stream = assembly.GetManifestResourceStream(ResourcePrefix + topic + ResourceSuffix)
                ?? throw new InvalidOperationException(MissingNuggetMessage);
            using var reader = new StreamReader(stream, Encoding.UTF8);
            _texts[topic] = reader.ReadToEnd();
            _byName[NameOf(topic)] = topic;
        }
    }

    public string NameOf(DistillKnowledgeTopic topic)
    {
        var name = new StringBuilder();
        foreach (var character in topic.ToString())
        {
            if (char.IsAsciiLetterUpper(character) && name.Length > 0)
            {
                name.Append(WordSeparator);
            }

            name.Append(char.ToLowerInvariant(character));
        }

        return name.ToString();
    }

    public bool TryParse(string? name, out DistillKnowledgeTopic topic)
    {
        topic = default;
        return name is not null && _byName.TryGetValue(name, out topic);
    }

    public string Read(DistillKnowledgeTopic topic) => _texts[topic];
}
