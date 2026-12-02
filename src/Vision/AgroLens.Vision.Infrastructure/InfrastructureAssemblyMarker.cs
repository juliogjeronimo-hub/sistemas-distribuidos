using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("AgroLens.Vision.Infrastructure.UnitTests")]
[assembly: InternalsVisibleTo("AgroLens.Vision.IntegrationTests")]

namespace AgroLens.Vision.Infrastructure;

/// <summary>Marker type used to locate the Infrastructure assembly in architecture tests.</summary>
public sealed class InfrastructureAssemblyMarker { }
