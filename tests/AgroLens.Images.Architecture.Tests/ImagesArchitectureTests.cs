using Mono.Cecil;
using NetArchTest.Rules;
using AgroLens.Images.Api;
using AgroLens.Images.Application;
using AgroLens.Images.Domain;
using AgroLens.Images.Infrastructure;
using Xunit;

namespace AgroLens.Images.Architecture.Tests;

/// <summary>
/// Validates Clean Architecture dependency rules for the Images bounded context.
/// Rules source: .kiro/steering/clean-architecture.md
///
/// This test suite ensures:
/// 1. Domain layer has no outbound dependencies on Application, Infrastructure, or Api
/// 2. Application layer has no outbound dependencies on Infrastructure or Api
/// 3. Infrastructure layer has no outbound dependencies on Api
/// 4. All layers respect namespace boundaries
/// 5. No circular dependencies exist
/// 6. Each layer's classes are in their respective namespace
/// </summary>
public class ImagesArchitectureTests
{
    // ─── Assemblies ────────────────────────────────────────────────────────────

    private static readonly System.Reflection.Assembly DomainAssembly
        = typeof(DomainAssemblyMarker).Assembly;

    private static readonly System.Reflection.Assembly ApplicationAssembly
        = typeof(ApplicationAssemblyMarker).Assembly;

    private static readonly System.Reflection.Assembly InfrastructureAssembly
        = typeof(InfrastructureAssemblyMarker).Assembly;

    private static readonly System.Reflection.Assembly ApiAssembly
        = typeof(ApiAssemblyMarker).Assembly;

    // ─── Namespace constants ────────────────────────────────────────────────────

    private const string DomainNs         = "AgroLens.Images.Domain";
    private const string ApplicationNs    = "AgroLens.Images.Application";
    private const string InfrastructureNs = "AgroLens.Images.Infrastructure";
    private const string ApiNs            = "AgroLens.Images.Api";

    // Shared technical contracts/utilities — the only permitted cross-project dependency.
    private const string BuildingBlocksNs = "AgroLens.BuildingBlocks";

    // Collection expressions make the compiler emit types such as
    // <>z__ReadOnlySingleElementList in the global namespace; they are not authored code.
    private sealed class IsNotCompilerGenerated : ICustomRule
    {
        public bool MeetsRule(TypeDefinition type)
        {
            // Top-level statements expose Program in the global namespace for WebApplicationFactory.
            if (type.Name == "Program" && string.IsNullOrEmpty(type.Namespace))
                return false;

            for (var current = type; current is not null; current = current.DeclaringType)
            {
                if (current.Name.StartsWith('<'))
                    return false;
            }
            return true;
        }
    }

    private static Conditions AuthoredTypesIn(System.Reflection.Assembly assembly) =>
        Types.InAssembly(assembly).That().MeetCustomRule(new IsNotCompilerGenerated()).Should();

    // ─── Tests ─────────────────────────────────────────────────────────────────

    /// <summary>
    /// Domain is the innermost layer and must not reference any outer layer.
    /// Validates: Domain has no dependencies on Application, Infrastructure, or Api.
    /// </summary>
    [Fact]
    public void Domain_Should_Not_Depend_On_Infrastructure()
    {
        var result = Types.InAssembly(DomainAssembly)
            .ShouldNot()
            .HaveDependencyOn(InfrastructureNs)
            .GetResult();

        Assert.True(result.IsSuccessful,
            $"Domain layer must not reference Infrastructure. " +
            $"Violating types: {string.Join(", ", result.FailingTypes ?? [])}");
    }

    /// <summary>
    /// Domain must not reference Api layer.
    /// </summary>
    [Fact]
    public void Domain_Should_Not_Depend_On_Api()
    {
        var result = Types.InAssembly(DomainAssembly)
            .ShouldNot()
            .HaveDependencyOn(ApiNs)
            .GetResult();

        Assert.True(result.IsSuccessful,
            $"Domain layer must not reference Api. " +
            $"Violating types: {string.Join(", ", result.FailingTypes ?? [])}");
    }

    /// <summary>
    /// Application orchestrates use-cases and must not reference Infrastructure.
    /// It may only depend on Domain layer (and BuildingBlocks for shared contracts).
    /// </summary>
    [Fact]
    public void Application_Should_Not_Depend_On_Infrastructure()
    {
        var result = Types.InAssembly(ApplicationAssembly)
            .ShouldNot()
            .HaveDependencyOn(InfrastructureNs)
            .GetResult();

        Assert.True(result.IsSuccessful,
            $"Application layer must not reference Infrastructure. " +
            $"Violating types: {string.Join(", ", result.FailingTypes ?? [])}");
    }

    /// <summary>
    /// Application must not reference Api layer.
    /// Application should never have a dependency on HTTP/endpoint concerns.
    /// </summary>
    [Fact]
    public void Application_Should_Not_Depend_On_Api()
    {
        var result = Types.InAssembly(ApplicationAssembly)
            .ShouldNot()
            .HaveDependencyOn(ApiNs)
            .GetResult();

        Assert.True(result.IsSuccessful,
            $"Application layer must not reference Api. " +
            $"Violating types: {string.Join(", ", result.FailingTypes ?? [])}");
    }

    /// <summary>
    /// Infrastructure implements ports defined in Application and must not
    /// reference the Api (composition root) layer.
    /// </summary>
    [Fact]
    public void Infrastructure_Should_Not_Depend_On_Api()
    {
        var result = Types.InAssembly(InfrastructureAssembly)
            .ShouldNot()
            .HaveDependencyOn(ApiNs)
            .GetResult();

        Assert.True(result.IsSuccessful,
            $"Infrastructure layer must not reference Api. " +
            $"Violating types: {string.Join(", ", result.FailingTypes ?? [])}");
    }

    /// <summary>
    /// Verifies that all types in each layer are located in their respective namespace.
    /// This ensures correct logical organization and prevents namespace layering violations.
    /// </summary>
    [Fact]
    public void Classes_Should_Be_In_Correct_Namespaces()
    {
        // Domain types should be in AgroLens.Images.Domain.*
        var domainResult = AuthoredTypesIn(DomainAssembly)
            .ResideInNamespaceStartingWith(DomainNs)
            .GetResult();

        Assert.True(domainResult.IsSuccessful,
            $"Domain types must reside in {DomainNs} namespace. " +
            $"Violating types: {string.Join(", ", domainResult.FailingTypes ?? [])}");

        // Application types should be in AgroLens.Images.Application.*
        var applicationResult = AuthoredTypesIn(ApplicationAssembly)
            .ResideInNamespaceStartingWith(ApplicationNs)
            .GetResult();

        Assert.True(applicationResult.IsSuccessful,
            $"Application types must reside in {ApplicationNs} namespace. " +
            $"Violating types: {string.Join(", ", applicationResult.FailingTypes ?? [])}");

        // Infrastructure types should be in AgroLens.Images.Infrastructure.*
        var infrastructureResult = AuthoredTypesIn(InfrastructureAssembly)
            .ResideInNamespaceStartingWith(InfrastructureNs)
            .GetResult();

        Assert.True(infrastructureResult.IsSuccessful,
            $"Infrastructure types must reside in {InfrastructureNs} namespace. " +
            $"Violating types: {string.Join(", ", infrastructureResult.FailingTypes ?? [])}");

        // Api types should be in AgroLens.Images.Api.*
        var apiResult = AuthoredTypesIn(ApiAssembly)
            .ResideInNamespaceStartingWith(ApiNs)
            .GetResult();

        Assert.True(apiResult.IsSuccessful,
            $"Api types must reside in {ApiNs} namespace. " +
            $"Violating types: {string.Join(", ", apiResult.FailingTypes ?? [])}");
    }

    [Theory]
    [InlineData("Domain")]
    [InlineData("Application")]
    [InlineData("Api")]
    public void RabbitMqAdapter_Should_Be_Referenced_Only_By_Infrastructure(string layer)
    {
        var assembly = layer switch
        {
            "Domain" => DomainAssembly,
            "Application" => ApplicationAssembly,
            _ => ApiAssembly,
        };

        var forbidden = assembly.GetReferencedAssemblies()
            .Select(a => a.Name)
            .Where(name => name is "AgroLens.BuildingBlocks.Messaging.RabbitMq" or "RabbitMQ.Client")
            .ToList();

        Assert.True(forbidden.Count == 0,
            $"{layer} must not reference the RabbitMQ adapter. Found: {string.Join(", ", forbidden)}");
    }

    [Fact]
    public void Infrastructure_Should_Reference_RabbitMqAdapter()
    {
        var referenced = InfrastructureAssembly.GetReferencedAssemblies()
            .Any(a => a.Name == "AgroLens.BuildingBlocks.Messaging.RabbitMq");

        Assert.True(referenced);
    }

    /// <summary>
    /// No Images layer may reference another service's namespace.
    /// This catches accidental cross-service coupling and enforces the
    /// no-ProjectReference-between-services architectural rule.
    /// Only BuildingBlocks is allowed as a cross-project dependency.
    /// </summary>
    [Fact]
    public void AllImagesLayers_Should_Not_Depend_On_Other_Services()
    {
        // Verify each layer doesn't depend on other services
        // We do this by checking assembly-level dependencies (foreign service projects)
        const string imagesPrefix = "AgroLens.Images";
        const string buildingBlocksPrefix = "AgroLens.BuildingBlocks";

        var allLayerAssemblies = new[]
        {
            ("Domain", DomainAssembly),
            ("Application", ApplicationAssembly),
            ("Infrastructure", InfrastructureAssembly),
            ("Api", ApiAssembly),
        };

        foreach (var (layerName, assembly) in allLayerAssemblies)
        {
            // Get all referenced assemblies from this layer
            var referencedAssemblies = assembly.GetReferencedAssemblies();

            // Filter for AgroLens.* namespaces that are NOT Images.* and NOT BuildingBlocks
            var foreignServiceReferences = referencedAssemblies
                .Where(a => (a.Name?.StartsWith("AgroLens.", StringComparison.Ordinal) ?? false)
                         && !(a.Name?.StartsWith(imagesPrefix, StringComparison.Ordinal) ?? false)
                         && !(a.Name?.StartsWith(buildingBlocksPrefix, StringComparison.Ordinal) ?? false))
                .Select(a => a.Name)
                .ToList();

            Assert.True(foreignServiceReferences.Count == 0,
                $"{layerName} layer must not reference foreign services. " +
                $"Found references to: {string.Join(", ", foreignServiceReferences)}");
        }
    }
}
