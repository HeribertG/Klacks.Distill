// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Application.ChannelSetup;

/// <summary>
/// Answers, for every kind of the channel catalogue, whether it can be connected here: a kind with a helper asks the helper list of the
/// supervisor (the same source the add dialog uses, so the two never disagree); every other kind is available. Mail without the
/// Microsoft app registration stays available and carries a limitation. Reads no secret and no account.
/// </summary>
/// <param name="helpers">The helper list of the supervisor</param>
/// <param name="microsoft">The Microsoft sign-in options</param>
public sealed class ChannelAvailabilityReader(ILinkedDeviceHelpers helpers, IOptions<MicrosoftSignInOptions> microsoft)
    : IChannelAvailabilityReader
{
    private static readonly HelperUnavailableReason[] MissingReasons =
        [HelperUnavailableReason.NotConfigured, HelperUnavailableReason.PathNotAbsolute, HelperUnavailableReason.FileMissing];

    public async Task<IReadOnlyDictionary<SourceKind, ChannelAvailability>> ReadAsync(CancellationToken cancellationToken)
    {
        var listed = await helpers.ListHelpersAsync(cancellationToken);
        var answers = new Dictionary<SourceKind, ChannelAvailability>();
        foreach (var entry in ChannelCatalogue.Entries)
        {
            answers[entry.Kind] = entry.Helper is { } network
                ? OfHelper(listed.FirstOrDefault(helper => helper.Network == network))
                : new ChannelAvailability(true, null, LimitOf(entry.Kind));
        }

        return answers;
    }

    private string? LimitOf(SourceKind kind) =>
        kind == SourceKind.Imap && !microsoft.Value.IsConfigured ? ChannelSetupTextKeys.MicrosoftMissing : null;

    private static ChannelAvailability OfHelper(LinkedDeviceHelperInfo? helper) =>
        helper switch
        {
            { Available: true } => new ChannelAvailability(true, null, null),
            null => new ChannelAvailability(false, ChannelUnavailableReason.HelperMissing, null),
            _ => new ChannelAvailability(
                false,
                helper.Reason is { } reason && !MissingReasons.Contains(reason)
                    ? ChannelUnavailableReason.HelperRejected
                    : ChannelUnavailableReason.HelperMissing,
                null,
                helper.Installable,
                helper.UpdateAvailable),
        };
}
