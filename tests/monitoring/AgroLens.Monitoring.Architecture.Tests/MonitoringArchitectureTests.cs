using System.Reflection;
using AgroLens.Monitoring.Api;
using AgroLens.Monitoring.Application;
using AgroLens.Monitoring.Domain;
using AgroLens.Monitoring.Infrastructure;
using NetArchTest.Rules;
using Xunit;

namespace AgroLens.Monitoring.Architecture.Tests;

public class MonitoringArchitectureTests
{
    private static readonly Assembly Domain = typeof(DomainAssemblyMarker).Assembly;
    private static readonly Assembly Application = typeof(ApplicationAssemblyMarker).Assembly;
    private static readonly Assembly Infrastructure = typeof(InfrastructureAssemblyMarker).Assembly;
    private static readonly Assembly Api = typeof(ApiAssemblyMarker).Assembly;

    [Theory]
    [InlineData("Domain", "AgroLens.Monitoring.Application")]
    [InlineData("Domain", "AgroLens.Monitoring.Infrastructure")]
    [InlineData("Domain", "AgroLens.Monitoring.Api")]
    [InlineData("Application", "AgroLens.Monitoring.Infrastructure")]
    [InlineData("Application", "AgroLens.Monitoring.Api")]
    [InlineData("Infrastructure", "AgroLens.Monitoring.Api")]
    public void Layer_ForbiddenDependency_IsNotReferenced(string layer, string forbiddenNamespace)
    {
        var assembly = layer switch
        {
            "Domain" => Domain,
            "Application" => Application,
            _ => Infrastructure,
        };

        var result = Types.InAssembly(assembly).ShouldNot().HaveDependencyOn(forbiddenNamespace).GetResult();

        Assert.True(result.IsSuccessful,
            $"{layer} must not depend on {forbiddenNamespace}. Violations: {string.Join(", ", result.FailingTypeNames ?? [])}");
    }

    [Fact]
    public void Domain_Always_HasNoInfrastructurePackages()
    {
        var forbidden = Domain.GetReferencedAssemblies()
            .Select(a => a.Name ?? string.Empty)
            .Where(n => n.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal)
                || n.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal)
                || n.StartsWith("System.Net.Http", StringComparison.Ordinal)
                || n.StartsWith("RabbitMQ", StringComparison.Ordinal))
            .ToList();

        Assert.Empty(forbidden);
    }

    [Fact]
    public void AllLayers_Always_DoNotReferenceOtherServices()
    {
        foreach (var assembly in new[] { Domain, Application, Infrastructure, Api })
        {
            var foreign = assembly.GetReferencedAssemblies()
                .Select(a => a.Name ?? string.Empty)
                .Where(n => n.StartsWith("AgroLens.", StringComparison.Ordinal)
                    && !n.StartsWith("AgroLens.Monitoring", StringComparison.Ordinal)
                    && !n.StartsWith("AgroLens.BuildingBlocks", StringComparison.Ordinal))
                .ToList();

            Assert.True(foreign.Count == 0,
                $"{assembly.GetName().Name} references other services: {string.Join(", ", foreign)}");
        }
    }
}
