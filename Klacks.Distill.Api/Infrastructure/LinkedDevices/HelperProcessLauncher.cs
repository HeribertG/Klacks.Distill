// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices;

/// <summary>
/// Starts a helper (design D6, section 7): no shell, no window, no arguments, stdin/stdout/stderr redirected, the working directory
/// the store folder, and an environment that is cleared and then holds only <see cref="AllowedEnvironment"/>. On Windows the child is
/// put into a Job Object with kill-on-close right after it started; when that fails, the child is killed and the start throws.
/// <see cref="AllowedEnvironment"/> is the complete environment of a helper: on Windows the system folder variables the Go runtime
/// needs, an HTTPS proxy only when the owner configured one, nothing else (no secret, no proxy variable of Distill's own environment).
/// The caller passes the verified real path and holds the binary's <see cref="HelperBinaryPin"/> until this method has returned.
/// </summary>
public sealed class HelperProcessLauncher : IHelperProcessLauncher
{
    private const string SystemRootVariable = "SystemRoot";
    private const string WindowsDirectoryVariable = "windir";
    private const string HttpsProxyVariable = "HTTPS_PROXY";
    private const string NotStartedMessage = "The helper process did not start.";

    public IHelperProcess Start(HelperLaunchRequest request)
    {
        var info = new ProcessStartInfo(request.FileName)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = request.WorkingDirectory,
        };
        info.Environment.Clear();
        foreach (var (name, value) in request.Environment)
        {
            info.Environment[name] = value;
        }

        var process = Process.Start(info) ?? throw new InvalidOperationException(NotStartedMessage);
        if (!OperatingSystem.IsWindows())
        {
            return new SystemHelperProcess(process, null);
        }

        WindowsJobObject? job = null;
        try
        {
            job = new WindowsJobObject();
            job.Assign(process);
            return new SystemHelperProcess(process, job);
        }
        catch
        {
            job?.Dispose();
            process.Kill(entireProcessTree: true);
            process.Dispose();
            throw;
        }
    }

    public static IReadOnlyDictionary<string, string> AllowedEnvironment(string? httpsProxy)
    {
        var environment = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (OperatingSystem.IsWindows())
        {
            foreach (var name in new[] { SystemRootVariable, WindowsDirectoryVariable })
            {
                if (Environment.GetEnvironmentVariable(name) is { Length: > 0 } value)
                {
                    environment[name] = value;
                }
            }
        }

        if (!string.IsNullOrWhiteSpace(httpsProxy))
        {
            environment[HttpsProxyVariable] = httpsProxy;
        }

        return environment;
    }
}
