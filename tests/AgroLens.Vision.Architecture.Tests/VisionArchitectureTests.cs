using Mono.Cecil;
using NetArchTest.Rules;
using AgroLens.Vision.Domain;
using AgroLens.Vision.Application;
using AgroLens.Vision.Infrastructure;
using AgroLens.Vision.Worker;
using Xunit;

namespace AgroLens.Vision.Architecture.Tests;

/// <summary>
/// Validates Clean Architecture dependency rules for the Vision bounded context.
/// Rules source: .kiro/steering/clean-architecture.md
///
/// This test suite ensures:
/// 1. Domain layer has no outbound dependencies on Application, Infrastructure, or Worker
/// 2. Application layer has no outbound dependencies on Infrastructure or Worker
/// 3. Infrastructure layer has no outbound dependencies on Worker
/// 4. Only Infrastructure references RabbitMQ
/// 5. All layers respect namespace boundaries
/// 6. No cross-service coupling (only BuildingBlocks allowed)
/// </summary>
public class VisionArchitectureTests
{
    // ─── Assemblies ────────────────────────────────────────────────────────────

    private static readonly System.Reflection.Assembly DomainAssembly
        = typeof(DomainAssemblyMarker).Assembly;

    private static readonly System.Reflection.Assembly ApplicationAssembly
        = typeof(ApplicationAssemblyMarker).Assembly;

    private static readonly System.Reflection.Assembly InfrastructureAssembly
        = typeof(InfrastructureAssemblyMarker).Assembly;

    private static readonly System.Reflection.Assembly WorkerAssembly
        = typeof(AgroLens.Vision.Worker.WorkerAssemblyMarker).Assembly;

    // ─── Namespace constants ────────────────────────────────────────────────────

    private const string DomainNs         = "AgroLens.Vision.Domain";
    private const string ApplicationNs    = "AgroLens.Vision.Application";
    private const string InfrastructureNs = "AgroLens.Vision.Infrastructure";
    private const string WorkerNs         = "AgroLens.Vision.Worker";

    // Shared technical contracts/utilities — the only permitted cross-project dependency.
    private const string BuildingBlocksNs = "AgroLens.BuildingBlocks";

    private sealed class IsNotCompilerGenerated : ICustomRule
    {
        public bool MeetsRule(TypeDefinition type)
        {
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
    /// Validates: Domain has no dependencies on Application, Infrastructure, or Worker.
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
    /// Domain must not reference Worker layer.
    /// </summary>
    [Fact]
    public void Domain_Should_Not_Depend_On_Worker()
    {
        var result = Types.InAssembly(DomainAssembly)
            .ShouldNot()
            .HaveDependencyOn(WorkerNs)
            .GetResult();

        Assert.True(result.IsSuccessful,
            $"Domain layer must not reference Worker. " +
            $"Violating types: {string.Join(", ", result.FailingTypes ?? [])}");
    }

    /// <summary>
    /// Domain must not reference Application layer.
    /// </summary>
    [Fact]
    public void Domain_Should_Not_Depend_On_Application()
    {
        var result = Types.InAssembly(DomainAssembly)
            .ShouldNot()
            .HaveDependencyOn(ApplicationNs)
            .GetResult();

        Assert.True(result.IsSuccessful,
            $"Domain layer must not reference Application. " +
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
    /// Application must not reference Worker layer.
    /// </summary>
    [Fact]
    public void Application_Should_Not_Depend_On_Worker()
    {
        var result = Types.InAssembly(ApplicationAssembly)
            .ShouldNot()
            .HaveDependencyOn(WorkerNs)
            .GetResult();

        Assert.True(result.IsSuccessful,
            $"Application layer must not reference Worker. " +
            $"Violating types: {string.Join(", ", result.FailingTypes ?? [])}");
    }

    /// <summary>
    /// Infrastructure implements ports defined in Application and must not
    /// reference the Worker (composition root) layer.
    /// </summary>
    [Fact]
    public void Infrastructure_Should_Not_Depend_On_Worker()
    {
        var result = Types.InAssembly(InfrastructureAssembly)
            .ShouldNot()
            .HaveDependencyOn(WorkerNs)
            .GetResult();

        Assert.True(result.IsSuccessful,
            $"Infrastructure layer must not reference Worker. " +
            $"Violating types: {string.Join(", ", result.FailingTypes ?? [])}");
    }

    /// <summary>
    /// Verifies that all types in each layer are located in their respective namespace.
    /// This ensures correct logical organization and prevents namespace layering violations.
    /// </summary>
    [Fact]
    public void Classes_Should_Be_In_Correct_Namespaces()
    {
        var domainResult = AuthoredTypesIn(DomainAssembly)
            .ResideInNamespaceStartingWith(DomainNs)
            .GetResult();

        Assert.True(domainResult.IsSuccessful,
            $"Domain types must reside in {DomainNs} namespace. " +
            $"Violating types: {string.Join(", ", domainResult.FailingTypes ?? [])}");

        var applicationResult = AuthoredTypesIn(ApplicationAssembly)
            .ResideInNamespaceStartingWith(ApplicationNs)
            .GetResult();

        Assert.True(applicationResult.IsSuccessful,
            $"Application types must reside in {ApplicationNs} namespace. " +
            $"Violating types: {string.Join(", ", applicationResult.FailingTypes ?? [])}");

        var infrastructureResult = AuthoredTypesIn(InfrastructureAssembly)
            .ResideInNamespaceStartingWith(InfrastructureNs)
            .GetResult();

        Assert.True(infrastructureResult.IsSuccessful,
            $"Infrastructure types must reside in {InfrastructureNs} namespace. " +
            $"Violating types: {string.Join(", ", infrastructureResult.FailingTypes ?? [])}");
    }

    /// <summary>
    /// Only Infrastructure layer should reference RabbitMQ.
    /// Domain and Application must not depend on RabbitMQ.
    /// </summary>
    [Theory]
    [InlineData("Domain")]
    [InlineData("Application")]
    public void NonInfrastructureLayers_Should_Not_Reference_RabbitMq(string layer)
    {
        var assembly = layer switch
        {
            "Domain" => DomainAssembly,
            _ => ApplicationAssembly,
        };

        var forbidden = assembly.GetReferencedAssemblies()
            .Select(a => a.Name)
            .Where(name => name is "AgroLens.BuildingBlocks.Messaging.RabbitMq" or "RabbitMQ.Client")
            .ToList();

        Assert.True(forbidden.Count == 0,
            $"{layer} must not reference RabbitMQ. Found: {string.Join(", ", forbidden)}");
    }

    [Theory]
    [InlineData("Microsoft.EntityFrameworkCore")]
    [InlineData("Npgsql")]
    [InlineData("Microsoft.ML.OnnxRuntime")]
    [InlineData("SixLabors.ImageSharp")]
    public void Application_Should_Not_Reference_InfrastructurePackages(string package)
    {
        var referenced = ApplicationAssembly.GetReferencedAssemblies()
            .Any(a => a.Name is not null && a.Name.StartsWith(package, StringComparison.Ordinal));

        Assert.False(referenced, $"Application must not reference {package}; it belongs to Infrastructure.");
    }

    /// <summary>
    /// Infrastructure should reference RabbitMQ adapter.
    /// </summary>
    [Fact]
    public void Infrastructure_Should_Reference_RabbitMqAdapter()
    {
        var referenced = InfrastructureAssembly.GetReferencedAssemblies()
            .Any(a => a.Name == "AgroLens.BuildingBlocks.Messaging.RabbitMq");

        Assert.True(referenced,
            "Infrastructure layer must reference the RabbitMQ adapter");
    }

    /// <summary>
    /// Only Infrastructure and Worker may reference RabbitMQ.
    /// Domain and Application must not.
    /// </summary>
    [Fact]
    public void Only_Worker_And_Infrastructure_Reference_RabbitMq()
    {
        var workerRabbitmq = WorkerAssembly.GetReferencedAssemblies()
            .Any(a => a.Name == "AgroLens.BuildingBlocks.Messaging.RabbitMq");

        Assert.True(workerRabbitmq,
            "Worker should reference RabbitMQ adapter for event handling");
    }

    /// <summary>
    /// No Vision layer may reference another service's namespace.
    /// This catches accidental cross-service coupling.
    /// Only BuildingBlocks is allowed as a cross-project dependency.
    /// </summary>
    [Fact]
    public void AllVisionLayers_Should_Not_Depend_On_Other_Services()
    {
        const string visionPrefix = "AgroLens.Vision";
        const string buildingBlocksPrefix = "AgroLens.BuildingBlocks";

        var allLayerAssemblies = new[]
        {
            ("Domain", DomainAssembly),
            ("Application", ApplicationAssembly),
            ("Infrastructure", InfrastructureAssembly),
            ("Worker", WorkerAssembly),
        };

        foreach (var (layerName, assembly) in allLayerAssemblies)
        {
            var referencedAssemblies = assembly.GetReferencedAssemblies();

            var foreignServiceReferences = referencedAssemblies
                .Where(a => (a.Name?.StartsWith("AgroLens.", StringComparison.Ordinal) ?? false)
                         && !(a.Name?.StartsWith(visionPrefix, StringComparison.Ordinal) ?? false)
                         && !(a.Name?.StartsWith(buildingBlocksPrefix, StringComparison.Ordinal) ?? false))
                .Select(a => a.Name)
                .ToList();

            Assert.True(foreignServiceReferences.Count == 0,
                $"{layerName} layer must not reference foreign services. " +
                $"Found references to: {string.Join(", ", foreignServiceReferences)}");
        }
    }

    /// <summary>
    /// Domain must not reference ONNX Runtime or ImageSharp.
    /// These are infrastructure concerns for image processing.
    /// </summary>
    [Fact]
    public void Domain_Should_Not_Reference_ImageProcessingLibraries()
    {
        var forbidden = DomainAssembly.GetReferencedAssemblies()
            .Select(a => a.Name)
            .Where(name => name is "Microsoft.ML.OnnxRuntime" or "SixLabors.ImageSharp")
            .ToList();

        Assert.True(forbidden.Count == 0,
            $"Domain must not reference image processing libraries. Found: {string.Join(", ", forbidden)}");
    }
}
