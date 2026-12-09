// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Speech;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The client that lists and installs the models of the local speech service: the list is a GET of <c>v1/models</c> read for its ids
/// (null for an error status, an unusable answer or no answer); an installation is a POST of <c>v1/models/{id}</c> without a body that
/// succeeds on 200 and 201, is refused on any other status and unreachable without an answer or after its time limit; a cancelled caller
/// gets the cancellation; the log names the model id but never the address or the service's own words.
/// </summary>
[TestFixture]
public class LocalSpeechModelsClientTests
{
    private const string BaseUrl = "https://stt.example.org:8443/base/";
    private const string EngineWords = "engine-words-never-logged-91d0";

    private static readonly DateTimeOffset Now = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);

    private ManualTimeProvider _time = null!;
    private LogCapture _logs = null!;

    [SetUp]
    public void SetUp()
    {
        _time = new ManualTimeProvider(Now);
        _logs = new LogCapture();
    }

    [Test]
    public async Task The_list_is_read_for_its_ids()
    {
        var service = Service(_ => Json(HttpStatusCode.OK, "{\"object\":\"list\",\"data\":[{\"id\":\"" + SpeechModelIds.Voice + "\"}]}"));

        var ids = await ClientFor(service).ListInstalledAsync(BaseUrl, CancellationToken.None);

        ids.ShouldNotBeNull();
        ids.ShouldBe([SpeechModelIds.Voice]);
        var request = service.Requests.Single();
        request.Method.ShouldBe(HttpMethod.Get);
        request.Uri.ShouldBe(new Uri(BaseUrl + "v1/models"));
    }

    [Test]
    public async Task An_empty_list_is_an_empty_set()
    {
        var ids = await ClientFor(Service(_ => Json(HttpStatusCode.OK, "{\"data\":[]}"))).ListInstalledAsync(BaseUrl, CancellationToken.None);

        ids.ShouldNotBeNull();
        ids.ShouldBeEmpty();
    }

    [TestCase(HttpStatusCode.Unauthorized, "{\"data\":[]}")]
    [TestCase(HttpStatusCode.OK, "no json " + EngineWords)]
    [TestCase(HttpStatusCode.OK, "{\"data\":\"x\"}")]
    [TestCase(HttpStatusCode.OK, "[1,2]")]
    public async Task An_error_or_an_unusable_list_is_null(HttpStatusCode status, string body)
    {
        (await ClientFor(Service(_ => Json(status, body))).ListInstalledAsync(BaseUrl, CancellationToken.None)).ShouldBeNull();

        string.Join(Environment.NewLine, _logs.AllText).ShouldNotContain(EngineWords);
    }

    [Test]
    public async Task A_list_that_is_too_big_is_null()
    {
        var padded = "{\"data\":[],\"pad\":\"" + new string('x', SpeechModelInstallRules.MaxModelsAnswerBytes) + "\"}";

        (await ClientFor(Service(_ => Json(HttpStatusCode.OK, padded))).ListInstalledAsync(BaseUrl, CancellationToken.None)).ShouldBeNull();
    }

    [Test]
    public async Task No_answer_to_the_list_is_null_and_only_its_type_is_logged()
    {
        var service = Service(_ => throw new HttpRequestException(EngineWords + BaseUrl));

        (await ClientFor(service).ListInstalledAsync(BaseUrl, CancellationToken.None)).ShouldBeNull();

        var logged = string.Join(Environment.NewLine, _logs.AllText);
        logged.ShouldContain(nameof(HttpRequestException));
        logged.ShouldNotContain(EngineWords);
        logged.ShouldNotContain(BaseUrl);
    }

    [TestCase(HttpStatusCode.OK)]
    [TestCase(HttpStatusCode.Created)]
    public async Task An_installation_posts_the_model_route_without_a_body_and_succeeds(HttpStatusCode status)
    {
        var service = Service(_ => new HttpResponseMessage(status));

        var failure = await ClientFor(service).InstallAsync(BaseUrl, SpeechModelIds.Recognition, CancellationToken.None);

        failure.ShouldBeNull();
        var request = service.Requests.Single();
        request.Method.ShouldBe(HttpMethod.Post);
        request.Uri.ShouldBe(new Uri(BaseUrl + "v1/models/" + SpeechModelIds.Recognition));
        request.ContentType.ShouldBeNull();
        request.HeaderNames.ShouldNotContain("Origin", StringComparer.OrdinalIgnoreCase);
    }

    [TestCase(HttpStatusCode.Unauthorized)]
    [TestCase(HttpStatusCode.NotFound)]
    [TestCase(HttpStatusCode.BadGateway)]
    [TestCase(HttpStatusCode.Redirect)]
    public async Task An_error_status_refuses_the_installation_and_the_log_names_the_model(HttpStatusCode status)
    {
        var service = Service(_ => Json(status, "{\"error\":{\"message\":\"" + EngineWords + "\"}}"));

        (await ClientFor(service).InstallAsync(BaseUrl, SpeechModelIds.Voice, CancellationToken.None)).ShouldBe(SpeechFailureKind.Refused);

        var logged = string.Join(Environment.NewLine, _logs.AllText);
        logged.ShouldContain(SpeechModelIds.Voice);
        logged.ShouldNotContain(EngineWords);
        logged.ShouldNotContain(BaseUrl);
    }

    [Test]
    public async Task No_answer_to_an_installation_is_unreachable()
    {
        var service = Service(_ => throw new HttpRequestException(EngineWords));

        (await ClientFor(service).InstallAsync(BaseUrl, SpeechModelIds.Voice, CancellationToken.None))
            .ShouldBe(SpeechFailureKind.Unreachable);

        string.Join(Environment.NewLine, _logs.AllText).ShouldNotContain(EngineWords);
    }

    [Test]
    public async Task An_installation_waits_for_its_long_limit_and_then_is_unreachable()
    {
        var hanging = new FakeLocalSttService(async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return new HttpResponseMessage(HttpStatusCode.Created);
        });
        var timerCreated = _time.NextTimerCreated();

        var call = ClientFor(hanging).InstallAsync(BaseUrl, SpeechModelIds.Recognition, CancellationToken.None);
        await timerCreated.WaitAsync(TimeSpan.FromSeconds(10));
        _time.Advance(TimeSpan.FromMinutes(SpeechModelInstallRules.InstallTimeoutMinutes) - TimeSpan.FromSeconds(1));
        call.IsCompleted.ShouldBeFalse();
        _time.Advance(TimeSpan.FromSeconds(1));

        (await call.WaitAsync(TimeSpan.FromSeconds(10))).ShouldBe(SpeechFailureKind.Unreachable);
    }

    [Test]
    public async Task A_caller_that_cancels_gets_the_cancellation()
    {
        using var cancel = new CancellationTokenSource();
        var hanging = new FakeLocalSttService(async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return new HttpResponseMessage(HttpStatusCode.Created);
        });

        var call = ClientFor(hanging).InstallAsync(BaseUrl, SpeechModelIds.Recognition, cancel.Token);
        await cancel.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(() => call);
    }

    private static FakeLocalSttService Service(Func<CapturedSttRequest, HttpResponseMessage> respond) =>
        new((captured, _) => Task.FromResult(respond(captured)));

    private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private LocalSpeechModelsClient ClientFor(FakeLocalSttService service)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(LocalSttContract.HttpClientName)
            .Returns(_ => new HttpClient(service, disposeHandler: false) { Timeout = Timeout.InfiniteTimeSpan });
        return new LocalSpeechModelsClient(factory, new CapturingLogger<LocalSpeechModelsClient>(_logs), _time);
    }
}
