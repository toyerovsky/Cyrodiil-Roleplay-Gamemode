using CyrodiilRP.Server.Building;

namespace CyrodiilRP.Tests.Building;

public sealed class MaterialBillTests
{
    [Fact]
    public void A_bill_keeps_each_material_once_in_order_and_reads_back_what_it_wrote()
    {
        var bill = MaterialBill.Of([new MaterialAmount("plank", 2), new MaterialAmount("iron", 1), new MaterialAmount("plank", 1), new MaterialAmount("stone", 0)]);

        Assert.Equal("iron:1,plank:3", bill.Format());
        Assert.Equal(bill, MaterialBill.Parse(bill.Format()));
        Assert.Equal(MaterialBill.Empty, MaterialBill.Parse(string.Empty));
        Assert.Equal(3, bill.CountOf("plank"));
        Assert.Equal(0, bill.CountOf("stone"));
    }

    [Fact]
    public void Half_comes_back_rounded_down_and_bills_add_up()
    {
        var bill = MaterialBill.Of(new Dictionary<string, int> { ["plank"] = 5, ["iron"] = 1, ["stone"] = 2 });

        Assert.Equal("plank:2,stone:1", bill.Half().Format());
        Assert.Equal("iron:1,plank:7,stone:3", bill.Plus(bill.Half()).Format());
        Assert.True(MaterialBill.Of(new Dictionary<string, int> { ["iron"] = 1 }).Half().IsEmpty);
    }

    [Theory]
    [InlineData("plank")]
    [InlineData("plank:")]
    [InlineData(":2")]
    [InlineData("plank:0")]
    [InlineData("plank:-1")]
    [InlineData("plank:2,")]
    public void A_stored_bill_that_does_not_read_is_never_guessed(string stored) =>
        Assert.Throws<FormatException>(() => MaterialBill.Parse(stored));

    [Fact]
    public void A_material_item_is_a_game_form_or_a_custom_item_by_its_key()
    {
        Assert.True(MaterialItems.IsForm("0x00025946", out var form));
        Assert.Equal(0x25946u, form);
        Assert.True(MaterialItems.IsCustom("custom:jobs.firewood", out var key));
        Assert.Equal("jobs.firewood", key);
        Assert.False(MaterialItems.IsItem("0x0"));
        Assert.False(MaterialItems.IsItem("custom:"));
        Assert.False(MaterialItems.IsItem("planks"));
    }
}
