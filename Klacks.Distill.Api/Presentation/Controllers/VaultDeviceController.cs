// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Klacks.Distill.Api.Presentation.Constants;
using Klacks.Distill.Api.Presentation.Vault;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Net.Http.Headers;

namespace Klacks.Distill.Api.Presentation.Controllers;

/// <summary>
/// The routes of the vault browser extension. Every route except the pairing needs a device token (<see cref="VaultPolicies.Device"/>);
/// the owner's session cookie opens none of them. The pairing is anonymous: it exchanges the one-time code from the settings for a
/// device token, only for a request whose <c>Origin</c> is a browser-extension origin, behind the flood brake
/// <see cref="SessionRateLimit"/> (internet mode only, 429 with <c>Retry-After</c> and an empty body). The extension origin keeps web pages
/// out, not a client outside a browser. The server stores and returns only ciphertext, nonces, key-derivation parameters and non-secret
/// service keys; it never sees a password. A body over <see cref="SecretRequestLimits.MaxBodyBytes"/> is refused with 413. A refusal
/// carries the name of the result and nothing else. The extension treats any 401 as the end of its pairing, so no action here answers
/// 401: that status belongs to the token check alone. Only a 204 and the 429 of the flood brake have an empty body, and no route
/// redirects. Every other path below the prefix, every other verb of a known path and an id that is no GUID end at the last action,
/// which answers 404 to a valid device token and 401 (the same token check) to any other request, so a request the extension gets wrong
/// never falls to the owner's cookie and never ends its pairing.
/// </summary>
/// <param name="mediator">Dispatches commands and queries</param>
[ApiController]
[Route("api/vault/device")]
[Authorize(Policy = VaultPolicies.Device)]
[RequestSizeLimit(SecretRequestLimits.MaxBodyBytes)]
public sealed class VaultDeviceController(IMediator mediator) : ControllerBase
{
    /// <response code="201">Paired. Body: the device id and its one-time token string.</response>
    /// <response code="400"><c>NameInvalid</c> or a malformed body.</response>
    /// <response code="403"><c>OriginInvalid</c> or <c>CodeInvalid</c> (wrong, used, expired or burnt code).</response>
    /// <response code="409"><c>TooManyDevices</c> (the code stays usable).</response>
    /// <response code="429">The flood brake of the internet mode, with <c>Retry-After</c> and an empty body.</response>
    [AllowAnonymous]
    [EnableRateLimiting(SessionRateLimit.PolicyName)]
    [HttpPost("pair")]
    public async Task<IActionResult> Pair([FromBody] VaultPairInput input, CancellationToken cancellationToken)
    {
        var origin = Request.Headers.TryGetValue(HeaderNames.Origin, out var origins) && origins.Count == 1 ? origins[0] : null;
        var outcome = await mediator.Send(new ExchangeVaultPairingCodeCommand(input, origin), cancellationToken);
        return outcome.Result switch
        {
            ExchangeVaultPairingCodeResult.Paired => StatusCode(StatusCodes.Status201Created, outcome.Issued),
            ExchangeVaultPairingCodeResult.NameInvalid => BadRequest(Refusal(outcome.Result)),
            ExchangeVaultPairingCodeResult.TooManyDevices => Conflict(Refusal(outcome.Result)),
            _ => StatusCode(StatusCodes.Status403Forbidden, Refusal(outcome.Result)),
        };
    }

    [HttpGet("vault")]
    public Task<DeviceVaultView> GetVault(CancellationToken cancellationToken) => mediator.Send(new GetDeviceVaultQuery(), cancellationToken);

    /// <response code="204">Stored as the next key version.</response>
    /// <response code="400"><c>ParametersInvalid</c>.</response>
    /// <response code="409"><c>VersionConflict</c>: another browser changed the key first.</response>
    [HttpPut("vault/key")]
    public async Task<IActionResult> SetKey([FromBody] SetVaultKeyInput input, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new SetVaultKeyCommand(input), cancellationToken);
        return result switch
        {
            SetVaultKeyResult.Stored => NoContent(),
            SetVaultKeyResult.VersionConflict => Conflict(Refusal(result)),
            _ => BadRequest(Refusal(result)),
        };
    }

    /// <response code="201">Reserved. Body: the id of the entry.</response>
    /// <response code="400"><c>ServiceKeyInvalid</c>.</response>
    /// <response code="409"><c>ServiceKeyTaken</c>, <c>TooManyEntries</c> or <c>VaultNotInitialized</c>.</response>
    [HttpPost("entries")]
    public async Task<IActionResult> ReserveEntry([FromBody] ReserveVaultEntryInput input, CancellationToken cancellationToken)
    {
        var outcome = await mediator.Send(new ReserveVaultEntryCommand(input), cancellationToken);
        return outcome switch
        {
            { Result: ReserveVaultEntryResult.Reserved, EntryId: { } entryId } =>
                StatusCode(StatusCodes.Status201Created, new VaultEntryReserved(entryId)),
            { Result: ReserveVaultEntryResult.ServiceKeyInvalid } => BadRequest(Refusal(outcome.Result)),
            _ => Conflict(Refusal(outcome.Result)),
        };
    }

    /// <response code="204">Stored as the given version.</response>
    /// <response code="400"><c>CiphertextInvalid</c>.</response>
    /// <response code="404">No entry has this id.</response>
    /// <response code="409"><c>VersionConflict</c>.</response>
    [HttpPut("entries/{id:guid}")]
    public async Task<IActionResult> StoreEntry(Guid id, [FromBody] StoreVaultEntryInput input, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new StoreVaultEntryCommand(id, input), cancellationToken);
        return result switch
        {
            StoreVaultEntryResult.Stored => NoContent(),
            StoreVaultEntryResult.NotFound => NotFound(),
            StoreVaultEntryResult.VersionConflict => Conflict(Refusal(result)),
            _ => BadRequest(Refusal(result)),
        };
    }

    /// <response code="204">Deleted.</response>
    /// <response code="404">No entry has this id.</response>
    [HttpDelete("entries/{id:guid}")]
    public async Task<IActionResult> DeleteEntry(Guid id, CancellationToken cancellationToken) =>
        await mediator.Send(new DeleteVaultEntryCommand(id), cancellationToken) ? NoContent() : NotFound();

    /// <response code="404">The path, the verb or the id is not one of the routes above.</response>
    [Route(VaultRoutes.CatchAllTemplate, Order = VaultRoutes.CatchAllOrder)]
    public IActionResult NotFoundBelowThePrefix() => NotFound();

    private static VaultRefusal Refusal<TResult>(TResult result) where TResult : struct, Enum => new(result.ToString());
}
