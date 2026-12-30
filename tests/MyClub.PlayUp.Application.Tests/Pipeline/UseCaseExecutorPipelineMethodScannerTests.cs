// -----------------------------------------------------------------------
// <copyright file="UseCaseExecutorPipelineMethodScannerTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Pipeline;

public sealed class UseCaseExecutorPipelineMethodScannerTests
{
    [Fact]
    public void Every_public_method_is_extracted_whatever_its_shape()
    {
        var methods = Extract(
            """
            public sealed partial class UseCaseExecutor
            {
                public Task ExpressionAsync() => RunAsync(token => SaveAsync(token));

                public async Task<(int Count, string Name)> BlockAsync(
                    int first,
                    int second)
                {
                    await Task.Yield();
                    return (first, ")");
                }

                public T Generic<T>(T value)
                    where T : class => value;
            }
            """);

        methods.Select(method => method.Name).Should().Equal("ExpressionAsync", "BlockAsync", "Generic");
    }

    [Fact]
    public void A_body_includes_the_helpers_it_reaches_across_partial_files()
    {
        var methods = UseCaseExecutorPipelineMethodScanner.ExtractPublicMethods(
        [
            ("Commands.cs",
                """
                public sealed partial class UseCaseExecutor
                {
                    public Task WriteAsync() => CommitAsync();
                }
                """),
            ("Helpers.cs",
                """
                public sealed partial class UseCaseExecutor
                {
                    private Task CommitAsync() => this.LockedAsync(SaveAsync);

                    private Task LockedAsync(Func<Task> write) => unitOfWork.ExecuteExclusiveAsync(write);

                    private Task SaveAsync() => unitOfWork.SaveChangesAsync();
                }
                """)
        ]);

        methods.Should().ContainSingle().Which.Body.Should()
            .Contain("unitOfWork.ExecuteExclusiveAsync")
            .And.Contain("unitOfWork.SaveChangesAsync");
    }

    [Fact]
    public void A_body_ignores_comments_and_members_of_other_objects()
    {
        var methods = Extract(
            """
            public sealed partial class UseCaseExecutor
            {
                public Task ReadAsync()
                {
                    // SaveChangesAsync
                    return repository.CommitAsync();
                }

                private Task CommitAsync() => unitOfWork.SaveChangesAsync();
            }
            """);

        methods.Should().ContainSingle().Which.Body.Should().NotContain("SaveChangesAsync");
    }

    private static IReadOnlyList<UseCaseExecutorPipelineMethodScanner.PipelineMethod> Extract(string source) =>
        UseCaseExecutorPipelineMethodScanner.ExtractPublicMethods([("UseCaseExecutor.cs", source)]);
}
