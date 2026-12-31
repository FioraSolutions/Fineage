using Xunit;

namespace Fineage.Client.Domain.Tests;

/// <summary>Shared static <see cref="ZoneWireEntityRegistry"/> — must not run #2758 wire tests in parallel.</summary>
[CollectionDefinition(nameof(ZoneWireRegistry2758Collection), DisableParallelization = true)]
public sealed class ZoneWireRegistry2758Collection
{
}