namespace CyrodiilRP.Server;

// How often the items players dropped are cleared from the ground, and the warnings in the chat before it.
internal sealed class GroundSettings
{
    private const int SecondsPerMinute = 60;

    // 0: never.
    public int ClearEveryMinutes { get; set; } = 60;

    public List<int> WarnSeconds { get; set; } = [60, 10];

    public TimeSpan ClearEvery => TimeSpan.FromMinutes(ClearEveryMinutes);

    public bool Clears => ClearEveryMinutes > 0;

    // A wrong value stops the mod at start.
    public void RequireValid()
    {
        if (ClearEveryMinutes < 0)
            throw new InvalidOperationException($"server/config.json: ground.clearEveryMinutes is {ClearEveryMinutes}, below 0.");

        if (!Clears)
            return;

        var round = ClearEveryMinutes * SecondsPerMinute;
        foreach (var seconds in WarnSeconds)
        {
            if (seconds < 1 || seconds >= round)
                throw new InvalidOperationException(
                    $"server/config.json: ground.warnSeconds holds {seconds}, which is not between 1 and {round - 1} (a warning comes within the round).");
        }

        if (WarnSeconds.Distinct().Count() != WarnSeconds.Count)
            throw new InvalidOperationException("server/config.json: ground.warnSeconds holds the same warning twice.");
    }
}
