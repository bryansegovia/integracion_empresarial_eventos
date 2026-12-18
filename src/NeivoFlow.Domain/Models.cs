public class Received
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string Source { get; set; }
    public required string EventId { get; set; }
    public required string EventType { get; set; }
    public required string Priority { get; set; }
    public required string Hash { get; set; }
    public required string Body { get; set; }
    public required string CorrelationId { get; set; }
    public Guid? RunId { get; set; }
    public DateTime Created { get; set; } = DateTime.UtcNow;
    public int Duplicates { get; set; }
    public List<Delivery> Jobs { get; set; } = [];
    public string State => Jobs.All(j => j.State == "Completed") ? "Completed" : new[] { "Processing", "Retrying", "Pending", "DeadLetter" }.First(s => Jobs.Any(j => j.State == s));
}
public class Delivery
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ReceivedId { get; set; }
    public required string Service { get; set; }
    public string State { get; private set; } = "Pending";
    public int Tries { get; private set; }
    public int Generation { get; private set; }
    public DateTime? Finished { get; private set; }
    public List<Attempt> Attempts { get; set; } = [];
    public void Start()
    {
        if (State is not ("Pending" or "Retrying" or "Processing")) throw new InvalidOperationException();
        State = "Processing";
    }
    public void Finish(int code, long ms)
    {
        if (State != "Processing") throw new InvalidOperationException();
        State = Policy.Result(code, ++Tries);
        Attempts.Add(new() { Code = code, Ms = ms, Generation = Generation });
        if (State != "Retrying") Finished = DateTime.UtcNow;
    }
    public void Replay()
    {
        if (State != "DeadLetter") throw new InvalidOperationException();
        State = "Pending"; Tries = 0; Generation++; Finished = null;
    }
}
public class Attempt
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid DeliveryId { get; set; }
    public int Generation { get; set; }
    public int Code { get; set; }
    public long Ms { get; set; }
    public DateTime At { get; set; } = DateTime.UtcNow;
}
public class Outbox
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid Job { get; set; }
    public required string Priority { get; set; }
    public DateTime Due { get; set; } = DateTime.UtcNow;
    public DateTime? Sent { get; set; }
    public DateTime? Done { get; set; }
}
public class Run
{
    public Guid? VisitId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string Scenario { get; set; }
    public int Count { get; set; }
    public string EventType { get; set; } = "order.created";
    public string Priority { get; set; } = "mixed";
    public int Rate { get; set; } = 12;
    public int Rejected { get; set; }
    public bool Cancelled { get; set; }
    public bool Generated { get; set; }
    public DateTime Created { get; set; } = DateTime.UtcNow;
}
public class Audit
{
    public Guid? VisitId { get; set; }
    public long Id { get; set; }
    public required string Action { get; set; }
    public DateTime At { get; set; } = DateTime.UtcNow;
}
public class Session
{
    public required string Id { get; set; }
    public required string UserId { get; set; }
    public DateTime Expires { get; set; }
}
public class Effect
{
    public Guid Id { get; set; }
    public Guid? RunId { get; set; }
    public required string Service { get; set; }
}
public class Destination
{
    public required string Id { get; set; }
    public string Target { get; set; } = "";
    public int TimeoutMs { get; set; } = 6000;
    public string[] Types { get; set; } = [];
    public bool Enabled { get; set; } = true;
}

public class Visit
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string Network { get; set; }
    public DateTime Expires { get; set; }
    public DateTime NextAdmission { get; set; }
    public bool Revoked { get; set; }
}
