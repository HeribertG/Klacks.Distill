// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.Discourse;
using Klacks.Distill.Api.Infrastructure.Network;

namespace Klacks.Distill.Api.Infrastructure.DiscourseAuthorisation;

/// <summary>
/// Fixed values of the Discourse device authorisation as Distill uses it: the client name and limits (<see cref="ClientOptions"/>),
/// the probe headers, the JSON names of the requests and answers, the four poll states, the activation path Distill builds the link
/// with, the cap of the forum title and the route labels of the log lines. The forum host is never a constant.
/// </summary>
internal static class DiscourseAuthorisationConstants
{
    internal const string HttpClientName = "DiscourseAuthorisation";
    internal const long MaxResponseBytes = 64L * 1024;
    internal const int MaxBodyBytes = 8192;
    internal const int MaxForumTitleChars = 80;
    internal const int MaxPollIntervalSeconds = 60;

    internal const string ApiVersionHeader = "auth-api-version";
    internal const string DeviceCodeHeader = "auth-api-device-code";
    internal const string DeviceCodeHeaderValue = "true";
    internal const string ClientIdHeader = "User-Api-Client-Id";

    internal const string ProbeRoute = "probe";
    internal const string InfoRoute = "info";
    internal const string DeviceRoute = "device";
    internal const string PollRoute = "poll";
    internal const string InvalidInputLabel = "invalid-input";

    internal const string TitleProperty = "title";
    internal const string LoginRequiredProperty = "login_required";
    internal const string DeviceCodeProperty = "device_code";
    internal const string UserCodeProperty = "user_code";
    internal const string VerificationWithRequestProperty = "verification_uri_with_request";
    internal const string ExpiresInProperty = "expires_in";
    internal const string IntervalProperty = "interval";
    internal const string StatusProperty = "status";
    internal const string PayloadProperty = "payload";

    internal const string PendingStatus = "authorization_pending";
    internal const string AuthorizedStatus = "authorized";
    internal const string DeniedStatus = "access_denied";
    internal const string ExpiredStatus = "expired_token";

    internal const string ActivatePath = "/user-api-key/activate";
    internal const string RequestQueryPrefix = "?request=";

    internal static readonly IReadOnlySet<string> PollStatuses =
        new HashSet<string>(StringComparer.Ordinal) { PendingStatus, AuthorizedStatus, DeniedStatus, ExpiredStatus };

    internal static readonly NetworkClientOptions ClientOptions = new(
        DiscourseApiConstants.HttpTimeoutSeconds, MaxResponseBytes, DiscourseApiConstants.MaxJsonDepth, DiscourseApiConstants.UserAgent, null);
}
