// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Walks a structure value by value, so the text rules meet exactly the strings and nothing else. Walk builds a JSON tree from a CLR
/// object (records, lists, dictionaries, JSON nodes and elements): every string goes through the given function, together with the name
/// of the property it belongs to (camel case; the name of the list for the items of a list; null at the top), while numbers,
/// booleans, ids, dates and enums keep their kind and never meet a text rule (an id with a long digit run is not a reference number,
/// an enum name is not a sender name). Property names are written in camel case, dictionary keys as they are. RestoreArguments puts
/// the real values back into the arguments of a tool call, strings at any depth, and reports when one carries a canonical token this
/// turn never minted.
/// @param raw - The structure to walk
/// @param onString - What happens to every string value, given the property name it belongs to and the string
/// </summary>

using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;

public static class PseudonymValueWalker
{
    private const int MaxDepth = 24;
    private const string DepthError = "The structure is nested too deeply to be pseudonymised.";

    public static JsonNode? Walk(object? raw, Func<string, string> onString) =>
        WalkValue(raw, (_, text) => onString(text), null, 0);

    public static JsonNode? Walk(object? raw, Func<string?, string, string> onString) => WalkValue(raw, onString, null, 0);

    public static IReadOnlyDictionary<string, object?> RestoreArguments(
        IReadOnlyDictionary<string, object?> arguments, PseudonymMap map, out bool refused)
    {
        var unknown = 0;
        string Restore(string? name, string text)
        {
            var restored = PseudonymRestorer.RestoreText(text, map, out var count);
            unknown += count;
            return restored;
        }

        var result = new Dictionary<string, object?>(arguments.Count, StringComparer.Ordinal);
        foreach (var (name, value) in arguments)
        {
            result[name] = RestoreValue(value, Restore);
        }

        refused = unknown > 0;
        return result;
    }

    private static object? RestoreValue(object? value, Func<string?, string, string> restore) => value switch
    {
        string text => restore(null, text),
        JsonElement { ValueKind: JsonValueKind.String } element => restore(null, element.GetString() ?? string.Empty),
        JsonElement { ValueKind: JsonValueKind.Object or JsonValueKind.Array } element =>
            JsonSerializer.SerializeToElement(WalkValue(element, restore, null, 0)),
        JsonElement element => element,
        JsonNode node => WalkValue(node, restore, null, 0),
        IDictionary or IEnumerable and not string => JsonSerializer.SerializeToElement(WalkValue(value, restore, null, 0)),
        _ => value,
    };

    private static JsonNode? WalkValue(object? raw, Func<string?, string, string> onString, string? name, int depth)
    {
        if (depth > MaxDepth)
        {
            throw new InvalidOperationException(DepthError);
        }

        switch (raw)
        {
            case null:
                return null;
            case string text:
                return JsonValue.Create(onString(name, text));
            case JsonNode node:
                return WalkNode(node, onString, name, depth);
            case JsonElement element:
                return WalkElement(element, onString, name, depth);
            case Enum enumeration:
                return JsonValue.Create(enumeration.ToString());
            case IDictionary dictionary:
                return WalkDictionary(dictionary, onString, depth);
            case IEnumerable sequence:
                return WalkSequence(sequence, onString, name, depth);
        }

        var type = raw.GetType();
        return IsScalar(type) ? JsonSerializer.SerializeToNode(raw, type) : WalkObject(raw, type, onString, depth);
    }

    private static JsonNode? WalkNode(JsonNode node, Func<string?, string, string> onString, string? name, int depth)
    {
        switch (node)
        {
            case JsonObject jsonObject:
                var copy = new JsonObject();
                foreach (var (childName, child) in jsonObject)
                {
                    copy[childName] = child is null ? null : WalkNode(child, onString, childName, depth + 1);
                }

                return copy;
            case JsonArray jsonArray:
                var items = new JsonArray();
                foreach (var child in jsonArray)
                {
                    items.Add(child is null ? null : WalkNode(child, onString, name, depth + 1));
                }

                return items;
            case JsonValue value when value.TryGetValue<string>(out var text):
                return JsonValue.Create(onString(name, text));
            default:
                return node.DeepClone();
        }
    }

    private static JsonNode? WalkElement(JsonElement element, Func<string?, string, string> onString, string? name, int depth)
    {
        if (depth > MaxDepth)
        {
            throw new InvalidOperationException(DepthError);
        }

        switch (element.ValueKind)
        {
            case JsonValueKind.String:
                return JsonValue.Create(onString(name, element.GetString() ?? string.Empty));
            case JsonValueKind.Object:
                var jsonObject = new JsonObject();
                foreach (var property in element.EnumerateObject())
                {
                    jsonObject[property.Name] = WalkElement(property.Value, onString, property.Name, depth + 1);
                }

                return jsonObject;
            case JsonValueKind.Array:
                var items = new JsonArray();
                foreach (var child in element.EnumerateArray())
                {
                    items.Add(WalkElement(child, onString, name, depth + 1));
                }

                return items;
            case JsonValueKind.Null:
            case JsonValueKind.Undefined:
                return null;
            default:
                return JsonNode.Parse(element.GetRawText());
        }
    }

    private static JsonObject WalkDictionary(IDictionary dictionary, Func<string?, string, string> onString, int depth)
    {
        var jsonObject = new JsonObject();
        foreach (DictionaryEntry entry in dictionary)
        {
            var key = Convert.ToString(entry.Key, CultureInfo.InvariantCulture) ?? string.Empty;
            jsonObject[key] = WalkValue(entry.Value, onString, key, depth + 1);
        }

        return jsonObject;
    }

    private static JsonArray WalkSequence(IEnumerable sequence, Func<string?, string, string> onString, string? name, int depth)
    {
        var items = new JsonArray();
        foreach (var item in sequence)
        {
            items.Add(WalkValue(item, onString, name, depth + 1));
        }

        return items;
    }

    private static JsonObject WalkObject(object raw, Type type, Func<string?, string, string> onString, int depth)
    {
        var jsonObject = new JsonObject();
        foreach (var property in type.GetProperties(BindingFlags.Instance | BindingFlags.Public))
        {
            if (!property.CanRead || property.GetIndexParameters().Length > 0 || property.IsDefined(typeof(JsonIgnoreAttribute)))
            {
                continue;
            }

            var propertyName = JsonNamingPolicy.CamelCase.ConvertName(property.Name);
            jsonObject[propertyName] = WalkValue(property.GetValue(raw), onString, propertyName, depth + 1);
        }

        return jsonObject;
    }

    private static bool IsScalar(Type type) =>
        type.IsPrimitive || type == typeof(decimal) || type == typeof(Guid) || type == typeof(DateTime) || type == typeof(DateTimeOffset)
        || type == typeof(DateOnly) || type == typeof(TimeOnly) || type == typeof(TimeSpan);
}
