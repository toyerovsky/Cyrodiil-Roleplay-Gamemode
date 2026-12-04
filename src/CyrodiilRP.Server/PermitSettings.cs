namespace CyrodiilRP.Server;

// The trade permits. The freelance one is sold by the Imperial Registrar to a character whose Mercantile reaches
// freelanceMercantile, and the Imperial office takes it back from anyone whose Mercantile is below that, checking every
// checkSeconds.
internal sealed class PermitSettings
{
    public const int MostSkill = 100;
    public const int MostCheckSeconds = 3600;

    public int FreelanceMercantile { get; set; } = 50;

    public int FreelancePrice { get; set; } = 500;

    public int CheckSeconds { get; set; } = 60;

    public TimeSpan CheckEvery => TimeSpan.FromSeconds(CheckSeconds);

    // A wrong value stops the mod at start.
    public void Check()
    {
        if (FreelanceMercantile is < 0 or > MostSkill || FreelancePrice < 0 || CheckSeconds is < 1 or > MostCheckSeconds)
            throw new InvalidOperationException(
                $"permits in config.json: freelanceMercantile goes from 0 to {MostSkill}, freelancePrice from 0, checkSeconds from 1 to {MostCheckSeconds}.");
    }
}
