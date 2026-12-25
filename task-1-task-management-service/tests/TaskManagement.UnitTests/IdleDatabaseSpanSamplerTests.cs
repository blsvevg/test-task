using System.Diagnostics;
using OpenTelemetry.Trace;
using TaskManagement.ServiceDefaults;

namespace TaskManagement.UnitTests;

[TestClass]
public sealed class IdleDatabaseSpanSamplerTests
{
    [TestMethod]
    [DataRow(ActivityKind.Client, SamplingDecision.Drop)]
    [DataRow(ActivityKind.Server, SamplingDecision.RecordAndSample)]
    [DataRow(ActivityKind.Consumer, SamplingDecision.RecordAndSample)]
    public void RootSpan_IsKeptUnlessClient(ActivityKind kind, SamplingDecision expected)
    {
        // arrange
        var parameters = new SamplingParameters(default, ActivityTraceId.CreateRandom(), "span", kind);

        // act
        var result = new IdleDatabaseSpanSampler().ShouldSample(parameters);

        // assert
        result.Decision.Should().Be(expected);
    }
}
