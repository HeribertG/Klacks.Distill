// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Klacks.Distill.Api.Infrastructure.LinkedDevices;

namespace Klacks.Distill.Tests.LinkedDevices;

/// <summary>
/// The helper environment of production plus <c>DOTNET_ROOT</c> of the runtime the tests run on, for starting the .NET fake executable.
/// </summary>
internal static class FakeHelperEnvironment
{
    private const string DotnetRootVariable = "DOTNET_ROOT";

    internal static IReadOnlyDictionary<string, string> Allowed()
    {
        var environment = new Dictionary<string, string>(HelperProcessLauncher.AllowedEnvironment(null), StringComparer.OrdinalIgnoreCase);
        var runtime = new DirectoryInfo(RuntimeEnvironment.GetRuntimeDirectory().TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        environment[DotnetRootVariable] = runtime.Parent!.Parent!.Parent!.FullName;
        return environment;
    }
}
