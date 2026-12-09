// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.Json.Serialization;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.SetupPlaybooks;

/// <summary>
/// The setup playbooks, read once from the files embedded in the assembly. Every member of a file is required: an unknown member, a
/// missing one, a null text or a number in place of an enum name fails the reading and names the file. The catalogue is built at its
/// first use and in <c>SetupPlaybookCatalogueGuardTests</c>, so a broken playbook fails the tests before it ships.
/// </summary>
public sealed class SetupPlaybookCatalogue
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
        Converters = { new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: false) },
    };

    private readonly Dictionary<string, SetupPlaybook> _byKey = new(StringComparer.Ordinal);

    public SetupPlaybookCatalogue()
    {
        var assembly = typeof(SetupPlaybookCatalogue).Assembly;
        var names = assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith(SetupPlaybookKeys.ResourcePrefix, StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)
            .ToList();
        ResourceKeys = names.Select(name => name[SetupPlaybookKeys.ResourcePrefix.Length..^SetupPlaybookKeys.ResourceSuffix.Length]).ToList();
        foreach (var name in names)
        {
            using var stream = assembly.GetManifestResourceStream(name)
                ?? throw new InvalidOperationException($"The playbook '{name}' cannot be read.");
            var playbook = Read(stream, name);
            if (!_byKey.TryAdd(playbook.Key, playbook))
            {
                throw new InvalidOperationException($"The playbook key '{playbook.Key}' is used twice.");
            }
        }

        All = [.. _byKey.Values];
    }

    public IReadOnlyList<SetupPlaybook> All { get; }

    public IReadOnlyList<string> ResourceKeys { get; }

    public SetupPlaybook? Find(string? key) => key is not null && _byKey.TryGetValue(key, out var playbook) ? playbook : null;

    public SetupPlaybook Get(string key) => Find(key) ?? throw new InvalidOperationException($"There is no playbook '{key}'.");

    public SetupPlaybook DefaultOf(SourceKind kind) => All.Single(playbook => playbook.Kind == kind && playbook.Provider is null);

    public IReadOnlyList<SetupPlaybook> PickableOf(SourceKind kind) =>
        [.. All.Where(playbook => playbook.Kind == kind && playbook.Pickable)];

    public IReadOnlyList<SetupPlaybook> OfferedTo(SetupPlaybookRun run) =>
        run.Playbook.Provider is null && run.StepIndex > 0 && !run.Finished ? PickableOf(run.Playbook.Kind) : [];

    internal static SetupPlaybook Read(Stream stream, string name)
    {
        try
        {
            return JsonSerializer.Deserialize<SetupPlaybook>(stream, Json)
                ?? throw new InvalidOperationException($"The playbook '{name}' is empty.");
        }
        catch (JsonException exception)
        {
            throw new InvalidOperationException($"The playbook '{name}' cannot be read: {exception.Message}", exception);
        }
    }
}
