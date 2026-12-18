using Xunit;
public class Core
{
    [Fact]
    public void Boundaries()
    {
        foreach (var layer in new[] { "Domain", "Application", "Contracts" })
        {
            var refs = System.Reflection.Assembly.Load("NeivoFlow." + layer).GetReferencedAssemblies();
            Assert.DoesNotContain(refs, r => r.Name!.Contains("Infrastructure") || r.Name.Contains("EntityFramework") || r.Name.Contains("RabbitMQ"));
        }
    }
    [Theory]
    [InlineData(200, 1, "Completed")]
    [InlineData(422, 1, "DeadLetter")]
    [InlineData(503, 1, "Retrying")]
    [InlineData(429, 3, "DeadLetter")]
    public void Delivery(int status, int attempt, string expected) => Assert.Equal(expected, Policy.Result(status, attempt));
}
public class Transitions
{
    [Xunit.Fact]
    public void NoFinishBeforeStart()
    {
        var job = new Delivery { Service = "Billing" };
        Assert.Throws<InvalidOperationException>(() => job.Finish(200, 10));
    }
    [Xunit.Fact]
    public void SuccessIsTerminal()
    {
        var job = new Delivery { Service = "Inventory" };
        job.Start(); job.Finish(200, 10);
        Assert.Throws<InvalidOperationException>(job.Replay);
        Assert.Throws<InvalidOperationException>(job.Start);
    }
    [Xunit.Fact]
    public void ReplayPreservesAttempts()
    {
        var job = new Delivery { Service = "Logistics" };
        job.Start(); job.Finish(422, 50); job.Replay(); job.Start(); job.Finish(200, 20);
        Assert.Equal([0, 1], job.Attempts.Select(a => a.Generation));
    }
}
