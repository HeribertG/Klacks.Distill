// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Asks the local speech service (Klacks.Stt) which models it has and installs a missing one. Never throws for a failure of the
/// service or the network; the failure is part of the result.
/// </summary>
public interface ILocalSpeechModelsClient
{
    /// <summary>
    /// Reads the ids of the installed models from <c>v1/models</c> below the service address.
    /// </summary>
    /// <param name="serviceUrl">Normalised address of the service, with a trailing slash</param>
    /// <returns>The installed ids; null when the service did not answer or answered something unusable</returns>
    Task<IReadOnlySet<string>?> ListInstalledAsync(string serviceUrl, CancellationToken cancellationToken);

    /// <summary>
    /// Asks the service to install one model (<c>POST v1/models/{id}</c>); the call returns when the model is installed.
    /// </summary>
    /// <param name="serviceUrl">Normalised address of the service, with a trailing slash</param>
    /// <param name="modelId">One of the ids in <c>SpeechModelIds</c></param>
    /// <returns>Null when the model is installed (now or before); <see cref="SpeechFailureKind.Unreachable"/> for no answer or a call
    /// that took too long; <see cref="SpeechFailureKind.Refused"/> for an error status</returns>
    Task<SpeechFailureKind?> InstallAsync(string serviceUrl, string modelId, CancellationToken cancellationToken);
}
