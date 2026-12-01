namespace CyrodiilRP.Data.Building;

// What the staff set on a plot: its kind, price and weekly tax in gold, how high it is built in centimetres, and whether
// it is for sale while nobody owns it.
public sealed record PlotTerms(PlotKind Kind, int Price, int WeeklyTax, float Height, bool ForSale);
