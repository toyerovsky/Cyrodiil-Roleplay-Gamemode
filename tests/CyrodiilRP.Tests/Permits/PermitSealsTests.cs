using CyrodiilRP.Data;
using CyrodiilRP.Server.Permits;
using CyrodiilRP.Tests.Fakes;

namespace CyrodiilRP.Tests.Permits;

public sealed class PermitSealsTests
{
    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    [Fact]
    public void The_mod_ships_a_seal_for_the_imperial_office_and_every_city_and_no_other()
    {
        var folder = Path.Combine(Repository.Root, "src", "CyrodiilRP.Server", "Permits", "Seals");
        var expected = Enum.GetValues<MerchantCity>().Select(city => $"seal-{PermitSeals.FileName(city)}.png").Append("seal-freelance.png").Order();

        Assert.Equal(expected, Directory.GetFiles(folder).Select(Path.GetFileName).Order());
        Assert.All(Directory.GetFiles(folder), file => Assert.True(File.ReadAllBytes(file).AsSpan().StartsWith(PngSignature), file));
    }

    [Fact]
    public void The_server_build_carries_the_seals_beside_its_dll()
        => Assert.Equal(10, Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "seals"), "seal-*.png").Length);
}
