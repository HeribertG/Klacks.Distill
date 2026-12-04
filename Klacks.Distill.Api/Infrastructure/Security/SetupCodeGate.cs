// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using System.Text;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;

namespace Klacks.Distill.Api.Infrastructure.Security;

/// <summary>
/// Holds the one-time setup code of the internet mode in memory, only as its SHA-256, and writes the code itself once to the log and to
/// the code file. On Linux and macOS the file is created with the mode 0600 (and its folder, when it is new, with 0700); on Windows it
/// inherits the folder's rights. A wrong candidate is counted, and after <see cref="SetupCodeRules.MaxFailedAttempts"/> a new code is
/// issued. Thread-safe.
/// </summary>
/// <param name="isRequired">True in the internet mode; in the local mode nothing is issued, written or accepted</param>
/// <param name="filePath">The code file</param>
/// <param name="logger">Receives the code once per issue, and the outcome kinds</param>
public sealed class SetupCodeGate(bool isRequired, string filePath, ILogger<SetupCodeGate> logger) : ISetupCodeGate
{
    private const UnixFileMode OwnerReadWrite = UnixFileMode.UserRead | UnixFileMode.UserWrite;
    private const UnixFileMode OwnerFolder = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;

    private readonly Lock _lock = new();
    private byte[]? _hash;
    private int _failures;

    public bool IsRequired => isRequired;

    public void Issue()
    {
        if (!isRequired)
        {
            return;
        }

        lock (_lock)
        {
            IssueLocked();
        }
    }

    public bool Verify(string? candidate)
    {
        lock (_lock)
        {
            if (!isRequired || _hash is null)
            {
                return false;
            }

            var normalized = Normalize(candidate);
            if (normalized is not null && CryptographicOperations.FixedTimeEquals(Hash(normalized), _hash))
            {
                return true;
            }

            _failures++;
            logger.LogWarning("Owner setup refused: the setup code is wrong or missing");
            if (_failures >= SetupCodeRules.MaxFailedAttempts)
            {
                IssueLocked();
            }

            return false;
        }
    }

    public void Retire()
    {
        lock (_lock)
        {
            _hash = null;
            _failures = 0;
            if (File.Exists(filePath))
            {
                File.Delete(filePath);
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

    private void IssueLocked()
    {
        var code = RandomNumberGenerator.GetString(SetupCodeRules.Alphabet, SetupCodeRules.Length);
        _hash = Hash(code);
        _failures = 0;
        var shown = Format(code);
        WriteFile(shown);
        logger.LogWarning(
            "Distill setup code for the first setup (one-time, replaced after {MaxFailedAttempts} wrong attempts): {SetupCode}; also in {SetupCodeFile}",
            SetupCodeRules.MaxFailedAttempts, shown, filePath);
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

        if (File.Exists(filePath))
        {
            File.Delete(filePath);
        }

        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None };
        if (!OperatingSystem.IsWindows())
        {
            options.UnixCreateMode = OwnerReadWrite;
        }

        using var writer = new StreamWriter(filePath, Encoding.ASCII, options);
        writer.WriteLine(shown);
    }

    private static byte[] Hash(string code) => SHA256.HashData(Encoding.ASCII.GetBytes(code));
}
