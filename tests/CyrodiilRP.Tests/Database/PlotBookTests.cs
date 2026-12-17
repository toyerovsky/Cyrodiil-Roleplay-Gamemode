using CyrodiilRP.Data;
using CyrodiilRP.Data.Building;
using CyrodiilRP.Data.Characters;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CyrodiilRP.Tests.Database;

public sealed class PlotBookTests(PostgresFixture pg) : IClassFixture<PostgresFixture>
{
    private static readonly DateTimeOffset Now = Seeds.Now;

    [Fact]
    public async Task A_plot_and_its_pieces_are_read_back_as_they_were_written()
    {
        var plot = await AddPlotAsync();
        var piece = await AddPieceAsync(plot, "furniture.table");

        var read = Assert.Single(await pg.RunAsync(db => PlotBook.LoadPlotsAsync(db, default)), p => p.Id == plot);
        Assert.Equal([3, -7, 12, 8], [read.FirstTileX, read.FirstTileY, read.Width, read.Depth]);
        Assert.Equal([105.5f, 1500f], [read.GroundZ, read.Height]);
        Assert.Equal(PlotKind.Industrial, read.Kind);
        Assert.Equal([2500, 40], [read.Price, read.WeeklyTax]);
        Assert.Null(read.OwnerCharacterId);
        var placed = Assert.Single(await pg.RunAsync(db => PlotBook.LoadObjectsAsync(db, default)), o => o.Id == piece);
        Assert.Equal(plot, placed.PlotId);
        Assert.Equal("furniture.table", placed.Piece);
        Assert.Equal(PlotObjectState.Built, placed.State);
        Assert.Equal([10f, 20f, 30f, 90f], [placed.X, placed.Y, placed.Z, placed.Yaw]);
    }

    [Fact]
    public async Task A_piece_that_is_the_game_s_own_object_keeps_its_ref_id_and_a_mesh_none()
    {
        var plot = await AddPlotAsync();
        var chair = await pg.RunAsync(db => PlotBook.AddObjectAsync(db, new PlotObject
        {
            PlotId = plot,
            Piece = "furniture.chair",
            State = PlotObjectState.Built,
            RefId = 0xFF000123,
            PlacedByRef = "account:test",
            PlacedAt = Now,
        }, default));
        var mesh = await AddPieceAsync(plot, "furniture.table");

        var read = await pg.RunAsync(db => PlotBook.LoadObjectsAsync(db, default));
        Assert.Equal(0xFF000123, read.Single(o => o.Id == chair).RefId);
        Assert.Null(read.Single(o => o.Id == mesh).RefId);
    }

    [Fact]
    public async Task A_piece_moved_keeps_its_id_and_a_gone_one_says_so()
    {
        var plot = await AddPlotAsync();
        var piece = await AddPieceAsync(plot, "fence.post");

        Assert.True(await pg.RunAsync(db => PlotBook.MoveObjectAsync(db, new PlotObjectMove(piece, 1f, 2f, 3f, 0f, 45f, 0f), default)));
        Assert.True(await pg.RunAsync(db => PlotBook.RemoveObjectAsync(db, piece, default)));
        Assert.False(await pg.RunAsync(db => PlotBook.MoveObjectAsync(db, new PlotObjectMove(piece, 1f, 2f, 3f, 0f, 45f, 0f), default)));
        Assert.False(await pg.RunAsync(db => PlotBook.RemoveObjectAsync(db, piece, default)));
    }

    [Fact]
    public async Task A_sign_moved_is_read_back_where_it_was_moved_and_a_gone_plot_says_so()
    {
        var plot = await AddPlotAsync();

        Assert.True(await pg.RunAsync(db => PlotBook.MoveSignAsync(db, plot, 10f, 20f, 30f, 90f, default)));
        var moved = Assert.Single(await pg.RunAsync(db => PlotBook.LoadPlotsAsync(db, default)), p => p.Id == plot);
        Assert.Equal([10f, 20f, 30f, 90f], [moved.SignX, moved.SignY, moved.SignZ, moved.SignYaw]);

        Assert.True(await pg.RunAsync(db => PlotBook.RemovePlotAsync(db, plot, default)));
        Assert.False(await pg.RunAsync(db => PlotBook.MoveSignAsync(db, plot, 10f, 20f, 30f, 90f, default)));
    }

    [Fact]
    public async Task A_plot_is_bought_once_and_neither_a_second_buyer_nor_a_gone_plot_gets_it()
    {
        var first = await Seeds.CreateCharacterAsync(pg.Factory);
        var second = await Seeds.CreateCharacterAsync(pg.Factory);
        var plot = await AddPlotAsync();

        Assert.True(await pg.RunAsync(db => PlotBook.BuyAsync(db, plot, null, first.Id, default)));
        Assert.False(await pg.RunAsync(db => PlotBook.BuyAsync(db, plot, null, second.Id, default)));
        Assert.False(await pg.RunAsync(db => PlotBook.BuyAsync(db, plot, first.Id, second.Id, default)));
        Assert.Equal(first.Id, await pg.RunAsync(db => db.Plots.Where(p => p.Id == plot).Select(p => p.OwnerCharacterId).SingleAsync()));
        Assert.False(await pg.RunAsync(db => db.Plots.Where(p => p.Id == plot).Select(p => p.ForSale).SingleAsync()));

        Assert.True(await pg.RunAsync(db => PlotBook.RemovePlotAsync(db, plot, default)));
        Assert.False(await pg.RunAsync(db => PlotBook.BuyAsync(db, plot, null, second.Id, default)));
    }

    [Fact]
    public async Task An_owner_offers_their_plot_and_its_buyer_takes_it_with_its_pieces_but_without_the_sellers_builders_or_share()
    {
        var seller = await Seeds.CreateCharacterAsync(pg.Factory);
        var buyer = await Seeds.CreateCharacterAsync(pg.Factory);
        var builder = await Seeds.CreateCharacterAsync(pg.Factory);
        var plot = await AddPlotAsync();
        var piece = await AddPieceAsync(plot, "fence.post");
        Assert.True(await pg.RunAsync(db => PlotBook.BuyAsync(db, plot, null, seller.Id, default)));
        Assert.True(await pg.RunAsync(db => PlotBook.AddBuilderAsync(db, plot, builder.Id, Now, default)));
        Assert.True(await pg.RunAsync(db => PlotBook.SetSharedWithFactionAsync(db, plot, true, default)));

        Assert.False(await pg.RunAsync(db => PlotBook.SetSaleAsync(db, plot, buyer.Id, true, 900, default)));
        Assert.True(await pg.RunAsync(db => PlotBook.SetSaleAsync(db, plot, seller.Id, true, 900, default)));
        Assert.True(await pg.RunAsync(db => PlotBook.BuyAsync(db, plot, seller.Id, buyer.Id, default)));

        var sold = await pg.RunAsync(db => db.Plots.AsNoTracking().SingleAsync(p => p.Id == plot));
        Assert.Equal(buyer.Id, sold.OwnerCharacterId);
        Assert.Equal(900, sold.Price);
        Assert.False(sold.ForSale);
        Assert.False(sold.SharedWithFaction);
        Assert.False(await pg.RunAsync(db => db.PlotBuilders.AnyAsync(b => b.PlotId == plot)));
        Assert.True(await pg.RunAsync(db => db.PlotObjects.AnyAsync(o => o.Id == piece)));

        Assert.False(await pg.RunAsync(db => PlotBook.BuyAsync(db, plot, buyer.Id, seller.Id, default)));
        Assert.True(await pg.RunAsync(db => PlotBook.SetSaleAsync(db, plot, buyer.Id, true, 1200, default)));
        Assert.True(await pg.RunAsync(db => PlotBook.SetSaleAsync(db, plot, buyer.Id, false, 1200, default)));
        Assert.False(await pg.RunAsync(db => PlotBook.BuyAsync(db, plot, buyer.Id, seller.Id, default)));
    }

    [Fact]
    public async Task What_was_paid_for_a_piece_is_kept_with_it()
    {
        var plot = await AddPlotAsync();
        var piece = await pg.RunAsync(db => PlotBook.AddObjectAsync(db, new PlotObject
        {
            PlotId = plot,
            Piece = "house.frame-small",
            State = PlotObjectState.Built,
            PlacedByRef = "account:test",
            PlacedAt = Now,
            Paid = "iron:1,plank:12",
        }, default));

        var stored = Assert.Single(await pg.RunAsync(db => PlotBook.LoadObjectsAsync(db, default)), o => o.Id == piece);
        Assert.Equal("iron:1,plank:12", stored.Paid);
    }

    [Fact]
    public async Task A_game_object_made_again_is_read_back_under_its_new_ref_id_and_a_gone_piece_says_so()
    {
        var plot = await AddPlotAsync();
        var piece = await AddPieceAsync(plot, "fence.post");

        Assert.True(await pg.RunAsync(db => PlotBook.SetObjectRefAsync(db, piece, 0xFF000456, default)));
        var made = Assert.Single(await pg.RunAsync(db => PlotBook.LoadObjectsAsync(db, default)), o => o.Id == piece);
        Assert.Equal(0xFF000456, made.RefId);

        Assert.True(await pg.RunAsync(db => PlotBook.RemoveObjectAsync(db, piece, default)));
        Assert.False(await pg.RunAsync(db => PlotBook.SetObjectRefAsync(db, piece, 0xFF000457, default)));
    }

    [Fact]
    public async Task A_moved_piece_is_read_back_where_it_was_moved()
    {
        var plot = await AddPlotAsync();
        var piece = await AddPieceAsync(plot, "fence.post");

        await pg.RunAsync(db => PlotBook.MoveObjectAsync(db, new PlotObjectMove(piece, 1f, 2f, 3f, 0f, 45f, 0f), default));

        var moved = Assert.Single(await pg.RunAsync(db => PlotBook.LoadObjectsAsync(db, default)), o => o.Id == piece);
        Assert.Equal([1f, 2f, 3f, 45f], [moved.X, moved.Y, moved.Z, moved.Yaw]);
    }

    [Fact]
    public async Task A_plot_taken_away_takes_its_pieces_along_and_a_second_removal_says_it_was_gone()
    {
        var plot = await AddPlotAsync();
        var piece = await AddPieceAsync(plot, "house.tent-1");

        Assert.True(await pg.RunAsync(db => PlotBook.RemovePlotAsync(db, plot, default)));
        Assert.False(await pg.RunAsync(db => PlotBook.RemovePlotAsync(db, plot, default)));

        Assert.False(await pg.RunAsync(db => db.PlotObjects.AnyAsync(o => o.Id == piece)));
    }

    [Fact]
    public async Task A_plot_whose_owner_is_deleted_is_for_sale_again()
    {
        var owner = await Seeds.CreateCharacterAsync(pg.Factory);
        var plot = await AddPlotAsync();
        await pg.RunAsync(db => db.Plots.Where(p => p.Id == plot).ExecuteUpdateAsync(set => set.SetProperty(p => p.OwnerCharacterId, owner.Id)));

        await pg.RunAsync(db => db.Characters.Where(c => c.Id == owner.Id).ExecuteDeleteAsync());

        Assert.Null(await pg.RunAsync(db => db.Plots.Where(p => p.Id == plot).Select(p => p.OwnerCharacterId).SingleAsync()));
    }

    [Fact]
    public async Task A_piece_taken_apart_gives_way_to_its_parts_and_a_gone_one_writes_nothing()
    {
        var plot = await AddPlotAsync();
        var house = await AddPieceAsync(plot, "house.lower-1");

        Assert.True(await pg.RunAsync(db => PlotBook.ReplaceObjectAsync(db, house, [Part(plot, "kit.wall_a", 5f), Part(plot, "kit.roof_a", 15f)], default)));
        var read = await pg.RunAsync(db => PlotBook.LoadObjectsAsync(db, default));
        Assert.DoesNotContain(read, o => o.Id == house);
        var roof = Assert.Single(read, o => o.PlotId == plot && o.Piece == "kit.roof_a");
        Assert.Equal([15f, 2f], [roof.Pitch, roof.Roll]);

        Assert.False(await pg.RunAsync(db => PlotBook.ReplaceObjectAsync(db, house, [Part(plot, "kit.door_a", 0f)], default)));
        Assert.DoesNotContain(await pg.RunAsync(db => PlotBook.LoadObjectsAsync(db, default)), o => o.Piece == "kit.door_a");
    }

    [Fact]
    public async Task Pieces_moved_or_removed_together_all_change_or_none_does()
    {
        var plot = await AddPlotAsync();
        var table = await AddPieceAsync(plot, "furniture.table");
        var chair = await AddPieceAsync(plot, "furniture.chair");

        Assert.True(await pg.RunAsync(db => PlotBook.MoveObjectsAsync(db,
            [new PlotObjectMove(table, 10f, 20f, 30f, 15f, 90f, -30f), new PlotObjectMove(chair, 40f, 50f, 60f, 0f, 180f, 0f)], default)));
        var read = await pg.RunAsync(db => PlotBook.LoadObjectsAsync(db, default));
        var moved = read.Single(o => o.Id == table);
        Assert.Equal([10f, 20f, 30f, 15f, 90f, -30f], [moved.X, moved.Y, moved.Z, moved.Pitch, moved.Yaw, moved.Roll]);

        Assert.False(await pg.RunAsync(db => PlotBook.MoveObjectsAsync(db,
            [new PlotObjectMove(table, 1f, 1f, 1f, 0f, 0f, 0f), new PlotObjectMove(-1, 1f, 1f, 1f, 0f, 0f, 0f)], default)));
        Assert.Equal(10f, (await pg.RunAsync(db => PlotBook.LoadObjectsAsync(db, default))).Single(o => o.Id == table).X);

        Assert.False(await pg.RunAsync(db => PlotBook.RemoveObjectsAsync(db, [table, -1], default)));
        Assert.Contains(await pg.RunAsync(db => PlotBook.LoadObjectsAsync(db, default)), o => o.Id == table);
        Assert.True(await pg.RunAsync(db => PlotBook.RemoveObjectsAsync(db, [table, chair], default)));
        Assert.DoesNotContain(await pg.RunAsync(db => PlotBook.LoadObjectsAsync(db, default)), o => o.Id == table || o.Id == chair);
    }

    [Fact]
    public async Task Pieces_are_walked_through_or_block_the_way_as_the_architect_says()
    {
        var plot = await AddPlotAsync();
        var hay = await AddPieceAsync(plot, "farm.hay");
        var well = await AddPieceAsync(plot, "farm.well");

        Assert.Equal(2, await pg.RunAsync(db => PlotBook.SetCollisionAsync(db, [hay, well, -1], false, default)));
        var read = await pg.RunAsync(db => PlotBook.LoadObjectsAsync(db, default));
        Assert.False(read.Single(o => o.Id == hay).Collides);
        Assert.False(read.Single(o => o.Id == well).Collides);

        Assert.Equal(1, await pg.RunAsync(db => PlotBook.SetCollisionAsync(db, [hay], true, default)));
        Assert.True((await pg.RunAsync(db => PlotBook.LoadObjectsAsync(db, default))).Single(o => o.Id == hay).Collides);
    }

    private static PlotObject Part(long plot, string piece, float pitch) => new()
    {
        PlotId = plot,
        Piece = piece,
        Pitch = pitch,
        Yaw = 90f,
        Roll = 2f,
        State = PlotObjectState.Built,
        PlacedByRef = "account:test",
        PlacedAt = Now,
    };

    [Fact]
    public async Task A_plot_has_a_size_and_gold_of_0_or_more_and_a_piece_has_a_key()
    {
        var plot = await AddPlotAsync();

        await AssertRefusedByAsync("ck_plots_size", db => db.Database.ExecuteSqlInterpolatedAsync($"UPDATE plots SET width = 0 WHERE id = {plot}"));
        await AssertRefusedByAsync("ck_plots_size", db => db.Database.ExecuteSqlInterpolatedAsync($"UPDATE plots SET height = 0 WHERE id = {plot}"));
        await AssertRefusedByAsync("ck_plots_gold", db => db.Database.ExecuteSqlInterpolatedAsync($"UPDATE plots SET price = -1 WHERE id = {plot}"));
        await AssertRefusedByAsync("ck_plots_gold", db => db.Database.ExecuteSqlInterpolatedAsync($"UPDATE plots SET weekly_tax = -1 WHERE id = {plot}"));
        await AssertRefusedByAsync("ck_plot_objects_piece", db => db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO plot_objects (plot_id, piece, x, y, z, pitch, yaw, roll, state, placed_by_ref, placed_at)
            VALUES ({plot}, {""}, 0, 0, 0, 0, 0, 0, {"Built"}, {"account:test"}, {Now})
            """));
    }

    [Fact]
    public async Task A_builder_is_let_build_once_read_back_by_name_and_goes_with_the_plot_or_when_let_go()
    {
        var plot = await AddPlotAsync();
        var builder = await Seeds.CreateCharacterAsync(pg.Factory);

        Assert.True(await pg.RunAsync(db => PlotBook.AddBuilderAsync(db, plot, builder.Id, Now, default)));
        Assert.False(await pg.RunAsync(db => PlotBook.AddBuilderAsync(db, plot, builder.Id, Now, default)));
        var read = Assert.Single(await pg.RunAsync(db => PlotBook.LoadBuildersAsync(db, default)), b => b.PlotId == plot);
        Assert.Equal(new PlotBuilderName(plot, builder.Id, $"{builder.FirstName} {builder.LastName}"), read);

        Assert.True(await pg.RunAsync(db => PlotBook.SetSharedWithFactionAsync(db, plot, true, default)));
        Assert.True(Assert.Single(await pg.RunAsync(db => PlotBook.LoadPlotsAsync(db, default)), p => p.Id == plot).SharedWithFaction);

        Assert.True(await pg.RunAsync(db => PlotBook.RemoveBuilderAsync(db, plot, builder.Id, default)));
        Assert.False(await pg.RunAsync(db => PlotBook.RemoveBuilderAsync(db, plot, builder.Id, default)));

        Assert.True(await pg.RunAsync(db => PlotBook.AddBuilderAsync(db, plot, builder.Id, Now, default)));
        Assert.True(await pg.RunAsync(db => PlotBook.RemovePlotAsync(db, plot, default)));
        Assert.DoesNotContain(await pg.RunAsync(db => PlotBook.LoadBuildersAsync(db, default)), b => b.PlotId == plot);
        Assert.False(await pg.RunAsync(db => PlotBook.SetSharedWithFactionAsync(db, plot, false, default)));
    }

    [Fact]
    public async Task The_staff_give_a_plot_an_owner_or_none_and_set_its_terms_and_a_character_is_found_by_name_or_id()
    {
        var plot = await AddPlotAsync();
        var owner = await Seeds.CreateCharacterAsync(pg.Factory);
        var fullName = $"{owner.FirstName} {owner.LastName}";

        Assert.Equal(new CharacterName(owner.Id, fullName), await pg.RunAsync(db => CharacterBook.FindByNameAsync(db, $"  {fullName.ToUpperInvariant()} ", default)));
        Assert.Equal(new CharacterName(owner.Id, fullName), await pg.RunAsync(db => CharacterBook.FindByIdAsync(db, owner.Id, default)));
        Assert.Null(await pg.RunAsync(db => CharacterBook.FindByNameAsync(db, "Nobody Here", default)));
        Assert.Equal([new CharacterName(owner.Id, fullName)], await pg.RunAsync(db => CharacterBook.ListNamesAsync(db, [owner.Id, -1], default)));

        Assert.True(await pg.RunAsync(db => PlotBook.SetOwnerAsync(db, plot, owner.Id, default)));
        Assert.True(await pg.RunAsync(db => PlotBook.SetTermsAsync(db, plot, new PlotTerms(PlotKind.Industrial, 0, 0, 2500f, ForSale: false), default)));
        var read = Assert.Single(await pg.RunAsync(db => PlotBook.LoadPlotsAsync(db, default)), p => p.Id == plot);
        Assert.Equal(owner.Id, read.OwnerCharacterId);
        Assert.Equal(PlotKind.Industrial, read.Kind);
        Assert.Equal(0, read.Price);
        Assert.Equal(0, read.WeeklyTax);
        Assert.Equal(2500f, read.Height);
        Assert.False(read.ForSale);

        Assert.True(await pg.RunAsync(db => PlotBook.SetOwnerAsync(db, plot, null, default)));
        Assert.Null(Assert.Single(await pg.RunAsync(db => PlotBook.LoadPlotsAsync(db, default)), p => p.Id == plot).OwnerCharacterId);
        Assert.False(await pg.RunAsync(db => PlotBook.SetOwnerAsync(db, -1, null, default)));
        Assert.False(await pg.RunAsync(db => PlotBook.SetTermsAsync(db, -1, new PlotTerms(PlotKind.Residential, 1, 1, 100f, ForSale: true), default)));
    }

    [Fact]
    public async Task A_stray_is_kept_once_until_taken_away_and_one_waited_for_too_long_is_dropped()
    {
        const long fresh = 4293918899;
        const long old = 4293918900;
        await pg.RunAsync(db => PlotBook.AddStraysAsync(db, [old], Now - TimeSpan.FromDays(40), default));

        Assert.Equal(1, await pg.RunAsync(db => PlotBook.AddStraysAsync(db, [fresh, fresh], Now, default)));
        Assert.Equal(0, await pg.RunAsync(db => PlotBook.AddStraysAsync(db, [fresh], Now, default)));
        Assert.Equal([fresh], await pg.RunAsync(db => PlotBook.TakeStraysAsync(db, Now - TimeSpan.FromDays(30), default)));

        Assert.Equal(1, await pg.RunAsync(db => PlotBook.RemoveStrayAsync(db, fresh, default)));
        Assert.Empty(await pg.RunAsync(db => PlotBook.TakeStraysAsync(db, Now - TimeSpan.FromDays(30), default)));
    }

    [Fact]
    public async Task A_home_is_one_a_plot_with_an_interior_and_no_tiles_and_goes_with_its_plot()
    {
        var plot = await AddPlotAsync();
        var home = await AddHomeAsync(plot, "bruma");

        var read = Assert.Single(await pg.RunAsync(db => PlotBook.LoadPlotsAsync(db, default)), p => p.Id == home);
        Assert.Equal(plot, read.HomeOf);
        Assert.Equal("bruma", read.Interior);
        Assert.Equal([0, 0], [read.Width, read.Depth]);
        Assert.Null(Assert.Single(await pg.RunAsync(db => PlotBook.LoadPlotsAsync(db, default)), p => p.Id == plot).HomeOf);

        await AssertRefusedByAsync("ix_plots_home_of", db => PlotBook.AddPlotAsync(db, Home(plot, "bravil"), default));
        await AssertRefusedByAsync("ck_plots_home", db => db.Database.ExecuteSqlInterpolatedAsync($"UPDATE plots SET interior = NULL WHERE id = {home}"));
        await AssertRefusedByAsync("ck_plots_home", db => db.Database.ExecuteSqlInterpolatedAsync($"UPDATE plots SET interior = {"bruma"} WHERE id = {plot}"));
        await AssertRefusedByAsync("ck_plots_size", db => db.Database.ExecuteSqlInterpolatedAsync($"UPDATE plots SET height = 0 WHERE id = {home}"));

        var piece = await AddPieceAsync(home, "furniture.table");
        Assert.True(await pg.RunAsync(db => PlotBook.RemovePlotAsync(db, plot, default)));
        Assert.DoesNotContain(await pg.RunAsync(db => PlotBook.LoadPlotsAsync(db, default)), p => p.Id == home);
        Assert.DoesNotContain(await pg.RunAsync(db => PlotBook.LoadObjectsAsync(db, default)), o => o.Id == piece);
    }

    [Fact]
    public async Task A_home_changes_its_interior_only_while_nothing_stands_in_it()
    {
        var plot = await AddPlotAsync();
        var home = await AddHomeAsync(plot, "bruma");

        Assert.True(await pg.RunAsync(db => PlotBook.SetInteriorAsync(db, home, "bravil", "L_PersistentDungeon-2FF48", -309.7f, default)));
        var changed = Assert.Single(await pg.RunAsync(db => PlotBook.LoadPlotsAsync(db, default)), p => p.Id == home);
        Assert.Equal("bravil", changed.Interior);
        Assert.Equal("L_PersistentDungeon-2FF48", changed.Area);
        Assert.Equal(-309.7f, changed.GroundZ);

        await AddPieceAsync(home, "furniture.table");
        Assert.False(await pg.RunAsync(db => PlotBook.SetInteriorAsync(db, home, "bruma", "L_PersistentDungeon-302EA", 0f, default)));
        Assert.False(await pg.RunAsync(db => PlotBook.SetInteriorAsync(db, plot, "bruma", "L_PersistentDungeon-302EA", 0f, default)));
    }

    [Fact]
    public async Task A_character_is_inside_one_home_at_a_time_until_let_out_or_the_home_goes()
    {
        var character = await Seeds.CreateCharacterAsync(pg.Factory);
        var plot = await AddPlotAsync();
        var home = await AddHomeAsync(plot, "bruma");
        var other = await AddHomeAsync(await AddPlotAsync(), "bravil");

        await pg.RunAsync(db => PlotBook.PutVisitAsync(db, character.Id, home, Now, default));
        await pg.RunAsync(db => PlotBook.PutVisitAsync(db, character.Id, other, Now, default));
        Assert.Equal(other, Assert.Single(await pg.RunAsync(db => PlotBook.LoadVisitsAsync(db, default)), v => v.CharacterId == character.Id).PlotId);

        Assert.Equal(1, await pg.RunAsync(db => PlotBook.RemoveVisitAsync(db, character.Id, default)));
        Assert.DoesNotContain(await pg.RunAsync(db => PlotBook.LoadVisitsAsync(db, default)), v => v.CharacterId == character.Id);

        await pg.RunAsync(db => PlotBook.PutVisitAsync(db, character.Id, home, Now, default));
        Assert.True(await pg.RunAsync(db => PlotBook.RemovePlotAsync(db, plot, default)));
        Assert.DoesNotContain(await pg.RunAsync(db => PlotBook.LoadVisitsAsync(db, default)), v => v.CharacterId == character.Id);
    }

    private Task<long> AddHomeAsync(long plot, string interior) => pg.RunAsync(db => PlotBook.AddPlotAsync(db, Home(plot, interior), default));

    private static Plot Home(long plot, string interior) => new()
    {
        Area = "L_PersistentDungeon-302EA",
        GroundZ = -223f,
        Height = 1500f,
        Kind = PlotKind.Residential,
        ForSale = false,
        HomeOf = plot,
        Interior = interior,
        MadeByRef = "account:test",
        MadeAt = Now,
    };

    private Task<long> AddPlotAsync() => pg.RunAsync(db => PlotBook.AddPlotAsync(db, new Plot
    {
        Area = "L_Tamriel",
        FirstTileX = 3,
        FirstTileY = -7,
        Width = 12,
        Depth = 8,
        GroundZ = 105.5f,
        Height = 1500f,
        Kind = PlotKind.Industrial,
        Price = 2500,
        WeeklyTax = 40,
        SignX = 548f,
        SignY = -1280f,
        SignZ = 105.5f,
        SignYaw = 225f,
        MadeByRef = "account:test",
        MadeAt = Now,
    }, default));

    private Task<long> AddPieceAsync(long plot, string piece) => pg.RunAsync(db => PlotBook.AddObjectAsync(db, new PlotObject
    {
        PlotId = plot,
        Piece = piece,
        X = 10f,
        Y = 20f,
        Z = 30f,
        Yaw = 90f,
        State = PlotObjectState.Built,
        PlacedByRef = "account:test",
        PlacedAt = Now,
    }, default));

    // A raw write throws the database's refusal, a save through EF wraps it.
    private async Task AssertRefusedByAsync(string constraint, Func<CyrodiilContext, Task> write)
    {
        var thrown = await Assert.ThrowsAnyAsync<Exception>(() => pg.RunAsync(write));
        var refusal = Assert.IsType<PostgresException>(thrown as PostgresException ?? thrown.InnerException);
        Assert.Equal(constraint, refusal.ConstraintName);
    }
}
