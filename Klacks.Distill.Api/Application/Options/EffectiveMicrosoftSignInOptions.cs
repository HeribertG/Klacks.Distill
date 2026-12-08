// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Application.Options;

/// <summary>
/// The Microsoft sign-in settings every consumer reads: the configured settings with the owner's own application id applied. The
/// value is computed on every read, so a changed own id needs no restart; the tenant always comes from the configuration.
/// </summary>
/// <param name="factory">Builds the configured settings once (shipped default, replaced by the installation's configuration)</param>
/// <param name="own">The own id entered in the browser, if any</param>
public sealed class EffectiveMicrosoftSignInOptions(
    IOptionsFactory<MicrosoftSignInOptions> factory, MicrosoftSignInOverride own) : IOptions<MicrosoftSignInOptions>
{
    private readonly Lazy<MicrosoftSignInOptions> _configured =
        new(() => factory.Create(Microsoft.Extensions.Options.Options.DefaultName));

    public MicrosoftSignInOptions Configured => _configured.Value;

    public MicrosoftSignInOptions Value =>
        own.ClientId is { } clientId
            ? new MicrosoftSignInOptions { ClientId = clientId, Tenant = Configured.Tenant }
            : Configured;
}
