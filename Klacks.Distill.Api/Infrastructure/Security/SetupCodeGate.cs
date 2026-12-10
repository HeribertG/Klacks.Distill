// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using System.Text;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Infrastructure.Security;

/// <summary>
/// Holds the one-time setup code of the internet mode in memory, only as its SHA-256, and writes the code itself only to the code file;
/// the log only names the command that shows the setup link (<see cref="SetupCodeRules.LinkCommand"/>). The code file is the code's only
/// store at rest: the server command reads it to print the link, so it cannot hold a hash. On Linux and macOS it is written with the mode
/// 0600 (owner: the service user; its folder, when it is new, with 0700), atomically through a temporary file, and a kept file gets 0600
/// again on every start; on Windows it inherits the folder's rights. <see cref="Issue"/> keeps a code that is still in the file, so a
/// restart (a reboot, another deploy) never kills the setup link; only a missing or damaged file makes a new code. The code is never
/// replaced while the setup is open: after <see cref="SetupCodeRules.MaxFailedAttempts"/> wrong candidates every check is blocked for
/// <see cref="SetupCodeRules.BlockMinutes"/> minutes (one window for all callers, in memory), then the count starts again. Thread-safe.
/// </summary>
/// <param name="isRequired">True in the internet mode; in the local mode nothing is issued, written, accepted or deleted</param>
/// <param name="filePath">The code file</param>
/// <param name="time">The clock of the block window</param>
/// <param name="logger">Receives the hint to the setup link once per issue (never the code), and the outcome kinds</param>
public sealed class SetupCodeGate(bool isRequired, string filePath, TimeProvider time, ILogger<SetupCodeGate> logger) : ISetupCodeGate
{
    private const UnixFileMode OwnerReadWrite = UnixFileMode.UserRead | UnixFileMode.UserWrite;
    private const UnixFileMode OwnerFolder = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;

    private readonly Lock _lock = new();
    private byte[]? _hash;
    private int _failures;
    private DateTimeOffset? _blockedUntil;

    public bool IsRequired => isRequired;

    public void Issue()
    {
        if (!isRequired)
        {
            return;
        }

        lock (_lock)
        {
            var code = ReadKeptCode();
            if (code is null)
            {
                code = RandomNumberGenerator.GetString(SetupCodeRules.Alphabet, SetupCodeRules.Length);
                WriteFile(Format(code));
            }

            _hash = Hash(code);
            _failures = 0;
            _blockedUntil = null;
            logger.LogWarning("Distill setup is open: run `sudo {SetupLinkCommand}` on the server to show the setup link.",
                SetupCodeRules.LinkCommand);
        }
    }

    public SetupCodeVerdict Verify(string? candidate)
    {
        lock (_lock)
        {
            if (!isRequired || _hash is null)
            {
                return new SetupCodeVerdict(SetupCodeCheck.Refused, null);
            }

            var now = time.GetUtcNow();
            if (_blockedUntil is { } until)
            {
                if (now < until)
                {
                    return new SetupCodeVerdict(SetupCodeCheck.Blocked, until - now);
                }

                _blockedUntil = null;
                _failures = 0;
            }

            var normalized = Normalize(candidate);
            if (normalized is not null && CryptographicOperations.FixedTimeEquals(Hash(normalized), _hash))
            {
                return new SetupCodeVerdict(SetupCodeCheck.Accepted, null);
            }

            _failures++;
            logger.LogWarning("Owner setup refused: the setup code is wrong or missing");
            if (_failures >= SetupCodeRules.MaxFailedAttempts)
            {
                _blockedUntil = now.AddMinutes(SetupCodeRules.BlockMinutes);
                logger.LogWarning("Owner setup blocked for {BlockMinutes} minutes after {MaxFailedAttempts} wrong setup codes",
                    SetupCodeRules.BlockMinutes, SetupCodeRules.MaxFailedAttempts);
            }

            return new SetupCodeVerdict(SetupCodeCheck.Refused, null);
        }
    }

    public void Retire()
    {
        if (!isRequired)
        {
            return;
        }

        lock (_lock)
        {
            _hash = null;
            _failures = 0;
            _blockedUntil = null;
            if (!SetupCodeFile.TryDelete(filePath))
            {
                logger.LogWarning("The setup code file could not be deleted after the setup; delete it by hand: {SetupCodeFile}", filePath);
            }
        }
    }

    internal static string? Normalize(string? candidate)
    {
        if (candidate is null || candidate.Length > SetupCodeRules.MaxInputLength)
        {
            return null;
        }

        var compact = new StringBuilder(SetupCodeRules.Length);
        foreach (var character in candidate)
        {
            if (char.IsWhiteSpace(character) || character == SetupCodeRules.GroupSeparator)
            {
                continue;
            }

            compact.Append(char.ToUpperInvariant(character));
        }

        return compact.Length == SetupCodeRules.Length ? compact.ToString() : null;
    }

    internal static string Format(string code) =>
        string.Join(SetupCodeRules.GroupSeparator, code.Chunk(SetupCodeRules.GroupLength).Select(group => new string(group)));

    private string? ReadKeptCode()
    {
        try
        {
            var file = new FileInfo(filePath);
            if (!file.Exists || file.Length > SetupCodeRules.MaxInputLength)
            {
                return null;
            }

            var code = Normalize(File.ReadAllText(filePath, Encoding.ASCII));
            if (code is null || !code.All(SetupCodeRules.Alphabet.Contains))
            {
                return null;
            }

            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(filePath, OwnerReadWrite);
            }

            return code;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private void WriteFile(string shown)
    {
        var folder = Path.GetDirectoryName(Path.GetFullPath(filePath));
        if (!string.IsNullOrEmpty(folder) && !Directory.Exists(folder))
        {
            if (OperatingSystem.IsWindows())
            {
                Directory.CreateDirectory(folder);
            }
            else
            {
                Directory.CreateDirectory(folder, OwnerFolder);
            }
        }

        var temporary = filePath + SetupCodeRules.TemporaryFileSuffix;
        if (File.Exists(temporary))
        {
            File.Delete(temporary);
        }

        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None };
        if (!OperatingSystem.IsWindows())
        {
            options.UnixCreateMode = OwnerReadWrite;
        }

        try
        {
            using (var writer = new StreamWriter(temporary, Encoding.ASCII, options))
            {
                writer.WriteLine(shown);
            }

            File.Move(temporary, filePath, overwrite: true);
        }
        catch
        {
            File.Delete(temporary);
            throw;
        }
    }

    private static byte[] Hash(string code) => SHA256.HashData(Encoding.ASCII.GetBytes(code));
}
