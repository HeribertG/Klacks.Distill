// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// How Distill installs the models of the local speech service by itself. One installation call may take
/// <see cref="InstallTimeoutMinutes"/> minutes (the service downloads, checks and unpacks the model while the call is open, its own
/// download limit is 30 minutes); the list of models is read up to <see cref="MaxModelsAnswerBytes"/> within
/// <see cref="ListTimeoutSeconds"/> seconds. After a failure the next attempt waits <see cref="FirstRetrySeconds"/> seconds,
/// <see cref="RetryGrowthFactor"/> times as long after each further failure, at most <see cref="MaxRetrySeconds"/>; with speech switched off Distill looks again after
/// <see cref="RecheckWhileOffSeconds"/> seconds.
/// </summary>
public static class SpeechModelInstallRules
{
    public const int InstallTimeoutMinutes = 45;
    public const int ListTimeoutSeconds = SpeechSynthesisRules.ModelsTimeoutSeconds;
    public const int MaxModelsAnswerBytes = SpeechSynthesisRules.MaxModelsAnswerBytes;
    public const int FirstRetrySeconds = 30;
    public const int MaxRetrySeconds = 6 * 60 * 60;
    public const int RecheckWhileOffSeconds = 5 * 60;
    public const double RetryGrowthFactor = 2;

    /// <summary>
    /// The wait before the next attempt after <paramref name="failures"/> failures in a row (at least one).
    /// </summary>
    /// <param name="failures">How many attempts failed in a row</param>
    public static TimeSpan RetryDelay(int failures) =>
        TimeSpan.FromSeconds(Math.Min(FirstRetrySeconds * Math.Pow(RetryGrowthFactor, Math.Max(failures, 1) - 1), MaxRetrySeconds));
}
