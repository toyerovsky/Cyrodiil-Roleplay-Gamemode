namespace CyrodiilRP.Server.Specializations;

// The registrar's freelance trade permit as the reader stands to it: their Mercantile against what the Imperial office
// asks, its price, whether they carry one already, and the auction house's terms without one and with one.
internal sealed record MentorPermitView(int Mercantile, int Needed, int Price, bool Holding, int FreeLots, int FreeCutPercent, int Lots,
    int CutPercent);
