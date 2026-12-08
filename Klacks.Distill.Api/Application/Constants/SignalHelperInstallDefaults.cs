// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// The fixed values of the Signal helper install: the release address on GitHub (the tag comes from the built-in pin or from the
/// release list, never from a request), the release list of the GitHub API, the hosts a request may reach or be redirected to (GitHub,
/// its API and its release download hosts), the file names of a release, the folder below the helpers' data path, the limits of every
/// download and how often the release list is read.
/// </summary>
public static class SignalHelperInstallDefaults
{
    public const string HttpClientName = "SignalHelperRelease";
    public const string ReleaseUrlFormat = "https://github.com/HeribertG/Klacks.Distill/releases/download/{0}/{1}";
    public const string ReleaseListUrl = "https://api.github.com/repos/HeribertG/Klacks.Distill/releases?per_page=100";
    public const string ChecksumsFileName = "SHA256SUMS";
    public const string ManifestFileName = "manifest.json";
    public const string SignatureFileName = "manifest.json.sig";
    public const string HelperName = "distill-sm";
    public const string SigningKeyResourceName = "Klacks.Distill.Api.distill-sm-signing.pub";
    public const string NoticesFileName = "THIRD-PARTY-NOTICES.txt";
    public const string PinResourceName = "Klacks.Distill.Api.distill-sm.pin";
    public const string BinaryFolderName = "bin";
    public const string StagingFolderPrefix = ".staging-";
    public const string TagPrefix = "distill-sm-v";
    public const string AssetPrefix = "distill-sm-";
    public const string LinuxAmd64Asset = "distill-sm-linux-amd64";
    public const string LinuxArm64Asset = "distill-sm-linux-arm64";
    public const string WindowsAmd64Asset = "distill-sm-windows-amd64.exe";
    public const string WindowsArm64Asset = "distill-sm-windows-arm64.exe";
    public const string UserAgent = "Klacks-Distill";
    public const int TimeoutSeconds = 600;
    public const int MaxRedirects = 5;
    public const long MaxBinaryBytes = 128L * 1024 * 1024;
    public const long MaxNoticesBytes = 16L * 1024 * 1024;
    public const long MaxChecksumsBytes = 64L * 1024;
    public const long MaxManifestBytes = 64L * 1024;
    public const long MaxSignatureBytes = 1024;
    public const long MaxReleaseListBytes = 8L * 1024 * 1024;
    public const int ReleaseListMaxJsonDepth = 16;
    public const int ManifestMaxJsonDepth = 4;
    public const int ReleaseCheckHours = 24;
    public const int ReleaseCheckRetryMinutes = 60;
    public const int ReleaseCheckWaitSeconds = 10;

    public static readonly IReadOnlySet<string> AllowedHosts = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "github.com",
        new Uri(ReleaseListUrl).Host,
        "release-assets.githubusercontent.com",
        "objects.githubusercontent.com",
    };
}
