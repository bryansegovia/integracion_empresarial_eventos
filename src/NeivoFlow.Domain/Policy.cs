public static class Policy
{
    public static string Result(int status, int attempt) => status switch
    {
        >= 200 and < 300 => "Completed",
        408 or 429 or >= 500 when attempt < 3 => "Retrying",
        _ => "DeadLetter"
    };
}
