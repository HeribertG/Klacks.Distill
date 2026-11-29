// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Text.Json;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices;

/// <summary>
/// Writes Distill's commands to a helper's stdin (contract section 3), one JSON object and one line feed per command, each flushed,
/// one writer at a time (a gate, so concurrent commands never interleave). Every line is built in one buffer of
/// <see cref="HelperContract.MaxLineBytes"/> made once per writer, so a line within the limit never makes the buffer grow and leave a
/// copy behind. The keys of <see cref="StartAsync"/> are written as base64 straight from their bytes (no string copy of a key is made)
/// and the buffer is zeroed after every write; nothing else ever carries a key. A write into a closed pipe throws
/// <see cref="IOException"/> (the caller ends the session).
/// </summary>
/// <param name="stdin">The helper's standard input</param>
public sealed class HelperCommandWriter(Stream stdin)
{
    private const long MinimumSeq = 1;
    private const string ContractField = "contract";
    private const string StorePathField = "storePath";
    private const string StoreKeyField = "storeKey";
    private const string IdKeyField = "idKey";
    private const string DeviceNameField = "deviceName";
    private const string PreviewEnabledField = "previewEnabled";
    private const string LogLevelField = "logLevel";
    private const string MethodField = "method";
    private const string PhoneField = "phone";
    private const string ModeField = "mode";
    private const string MaxSecondsField = "maxSeconds";
    private const string SeqField = "seq";
    private const string ReasonField = "reason";
    private const string ReasonInvalid = "invalid";
    private const string ReasonStorage = "storage";
    private const string ReasonAccountGone = "accountGone";
    private const string LineTooLongMessage = "A command line would exceed the contract's line limit.";
    private const string StdinClosedMessage = "The helper's stdin is closed.";

    private static readonly byte[] LineEnd = [(byte)HelperContract.LineEnd];

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly ArrayBufferWriter<byte> _buffer = new(HelperContract.MaxLineBytes);

    public Task StartAsync(
        string storePath, byte[] storeKey, byte[] idKey, string deviceName, bool previewEnabled, CancellationToken cancellationToken) =>
        WriteAsync(writer =>
        {
            writer.WriteString(HelperContract.TypeField, HelperContract.Start);
            writer.WriteString(ContractField, HelperContract.Version);
            writer.WriteString(StorePathField, storePath);
            writer.WriteBase64String(StoreKeyField, storeKey);
            writer.WriteBase64String(IdKeyField, idKey);
            writer.WriteString(DeviceNameField, deviceName);
            writer.WriteBoolean(PreviewEnabledField, previewEnabled);
            writer.WriteString(LogLevelField, HelperContract.LogLevelWarning);
        }, cancellationToken);

    public Task LinkAsync(string method, string? phone, CancellationToken cancellationToken) =>
        WriteAsync(writer =>
        {
            writer.WriteString(HelperContract.TypeField, HelperContract.Link);
            writer.WriteString(MethodField, method);
            if (phone is not null)
            {
                writer.WriteString(PhoneField, phone);
            }
        }, cancellationToken);

    public Task CancelLinkAsync(CancellationToken cancellationToken) => TypeOnlyAsync(HelperContract.CancelLink, cancellationToken);

    public Task ConnectDrainAsync(int maxSeconds, CancellationToken cancellationToken) =>
        WriteAsync(writer =>
        {
            writer.WriteString(HelperContract.TypeField, HelperContract.Connect);
            writer.WriteString(ModeField, HelperContract.ModeDrain);
            writer.WriteNumber(MaxSecondsField, maxSeconds);
        }, cancellationToken);

    public Task ConnectStayAsync(CancellationToken cancellationToken) =>
        WriteAsync(writer =>
        {
            writer.WriteString(HelperContract.TypeField, HelperContract.Connect);
            writer.WriteString(ModeField, HelperContract.ModeStay);
        }, cancellationToken);

    public Task DisconnectAsync(CancellationToken cancellationToken) => TypeOnlyAsync(HelperContract.Disconnect, cancellationToken);

    public Task AckAsync(long seq, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(seq, MinimumSeq);
        return WriteAsync(writer =>
        {
            writer.WriteString(HelperContract.TypeField, HelperContract.Ack);
            writer.WriteNumber(SeqField, seq);
        }, cancellationToken);
    }

    public Task NackAsync(long seq, HelperNackReason reason, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(seq, MinimumSeq);
        var wire = reason switch
        {
            HelperNackReason.Invalid => ReasonInvalid,
            HelperNackReason.Storage => ReasonStorage,
            HelperNackReason.AccountGone => ReasonAccountGone,
            _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, null),
        };
        return WriteAsync(writer =>
        {
            writer.WriteString(HelperContract.TypeField, HelperContract.Nack);
            writer.WriteNumber(SeqField, seq);
            writer.WriteString(ReasonField, wire);
        }, cancellationToken);
    }

    public Task ConfigureAsync(bool previewEnabled, CancellationToken cancellationToken) =>
        WriteAsync(writer =>
        {
            writer.WriteString(HelperContract.TypeField, HelperContract.Configure);
            writer.WriteBoolean(PreviewEnabledField, previewEnabled);
        }, cancellationToken);

    public Task StatusAsync(CancellationToken cancellationToken) => TypeOnlyAsync(HelperContract.Status, cancellationToken);

    public Task UnlinkAsync(CancellationToken cancellationToken) => TypeOnlyAsync(HelperContract.Unlink, cancellationToken);

    public Task ShutdownAsync(CancellationToken cancellationToken) => TypeOnlyAsync(HelperContract.Shutdown, cancellationToken);

    private Task TypeOnlyAsync(string type, CancellationToken cancellationToken) =>
        WriteAsync(writer => writer.WriteString(HelperContract.TypeField, type), cancellationToken);

    private async Task WriteAsync(Action<Utf8JsonWriter> body, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            using (var writer = new Utf8JsonWriter(_buffer))
            {
                writer.WriteStartObject();
                body(writer);
                writer.WriteEndObject();
            }

            _buffer.Write(LineEnd);
            if (_buffer.WrittenCount > HelperContract.MaxLineBytes)
            {
                throw new InvalidOperationException(LineTooLongMessage);
            }

            await stdin.WriteAsync(_buffer.WrittenMemory, cancellationToken);
            await stdin.FlushAsync(cancellationToken);
        }
        catch (ObjectDisposedException exception)
        {
            throw new IOException(StdinClosedMessage, exception);
        }
        finally
        {
            _buffer.Clear();
            _gate.Release();
        }
    }
}
