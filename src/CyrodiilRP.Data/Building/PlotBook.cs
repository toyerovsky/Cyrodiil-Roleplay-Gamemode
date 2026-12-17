using Microsoft.EntityFrameworkCore;

namespace CyrodiilRP.Data.Building;

public static class PlotBook
{
    // The longest key a piece of the building catalogue may have.
    public const int MostPieceLength = ColumnLengths.PieceKey;

    public static Task<List<Plot>> LoadPlotsAsync(CyrodiilContext db, CancellationToken ct) =>
        db.Plots.AsNoTracking().OrderBy(p => p.Id).ToListAsync(ct);

    public static Task<List<PlotObject>> LoadObjectsAsync(CyrodiilContext db, CancellationToken ct) =>
        db.PlotObjects.AsNoTracking().OrderBy(o => o.Id).ToListAsync(ct);

    public static Task<List<PlotBuilderName>> LoadBuildersAsync(CyrodiilContext db, CancellationToken ct) =>
        (from builder in db.PlotBuilders.AsNoTracking()
         join character in db.Characters on builder.CharacterId equals character.Id
         orderby builder.PlotId, character.FirstName, character.LastName
         select new PlotBuilderName(builder.PlotId, builder.CharacterId, character.FirstName + " " + character.LastName))
        .ToListAsync(ct);

    // The ones waited for since before notBefore are dropped first: their objects are gone some other way.
    public static async Task<List<long>> TakeStraysAsync(CyrodiilContext db, DateTimeOffset notBefore, CancellationToken ct)
    {
        await db.StrayReferences.Where(s => s.Since < notBefore).ExecuteDeleteAsync(ct);
        return await db.StrayReferences.AsNoTracking().Select(s => s.RefId).ToListAsync(ct);
    }

    // The ones written already stay as they were. How many were added.
    public static async Task<int> AddStraysAsync(CyrodiilContext db, IReadOnlyList<long> refIds, DateTimeOffset at, CancellationToken ct)
    {
        var known = await db.StrayReferences.Where(s => refIds.Contains(s.RefId)).Select(s => s.RefId).ToListAsync(ct);
        db.StrayReferences.AddRange(refIds.Except(known).Distinct().Select(refId => new StrayReference { RefId = refId, Since = at }));
        return await db.SaveChangesAsync(ct);
    }

    public static Task<int> RemoveStrayAsync(CyrodiilContext db, long refId, CancellationToken ct) =>
        db.StrayReferences.Where(s => s.RefId == refId).ExecuteDeleteAsync(ct);

    // False when the character builds there already.
    public static async Task<bool> AddBuilderAsync(CyrodiilContext db, long plotId, long characterId, DateTimeOffset at, CancellationToken ct)
    {
        if (await db.PlotBuilders.AnyAsync(b => b.PlotId == plotId && b.CharacterId == characterId, ct))
            return false;

        db.PlotBuilders.Add(new PlotBuilder { PlotId = plotId, CharacterId = characterId, AddedAt = at });
        await db.SaveChangesAsync(ct);
        return true;
    }

    // False when the character did not build there.
    public static async Task<bool> RemoveBuilderAsync(CyrodiilContext db, long plotId, long characterId, CancellationToken ct) =>
        await db.PlotBuilders.Where(b => b.PlotId == plotId && b.CharacterId == characterId).ExecuteDeleteAsync(ct) > 0;

    // Null: nobody owns it. False when the plot was gone already.
    // A plot given to a character is off sale, as one bought is; one taken from its owner keeps what the staff set.
    public static async Task<bool> SetOwnerAsync(CyrodiilContext db, long plotId, long? characterId, CancellationToken ct) =>
        characterId is null
            ? await db.Plots.Where(p => p.Id == plotId).ExecuteUpdateAsync(set => set.SetProperty(p => p.OwnerCharacterId, characterId), ct) > 0
            : await db.Plots.Where(p => p.Id == plotId)
                .ExecuteUpdateAsync(set => set.SetProperty(p => p.OwnerCharacterId, characterId).SetProperty(p => p.ForSale, false), ct) > 0;

    // False when the plot was gone already.
    public static async Task<bool> SetTermsAsync(CyrodiilContext db, long plotId, PlotTerms terms, CancellationToken ct) =>
        await db.Plots.Where(p => p.Id == plotId)
            .ExecuteUpdateAsync(set => set.SetProperty(p => p.Kind, terms.Kind).SetProperty(p => p.Price, terms.Price)
                .SetProperty(p => p.WeeklyTax, terms.WeeklyTax).SetProperty(p => p.Height, terms.Height).SetProperty(p => p.ForSale, terms.ForSale), ct) > 0;

    // False when the plot was gone already.
    public static async Task<bool> SetSharedWithFactionAsync(CyrodiilContext db, long plotId, bool shared, CancellationToken ct) =>
        await db.Plots.Where(p => p.Id == plotId).ExecuteUpdateAsync(set => set.SetProperty(p => p.SharedWithFaction, shared), ct) > 0;

    public static async Task<long> AddPlotAsync(CyrodiilContext db, Plot plot, CancellationToken ct)
    {
        db.Plots.Add(plot);
        await db.SaveChangesAsync(ct);
        return plot.Id;
    }

    // A home's interior chosen anew, only while nothing stands in it: false otherwise, or when it was gone.
    public static async Task<bool> SetInteriorAsync(CyrodiilContext db, long homeId, string interior, string area, float groundZ, CancellationToken ct) =>
        await db.Plots.Where(p => p.Id == homeId && p.HomeOf != null && !db.PlotObjects.Any(o => o.PlotId == homeId))
            .ExecuteUpdateAsync(set => set.SetProperty(p => p.Interior, interior).SetProperty(p => p.Area, area).SetProperty(p => p.GroundZ, groundZ), ct) > 0;

    public static Task<List<HomeVisit>> LoadVisitsAsync(CyrodiilContext db, CancellationToken ct) => db.HomeVisits.AsNoTracking().ToListAsync(ct);

    // The character is inside that home now, whichever it was in before.
    public static async Task PutVisitAsync(CyrodiilContext db, long characterId, long homeId, DateTimeOffset at, CancellationToken ct)
    {
        if (await db.HomeVisits.Where(v => v.CharacterId == characterId)
                .ExecuteUpdateAsync(set => set.SetProperty(v => v.PlotId, homeId).SetProperty(v => v.EnteredAt, at), ct) > 0)
            return;

        db.HomeVisits.Add(new HomeVisit { CharacterId = characterId, PlotId = homeId, EnteredAt = at });
        await db.SaveChangesAsync(ct);
    }

    public static Task<int> RemoveVisitAsync(CyrodiilContext db, long characterId, CancellationToken ct) =>
        db.HomeVisits.Where(v => v.CharacterId == characterId).ExecuteDeleteAsync(ct);

    // Its pieces go with it. False when it was gone already.
    public static async Task<bool> RemovePlotAsync(CyrodiilContext db, long plotId, CancellationToken ct) =>
        await db.Plots.Where(p => p.Id == plotId).ExecuteDeleteAsync(ct) > 0;

    public static async Task<long> AddObjectAsync(CyrodiilContext db, PlotObject piece, CancellationToken ct)
    {
        db.PlotObjects.Add(piece);
        await db.SaveChangesAsync(ct);
        return piece.Id;
    }

    // False when it was gone already.
    public static async Task<bool> MoveObjectAsync(CyrodiilContext db, PlotObjectMove move, CancellationToken ct) =>
        await db.PlotObjects.Where(o => o.Id == move.ObjectId)
            .ExecuteUpdateAsync(set => set.SetProperty(o => o.X, move.X).SetProperty(o => o.Y, move.Y).SetProperty(o => o.Z, move.Z)
                .SetProperty(o => o.Pitch, move.Pitch).SetProperty(o => o.Yaw, move.Yaw).SetProperty(o => o.Roll, move.Roll), ct) > 0;

    public static async Task<bool> SetObjectRefAsync(CyrodiilContext db, long objectId, uint refId, CancellationToken ct) =>
        await db.PlotObjects.Where(o => o.Id == objectId).ExecuteUpdateAsync(set => set.SetProperty(o => o.RefId, (long?)refId), ct) > 0;

    // The piece goes and its parts come in one transaction: false, and nothing written, when it was gone already. The parts
    // get their ids.
    public static async Task<bool> ReplaceObjectAsync(CyrodiilContext db, long objectId, IReadOnlyList<PlotObject> parts, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (await db.PlotObjects.Where(o => o.Id == objectId).ExecuteDeleteAsync(ct) == 0)
            return false;

        db.PlotObjects.AddRange(parts);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return true;
    }

    // The plot written to the character while it is for sale: false when another owns it or it is gone.
    // The buyer takes the plot from its seller (null for one nobody owns), while the seller still has it up for sale (one
    // nobody owns is for sale unless the staff keep it off), off sale, unshared and with no builders left: false, and nothing
    // written, when it was sold or taken off sale meanwhile.
    public static async Task<bool> BuyAsync(CyrodiilContext db, long plotId, long? sellerCharacterId, long buyerCharacterId, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var bought = await db.Plots.Where(p => p.Id == plotId && p.OwnerCharacterId == sellerCharacterId && p.ForSale)
            .ExecuteUpdateAsync(set => set.SetProperty(p => p.OwnerCharacterId, buyerCharacterId).SetProperty(p => p.ForSale, false)
                .SetProperty(p => p.SharedWithFaction, false), ct) > 0;
        if (!bought)
            return false;

        await db.PlotBuilders.Where(b => b.PlotId == plotId).ExecuteDeleteAsync(ct);
        await transaction.CommitAsync(ct);
        return true;
    }

    // The owner puts their plot up for sale at the price, or takes it off: false when it is not theirs (any more).
    public static async Task<bool> SetSaleAsync(CyrodiilContext db, long plotId, long ownerCharacterId, bool forSale, int price, CancellationToken ct) =>
        await db.Plots.Where(p => p.Id == plotId && p.OwnerCharacterId == ownerCharacterId)
            .ExecuteUpdateAsync(set => set.SetProperty(p => p.ForSale, forSale).SetProperty(p => p.Price, price), ct) > 0;

    // False when it was gone already.
    public static async Task<bool> MoveSignAsync(CyrodiilContext db, long plotId, float x, float y, float z, float yaw, CancellationToken ct) =>
        await db.Plots.Where(p => p.Id == plotId)
            .ExecuteUpdateAsync(set => set.SetProperty(p => p.SignX, x).SetProperty(p => p.SignY, y).SetProperty(p => p.SignZ, z)
                .SetProperty(p => p.SignYaw, yaw), ct) > 0;

    // False when it was gone already.
    public static async Task<bool> RemoveObjectAsync(CyrodiilContext db, long objectId, CancellationToken ct) =>
        await db.PlotObjects.Where(o => o.Id == objectId).ExecuteDeleteAsync(ct) > 0;

    // Whether the pieces block whoever walks into them. How many there were to change.
    public static Task<int> SetCollisionAsync(CyrodiilContext db, IReadOnlyList<long> objectIds, bool collides, CancellationToken ct) =>
        db.PlotObjects.Where(o => objectIds.Contains(o.Id)).ExecuteUpdateAsync(set => set.SetProperty(o => o.Collides, collides), ct);

    // Every piece moves, or none: false, and nothing written, when one of them was gone already.
    public static async Task<bool> MoveObjectsAsync(CyrodiilContext db, IReadOnlyList<PlotObjectMove> moves, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        foreach (var move in moves)
        {
            if (!await MoveObjectAsync(db, move, ct))
                return false;
        }

        await transaction.CommitAsync(ct);
        return true;
    }

    // Every piece goes, or none: false, and nothing written, when one of them was gone already.
    public static async Task<bool> RemoveObjectsAsync(CyrodiilContext db, IReadOnlyList<long> objectIds, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (await db.PlotObjects.Where(o => objectIds.Contains(o.Id)).ExecuteDeleteAsync(ct) != objectIds.Count)
            return false;

        await transaction.CommitAsync(ct);
        return true;
    }
}
