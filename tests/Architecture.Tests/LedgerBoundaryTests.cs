using System.Reflection;
using NetArchTest.Rules;

namespace Architecture.Tests;

public class LedgerBoundaryTests
{
    private static readonly Assembly Contracts = Assembly.Load("Ledger.Contracts");
    private static readonly Assembly Core = Assembly.Load("Ledger.Core");
    private static readonly Assembly Infrastructure = Assembly.Load("Ledger.Infrastructure");

    [Fact]
    public void Contracts_depends_on_neither_Core_nor_Infrastructure()
    {
        var result = Types.InAssembly(Contracts).Should()
            .NotHaveDependencyOnAny("Ledger.Core", "Ledger.Infrastructure").GetResult();
        Assert.True(result.IsSuccessful, Describe(result));
    }

    [Fact]
    public void Core_does_not_depend_on_Infrastructure()
    {
        var result = Types.InAssembly(Core).Should()
            .NotHaveDependencyOn("Ledger.Infrastructure").GetResult();
        Assert.True(result.IsSuccessful, Describe(result));
    }

    [Fact]
    public void Core_types_are_not_public()
    {
        var result = Types.InAssembly(Core).Should().NotBePublic().GetResult();
        Assert.True(result.IsSuccessful, Describe(result));
    }

    [Fact]
    public void Only_LedgerModule_is_public_in_Infrastructure()
    {
        var result = Types.InAssembly(Infrastructure).That()
            .DoNotResideInNamespace("Ledger.Infrastructure.Migrations").And()
            .DoNotHaveName("LedgerModule")
            .Should().NotBePublic().GetResult();
        Assert.True(result.IsSuccessful, Describe(result));
    }

    private static string Describe(TestResult result) =>
        "Violations: " + string.Join(", ", result.FailingTypeNames ?? Array.Empty<string>());
}