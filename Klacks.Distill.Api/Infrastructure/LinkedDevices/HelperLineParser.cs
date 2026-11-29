// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices;

/// <summary>
/// Parses helper lines (contract sections 4 and 5). <see cref="Parse"/> reads the JSON object and its type; each <c>TryRead…</c>
/// method reads one type into Distill's own shape and returns null, or a <see cref="HelperLineFault"/> with a fixed code and the
/// field name. Unknown fields are ignored. Times must be UTC with a trailing <c>Z</c>. A <c>message</c> keeps its sequence number
/// even when another field is wrong, so the caller can nack it; the shape rules here are the contract's, and the semantic rules are
/// applied afterwards by <see cref="LinkedDeviceMessageRules"/>. Nothing of a value ever reaches a fault.
/// </summary>
public static class HelperLineParser
{
    private const char UtcDesignator = 'Z';
    private const char DateTimeSeparator = 'T';
    private const int VersionPartCount = 2;
    private const int PhoneLastDigitCount = 2;
    private const string GroupKind = "group";
    private const string DirectKind = "direct";

    private const string ContractField = "contract";
    private const string NetworkField = "network";
    private const string HelperVersionField = "helperVersion";
    private const string BuiltUtcField = "builtUtc";
    private const string StateField = "state";
    private const string UntilField = "until";
    private const string SelfField = "self";
    private const string DisplayField = "display";
    private const string DataField = "data";
    private const string ExpiresUtcField = "expiresUtc";
    private const string ReasonField = "reason";
    private const string SeqField = "seq";
    private const string ExternalIdField = "externalId";
    private const string ChatField = "chat";
    private const string SenderField = "sender";
    private const string KeyField = "key";
    private const string KindField = "kind";
    private const string LabelField = "label";
    private const string NameField = "name";
    private const string IsBotField = "isBot";
    private const string ContextField = "context";
    private const string SentUtcField = "sentUtc";
    private const string ServerUtcField = "serverUtc";
    private const string FlagsField = "flags";
    private const string DisappearingField = "disappearing";
    private const string ViewOnceField = "viewOnce";
    private const string RestrictedField = "restricted";
    private const string FromMeField = "fromMe";
    private const string ContentKindField = "contentKind";
    private const string PreviewSourceField = "previewSource";
    private const string CountField = "count";
    private const string CompletedField = "completed";
    private const string ConnectedField = "connected";
    private const string LastServerTrafficUtcField = "lastServerTrafficUtc";
    private const string ConfirmedField = "confirmed";
    private const string CodeField = "code";
    private const string PhoneLast2Field = "phoneLast2";

    private static readonly Dictionary<string, HelperNetworkState> States = new(StringComparer.Ordinal)
    {
        ["notLinked"] = HelperNetworkState.NotLinked, ["linking"] = HelperNetworkState.Linking, ["idle"] = HelperNetworkState.Idle,
        ["connecting"] = HelperNetworkState.Connecting, ["connected"] = HelperNetworkState.Connected,
        ["outdated"] = HelperNetworkState.Outdated, ["loggedOut"] = HelperNetworkState.LoggedOut,
        ["tempBanned"] = HelperNetworkState.TempBanned, ["keysInUse"] = HelperNetworkState.KeysInUse,
        ["primaryIdle"] = HelperNetworkState.PrimaryIdle, ["unreachable"] = HelperNetworkState.Unreachable,
    };

    private static readonly Dictionary<string, ChatContext> Contexts = new(StringComparer.Ordinal)
    {
        ["directMessage"] = ChatContext.DirectMessage, ["mention"] = ChatContext.Mention, ["reply"] = ChatContext.Reply,
    };

    private static readonly Dictionary<string, string?> ContentLabels = new(StringComparer.Ordinal)
    {
        ["text"] = null, ["photo"] = NotifyPreviewLabels.Photo, ["video"] = NotifyPreviewLabels.Video, ["voice"] = NotifyPreviewLabels.Voice,
        ["file"] = NotifyPreviewLabels.File, ["sticker"] = NotifyPreviewLabels.Sticker, ["poll"] = NotifyPreviewLabels.Poll,
        ["location"] = NotifyPreviewLabels.Location, ["other"] = NotifyPreviewLabels.Other,
    };

    private static readonly HashSet<string> LinkFailures =
        new(["expired", "cancelled", "businessAccount", "alreadyLinked", "networkRefused", "outdated"], StringComparer.Ordinal);

    private static readonly HashSet<string> ErrorCodes =
        new(["unknownCommand", "badCommand", "notStarted", "storeLocked", "storeUnreadable", "storeModeTooWide", "internal"], StringComparer.Ordinal);

    public static HelperLineFault? Parse(string text, out HelperLine? line)
    {
        line = null;
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(text);
        }
        catch (JsonException)
        {
            return new HelperLineFault(HelperFaultCodes.NotJson, string.Empty);
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return new HelperLineFault(HelperFaultCodes.NotJson, string.Empty);
            }

            if (!root.TryGetProperty(HelperContract.TypeField, out var type))
            {
                return new HelperLineFault(HelperFaultCodes.MissingField, HelperContract.TypeField);
            }

            if (type.ValueKind != JsonValueKind.String)
            {
                return new HelperLineFault(HelperFaultCodes.BadField, HelperContract.TypeField);
            }

            var name = type.GetString()!;
            if (!HelperContract.HelperToDistillTypes.Contains(name))
            {
                return new HelperLineFault(HelperFaultCodes.UnknownType, HelperContract.TypeField);
            }

            line = new HelperLine(name, root.Clone());
            return null;
        }
    }

    public static HelperLineFault? TryReadHello(HelperLine line, out HelperHello? hello)
    {
        hello = null;
        var root = line.Root;
        if (Text(root, ContractField, out var contract) is { } contractFault)
        {
            return contractFault;
        }

        var parts = contract.Split(HelperContract.VersionSeparator);
        if (parts.Length != VersionPartCount
            || !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var major)
            || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var minor))
        {
            return new HelperLineFault(HelperFaultCodes.BadField, ContractField);
        }

        if (Text(root, NetworkField, out var networkText) is { } networkFault)
        {
            return networkFault;
        }

        if (!LinkedDeviceNetworks.TryParseWire(networkText, out var network))
        {
            return new HelperLineFault(HelperFaultCodes.BadField, NetworkField);
        }

        if (Text(root, HelperVersionField, out var version) is { } versionFault)
        {
            return versionFault;
        }

        if (Utc(root, BuiltUtcField, required: true, out var built) is { } builtFault)
        {
            return builtFault;
        }

        hello = new HelperHello(major, minor, network, version, built!.Value);
        return null;
    }

    public static HelperLineFault? TryReadState(HelperLine line, out HelperStateReport? report)
    {
        report = null;
        var root = line.Root;
        if (Text(root, StateField, out var stateText) is { } stateFault)
        {
            return stateFault;
        }

        if (!States.TryGetValue(stateText, out var state))
        {
            return new HelperLineFault(HelperFaultCodes.BadField, StateField);
        }

        if (Utc(root, UntilField, required: false, out var until) is { } untilFault)
        {
            return untilFault;
        }

        LinkedDeviceSelf? self = null;
        if (root.TryGetProperty(SelfField, out var selfElement) && ReadSelf(selfElement, out self) is { } selfFault)
        {
            return selfFault;
        }

        report = new HelperStateReport(state, until, self);
        return null;
    }

    public static HelperLineFault? TryReadLinkStep(HelperLine line, out HelperLinkStep? step)
    {
        step = null;
        var root = line.Root;
        if (Text(root, DisplayField, out var display) is { } displayFault)
        {
            return displayFault;
        }

        if (display is not (HelperContract.MethodQr or HelperContract.MethodCode))
        {
            return new HelperLineFault(HelperFaultCodes.BadField, DisplayField);
        }

        if (Text(root, DataField, out var data) is { } dataFault)
        {
            return dataFault;
        }

        if (Utc(root, ExpiresUtcField, required: true, out var expires) is { } expiresFault)
        {
            return expiresFault;
        }

        step = new HelperLinkStep(display == HelperContract.MethodCode, data, expires!.Value);
        return null;
    }

    public static HelperLineFault? TryReadLinked(HelperLine line, out LinkedDeviceSelf? self)
    {
        self = null;
        return line.Root.TryGetProperty(SelfField, out var element)
            ? ReadSelf(element, out self)
            : new HelperLineFault(HelperFaultCodes.MissingField, SelfField);
    }

    public static HelperLineFault? TryReadLinkFailed(HelperLine line, out string? reason)
    {
        reason = null;
        if (Text(line.Root, ReasonField, out var value) is { } fault)
        {
            return fault;
        }

        if (!LinkFailures.Contains(value))
        {
            return new HelperLineFault(HelperFaultCodes.BadField, ReasonField);
        }

        reason = value;
        return null;
    }

    public static HelperLineFault? TryReadMessage(HelperLine line, out LinkedDeviceMessage? message, out long seq)
    {
        message = null;
        seq = 0;
        var root = line.Root;
        if (!root.TryGetProperty(SeqField, out var seqElement))
        {
            return new HelperLineFault(HelperFaultCodes.MissingField, SeqField);
        }

        if (seqElement.ValueKind != JsonValueKind.Number || !seqElement.TryGetInt64(out seq) || seq < 1)
        {
            seq = 0;
            return new HelperLineFault(HelperFaultCodes.BadField, SeqField);
        }

        if (Text(root, ExternalIdField, out var externalId) is { } idFault)
        {
            return idFault;
        }

        if (externalId.Length > FieldLimits.ExternalIdLength
            || (!LinkedDeviceMessageId.IsValid(HelperNetwork.WhatsApp, externalId) && !LinkedDeviceMessageId.IsValid(HelperNetwork.Signal, externalId)))
        {
            return new HelperLineFault(HelperFaultCodes.BadField, ExternalIdField);
        }

        if (!root.TryGetProperty(ChatField, out var chat) || chat.ValueKind != JsonValueKind.Object)
        {
            return new HelperLineFault(HelperFaultCodes.MissingField, ChatField);
        }

        if (Text(chat, KeyField, out var chatKey) is not null || Text(chat, KindField, out var chatKind) is not null)
        {
            return new HelperLineFault(HelperFaultCodes.BadField, ChatField);
        }

        if (chatKind is not (DirectKind or GroupKind))
        {
            return new HelperLineFault(HelperFaultCodes.BadField, ChatField);
        }

        var chatLabel = OptionalText(chat, LabelField);
        if (!root.TryGetProperty(SenderField, out var sender) || sender.ValueKind != JsonValueKind.Object)
        {
            return new HelperLineFault(HelperFaultCodes.MissingField, SenderField);
        }

        if (Text(sender, KeyField, out var senderKey) is not null || Bool(sender, IsBotField, out var isBot) is not null)
        {
            return new HelperLineFault(HelperFaultCodes.BadField, SenderField);
        }

        var senderName = OptionalText(sender, NameField);
        if (Text(root, ContextField, out var contextText) is { } contextFault)
        {
            return contextFault;
        }

        if (!Contexts.TryGetValue(contextText, out var context))
        {
            return new HelperLineFault(HelperFaultCodes.BadField, ContextField);
        }

        if (Utc(root, SentUtcField, required: true, out var sent) is { } sentFault)
        {
            return sentFault;
        }

        if (Utc(root, ServerUtcField, required: true, out var server) is { } serverFault)
        {
            return serverFault;
        }

        if (!root.TryGetProperty(FlagsField, out var flags) || flags.ValueKind != JsonValueKind.Object)
        {
            return new HelperLineFault(HelperFaultCodes.MissingField, FlagsField);
        }

        if (Bool(flags, DisappearingField, out var disappearing) is not null || Bool(flags, ViewOnceField, out var viewOnce) is not null
            || Bool(flags, RestrictedField, out var restricted) is not null || Bool(flags, FromMeField, out var fromMe) is not null)
        {
            return new HelperLineFault(HelperFaultCodes.BadField, FlagsField);
        }

        if (Text(root, ContentKindField, out var contentKind) is { } kindFault)
        {
            return kindFault;
        }

        if (!ContentLabels.TryGetValue(contentKind, out var label))
        {
            return new HelperLineFault(HelperFaultCodes.BadField, ContentKindField);
        }

        message = new LinkedDeviceMessage(
            seq, externalId, chatKey, chatKind == GroupKind, chatLabel, senderKey, senderName, isBot, context,
            LinkedDeviceMessageRules.ReceivedUtcOf(sent!.Value, server!.Value), disappearing, viewOnce, restricted, fromMe, label,
            root.TryGetProperty(PreviewSourceField, out var preview) && preview.ValueKind == JsonValueKind.String ? preview.GetString() : null);
        return null;
    }

    public static HelperLineFault? TryReadRevoked(HelperLine line, out string? externalId)
    {
        externalId = null;
        if (Text(line.Root, ExternalIdField, out var value) is { } fault)
        {
            return fault;
        }

        externalId = value;
        return null;
    }

    public static HelperLineFault? TryReadDrained(HelperLine line, out int count, out bool completed)
    {
        count = 0;
        completed = false;
        if (!line.Root.TryGetProperty(CountField, out var countElement) || countElement.ValueKind != JsonValueKind.Number
            || !countElement.TryGetInt32(out count) || count < 0)
        {
            count = 0;
            return new HelperLineFault(HelperFaultCodes.BadField, CountField);
        }

        return Bool(line.Root, CompletedField, out completed);
    }

    public static HelperLineFault? TryReadHeartbeat(HelperLine line, out bool connected, out DateTime? lastServerTrafficUtc)
    {
        lastServerTrafficUtc = null;
        if (Bool(line.Root, ConnectedField, out connected) is { } fault)
        {
            return fault;
        }

        return Utc(line.Root, LastServerTrafficUtcField, required: false, out lastServerTrafficUtc);
    }

    public static HelperLineFault? TryReadUnlinked(HelperLine line, out bool confirmed) => Bool(line.Root, ConfirmedField, out confirmed);

    public static HelperLineFault? TryReadError(HelperLine line, out string? code)
    {
        code = null;
        if (Text(line.Root, CodeField, out var value) is { } fault)
        {
            return fault;
        }

        if (!ErrorCodes.Contains(value))
        {
            return new HelperLineFault(HelperFaultCodes.BadField, CodeField);
        }

        code = value;
        return null;
    }

    private static HelperLineFault? ReadSelf(JsonElement element, out LinkedDeviceSelf? self)
    {
        self = null;
        if (element.ValueKind != JsonValueKind.Object
            || Text(element, KeyField, out var key) is not null || !LinkedDeviceMessageId.IsKey(key)
            || Text(element, PhoneLast2Field, out var last2) is not null || last2.Length != PhoneLastDigitCount || !last2.All(char.IsAsciiDigit))
        {
            return new HelperLineFault(HelperFaultCodes.BadField, SelfField);
        }

        self = new LinkedDeviceSelf(key, OptionalText(element, NameField), last2);
        return null;
    }

    private static HelperLineFault? Text(JsonElement element, string field, out string value)
    {
        value = string.Empty;
        if (!element.TryGetProperty(field, out var property))
        {
            return new HelperLineFault(HelperFaultCodes.MissingField, field);
        }

        if (property.ValueKind != JsonValueKind.String || string.IsNullOrEmpty(property.GetString()))
        {
            return new HelperLineFault(HelperFaultCodes.BadField, field);
        }

        value = property.GetString()!;
        return null;
    }

    private static string OptionalText(JsonElement element, string field) =>
        element.TryGetProperty(field, out var property) && property.ValueKind == JsonValueKind.String ? property.GetString() ?? string.Empty : string.Empty;

    private static HelperLineFault? Bool(JsonElement element, string field, out bool value)
    {
        value = false;
        if (!element.TryGetProperty(field, out var property))
        {
            return new HelperLineFault(HelperFaultCodes.MissingField, field);
        }

        if (property.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
        {
            return new HelperLineFault(HelperFaultCodes.BadField, field);
        }

        value = property.GetBoolean();
        return null;
    }

    private static HelperLineFault? Utc(JsonElement element, string field, bool required, out DateTime? value)
    {
        value = null;
        if (!element.TryGetProperty(field, out var property))
        {
            return required ? new HelperLineFault(HelperFaultCodes.MissingField, field) : null;
        }

        if (property.ValueKind != JsonValueKind.String
            || property.GetString() is not { Length: > 0 } text
            || text[^1] != UtcDesignator
            || !text.Contains(DateTimeSeparator, StringComparison.Ordinal)
            || !DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var parsed))
        {
            return new HelperLineFault(HelperFaultCodes.BadField, field);
        }

        value = DateTime.SpecifyKind(parsed, DateTimeKind.Utc);
        return null;
    }
}
