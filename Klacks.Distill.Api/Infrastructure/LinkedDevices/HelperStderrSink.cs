// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices;

/// <summary>
/// Reads a helper's stderr (contract section 1) and logs, with the account id, only the fixed codes of the contract's list, at the
/// line's level, with its count <c>n</c> when given. Any other line (another code, free text, not JSON, too long) is logged as
/// <c>unknownStderrCode</c> and nothing of it. At most <see cref="LinkedDeviceDefaults.MaxStderrLinesPerMinute"/> lines a minute
/// reach the log; the rest is counted and logged once per minute as <c>stderrDropped</c> with the count (also at the end).
/// </summary>
/// <param name="accountId">Logged with every line</param>
/// <param name="timeProvider">Measures the minute of the cap</param>
/// <param name="logger">Distill's logger</param>
public sealed class HelperStderrSink(Guid accountId, TimeProvider timeProvider, ILogger logger)
{
    private const string LevelField = "level";
    private const string CodeField = "code";
    private const string CountField = "n";
    private const string WarningLevel = "warning";
    private const string ErrorLevel = "error";

    private static readonly HashSet<string> Codes = new(
    [
        "started", "storeOpened", "storeError", "connected", "disconnected", "drainCompleted", "drainTimeout", "linkStarted",
        "linkFailed", "unlinked", "outdated", "loggedOut", "tempBanned", "keysInUse", "primaryIdle", "ackTimeout", "nackReceived",
        "protocolError", "libraryWarning", "libraryError",
    ], StringComparer.Ordinal);

    private DateTime _minuteStartUtc;
    private int _loggedThisMinute;
    private int _dropped;

    public async Task RunAsync(Stream stderr, CancellationToken cancellationToken)
    {
        _minuteStartUtc = timeProvider.GetUtcNow().UtcDateTime;
        var reader = new HelperLineReader(stderr);
        try
        {
            while (true)
            {
                var read = await reader.ReadLineAsync(cancellationToken);
                if (read.Kind == HelperLineReadKind.End)
                {
                    break;
                }

                Write(read);
            }
        }
        catch (Exception exception) when (exception is OperationCanceledException or IOException or ObjectDisposedException)
        {
        }

        FlushDropped();
    }

    private void Write(HelperLineRead read)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        if (now - _minuteStartUtc >= TimeSpan.FromMinutes(1))
        {
            FlushDropped();
            _minuteStartUtc = now;
            _loggedThisMinute = 0;
        }

        if (_loggedThisMinute >= LinkedDeviceDefaults.MaxStderrLinesPerMinute)
        {
            _dropped++;
            return;
        }

        _loggedThisMinute++;
        if (read.Text is null || !TryRead(read.Text, out var level, out var code, out var count))
        {
            logger.LogWarning("Helper of account {AccountId}: {Code}", accountId, HelperFaultCodes.UnknownStderrCode);
            return;
        }

        var logLevel = level switch
        {
            ErrorLevel => LogLevel.Error,
            WarningLevel => LogLevel.Warning,
            _ => LogLevel.Information,
        };
        logger.Log(logLevel, "Helper of account {AccountId} reported {Code} ({Count})", accountId, code, count);
    }

    private void FlushDropped()
    {
        if (_dropped > 0)
        {
            logger.LogWarning("Helper of account {AccountId}: {Code} {Count}", accountId, HelperFaultCodes.StderrDropped, _dropped);
            _dropped = 0;
        }
    }

    private static bool TryRead(string text, out string level, out string code, out long? count)
    {
        level = string.Empty;
        code = string.Empty;
        count = null;
        try
        {
            using var document = JsonDocument.Parse(text);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty(CodeField, out var codeElement) || codeElement.ValueKind != JsonValueKind.String
                || !Codes.Contains(codeElement.GetString()!))
            {
                return false;
            }

            code = codeElement.GetString()!;
            level = root.TryGetProperty(LevelField, out var levelElement) && levelElement.ValueKind == JsonValueKind.String
                ? levelElement.GetString()!
                : string.Empty;
            count = root.TryGetProperty(CountField, out var countElement) && countElement.ValueKind == JsonValueKind.Number
                && countElement.TryGetInt64(out var value) ? value : null;
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
