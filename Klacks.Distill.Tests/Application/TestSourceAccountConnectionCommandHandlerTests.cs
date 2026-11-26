// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public class TestSourceAccountConnectionCommandHandlerTests
{
    private const string Secret = "mailbox-secret-5d41402a";
    private const string ProtectedSecret = "protected-value";
    private const int MessageCount = 42;

    private ISourceAccountRepository _repository = null!;
    private ISecretProtector _protector = null!;
    private ISourceConnectionTester _tester = null!;
    private TestSourceAccountConnectionCommandHandler _handler = null!;
    private SourceAccount _account = null!;

    [SetUp]
    public void SetUp()
    {
        _account = new SourceAccount { Id = Guid.NewGuid(), ProtectedSecret = ProtectedSecret, Folder = "INBOX" };
        _repository = Substitute.For<ISourceAccountRepository>();
        _repository.FindAsync(_account.Id, Arg.Any<CancellationToken>()).Returns(_account);
        _protector = Substitute.For<ISecretProtector>();
        _protector.Unprotect(ProtectedSecret).Returns(Secret);
        _tester = Substitute.For<ISourceConnectionTester>();
        _handler = new TestSourceAccountConnectionCommandHandler(_repository, _protector, _tester);
    }

    [Test]
    public async Task An_unknown_account_gives_null_and_nothing_is_tested()
    {
        var result = await _handler.Handle(new TestSourceAccountConnectionCommand(Guid.NewGuid()), CancellationToken.None);

        result.ShouldBeNull();
        await _tester.DidNotReceiveWithAnyArgs().TestAsync(default!, default!, default);
    }

    [Test]
    public async Task The_stored_secret_is_decrypted_and_the_tester_result_is_returned_unchanged()
    {
        var expected = SourceConnectionTestResult.Connected(MessageCount);
        _tester.TestAsync(_account, Arg.Is<MailboxCredential>(credential => credential.Secret == Secret && !credential.IsAccessToken), Arg.Any<CancellationToken>()).Returns(expected);

        var result = await _handler.Handle(new TestSourceAccountConnectionCommand(_account.Id), CancellationToken.None);

        result.ShouldBe(expected);
        result!.Ok.ShouldBeTrue();
        result.Kind.ShouldBe(SourceConnectionTestKind.Connected);
        result.MessageCount.ShouldBe(MessageCount);
    }

    [TestCase(SourceConnectionTestKind.AuthenticationFailed)]
    [TestCase(SourceConnectionTestKind.ServerUnreachable)]
    [TestCase(SourceConnectionTestKind.TlsFailed)]
    [TestCase(SourceConnectionTestKind.FolderNotFound)]
    [TestCase(SourceConnectionTestKind.Failed)]
    public async Task A_failed_connection_is_not_ok_and_has_no_message_count(SourceConnectionTestKind kind)
    {
        _tester.TestAsync(_account, Arg.Is<MailboxCredential>(credential => credential.Secret == Secret && !credential.IsAccessToken), Arg.Any<CancellationToken>()).Returns(SourceConnectionTestResult.Failure(kind));

        var result = await _handler.Handle(new TestSourceAccountConnectionCommand(_account.Id), CancellationToken.None);

        result!.Ok.ShouldBeFalse();
        result.Kind.ShouldBe(kind);
        result.MessageCount.ShouldBeNull();
    }

    [Test]
    public async Task A_secret_that_cannot_be_decrypted_is_reported_as_failed_without_testing()
    {
        _protector.Unprotect(ProtectedSecret).Throws(new CryptographicException());

        var result = await _handler.Handle(new TestSourceAccountConnectionCommand(_account.Id), CancellationToken.None);

        result.ShouldBe(SourceConnectionTestResult.Failure(SourceConnectionTestKind.Failed));
        await _tester.DidNotReceiveWithAnyArgs().TestAsync(default!, default!, default);
    }
}
