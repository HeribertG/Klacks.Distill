// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.Identity;

/// <summary>
/// Fixed values of Microsoft's identity platform (device code flow and refresh, OAuth 2.0 form posts) as Distill uses them.
/// </summary>
internal static class MicrosoftIdentityConstants
{
    internal const string HttpClientName = "MicrosoftLogin";
    internal const int HttpTimeoutSeconds = 30;
    internal const long MaxResponseBytes = 64 * 1024;
    internal const string AuthorityHost = "login.microsoftonline.com";
    internal const string DeviceCodePathFormat = "/{0}/oauth2/v2.0/devicecode";
    internal const string TokenPathFormat = "/{0}/oauth2/v2.0/token";
    internal const string Scopes = "https://outlook.office.com/IMAP.AccessAsUser.All offline_access";
    internal const string GraphScopes = "https://graph.microsoft.com/Mail.ReadBasic offline_access";
    internal const int DefaultIntervalSeconds = 5;

    internal const string ClientIdField = "client_id";
    internal const string ScopeField = "scope";
    internal const string GrantTypeField = "grant_type";
    internal const string DeviceCodeField = "device_code";
    internal const string RefreshTokenField = "refresh_token";
    internal const string DeviceCodeGrantType = "urn:ietf:params:oauth:grant-type:device_code";
    internal const string RefreshTokenGrantType = "refresh_token";

    internal const string DeviceCodeProperty = "device_code";
    internal const string UserCodeProperty = "user_code";
    internal const string VerificationUriProperty = "verification_uri";
    internal const string ExpiresInProperty = "expires_in";
    internal const string IntervalProperty = "interval";
    internal const string AccessTokenProperty = "access_token";
    internal const string RefreshTokenProperty = "refresh_token";
    internal const string ErrorProperty = "error";

    internal const string AuthorizationPendingError = "authorization_pending";
    internal const string SlowDownError = "slow_down";
    internal const string AuthorizationDeclinedError = "authorization_declined";
    internal const string ExpiredTokenError = "expired_token";
    internal const string InvalidGrantError = "invalid_grant";
    internal const string InteractionRequiredError = "interaction_required";
    internal const string ConsentRequiredError = "consent_required";
    internal const string InvalidClientError = "invalid_client";
    internal const string UnauthorizedClientError = "unauthorized_client";

    internal const string StartOperation = "DeviceCodeStart";
    internal const string PollOperation = "DeviceCodePoll";
    internal const string RefreshOperation = "Refresh";
    internal const string OpenLinkStartOperation = "OpenLinkDeviceCodeStart";
    internal const string GraphRefreshOperation = "GraphRefresh";
}
