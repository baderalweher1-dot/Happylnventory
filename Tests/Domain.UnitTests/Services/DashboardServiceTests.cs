using Domain.Service;
using Domain.UnitTests.Infrastructure;
using FluentAssertions;

namespace Domain.UnitTests.Services;

public class DashboardServiceTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _countryId = Guid.NewGuid();

    public void Dispose() => _fixture.Dispose();

    // ---------- 1. GetWarehouseStatusesAsync ----------
    [Fact]
    public async Task GetWarehouseStatusesAsync_ReturnsOneDtoPerWarehouseCountingRowsNotQuantities()
    {
        var warehouseA = Guid.NewGuid();
        var warehouseB = Guid.NewGuid();

        using var context = _fixture.CreateContext();
        context.Countries.Add(EntityBuilders.Country(_countryId));
        context.Warehouses.AddRange(
            EntityBuilders.Warehouse(warehouseA, _countryId, "Warehouse A"),
            EntityBuilders.Warehouse(warehouseB, _countryId, "Warehouse B"));

        // Quantities are deliberately large and unequal to the row counts, so a
        // SUM(Qty) implementation could not accidentally satisfy this test.
        context.WarehouseItems.AddRange(
            EntityBuilders.Item(Guid.NewGuid(), warehouseA, "A1", qty: 500),
            EntityBuilders.Item(Guid.NewGuid(), warehouseA, "A2", qty: 700),
            EntityBuilders.Item(Guid.NewGuid(), warehouseA, "A3", qty: 900),
            EntityBuilders.Item(Guid.NewGuid(), warehouseB, "B1", qty: 1000));
        await context.SaveChangesAsync();

        var service = new DashboardService(context);

        var statuses = await service.GetWarehouseStatusesAsync();

        statuses.Should().HaveCount(2, "one DTO per warehouse");

        statuses.Single(s => s.WarehouseName == "Warehouse A").InventoryCount
            .Should().Be(3, "InventoryCount is a count of item rows, not the sum of Qty (2100)");

        statuses.Single(s => s.WarehouseName == "Warehouse B").InventoryCount
            .Should().Be(1, "InventoryCount is a count of item rows, not the sum of Qty (1000)");
    }

    // ---------- 2. Empty database ----------
    [Fact]
    public async Task GetTopItemsAsync_WithNoItems_ReturnsEmptyCollectionWithoutThrowing()
    {
        using var context = _fixture.CreateContext();
        var service = new DashboardService(context);

        var high = await service.GetTopItemsAsync(true);
        var low = await service.GetTopItemsAsync(false);

        high.Should().NotBeNull("an empty result must be an empty list, never null");
        high.Should().BeEmpty();

        low.Should().NotBeNull();
        low.Should().BeEmpty();
    }

    // ---------- 3. Ordering, cap and disjointness ----------
    [Fact]
    public async Task GetTopItemsAsync_ReturnsTenHighestDescendingAndTenLowestAscendingDisjointAtBoundary()
    {
        var warehouseId = Guid.NewGuid();

        using var context = _fixture.CreateContext();
        context.Countries.Add(EntityBuilders.Country(_countryId));
        context.Warehouses.Add(EntityBuilders.Warehouse(warehouseId, _countryId, "Main"));

        // 15 items with distinct quantities 1..15.
        for (var qty = 1; qty <= 15; qty++)
        {
            context.WarehouseItems.Add(
                EntityBuilders.Item(Guid.NewGuid(), warehouseId, $"Item-{qty:00}", qty));
        }
        await context.SaveChangesAsync();

        var service = new DashboardService(context);

        var high = await service.GetTopItemsAsync(true);
        var low = await service.GetTopItemsAsync(false);

        high.Should().HaveCount(10, "the service caps results at 10");
        low.Should().HaveCount(10);

        var highQuantities = high.Select(i => i.Quantity).ToList();
        var lowQuantities = low.Select(i => i.Quantity).ToList();

        highQuantities.Should().BeInDescendingOrder();
        lowQuantities.Should().BeInAscendingOrder();

        highQuantities.Should().Equal(15, 14, 13, 12, 11, 10, 9, 8, 7, 6);
        lowQuantities.Should().Equal(1, 2, 3, 4, 5, 6, 7, 8, 9, 10);

        // With 15 rows and a cap of 10 the two windows necessarily overlap in the
        // middle; what must hold is that the extremes are strictly separated.
        highQuantities.Max().Should().Be(15);
        lowQuantities.Min().Should().Be(1);
        highQuantities.Should().NotContain(1, "the lowest item must never appear in the highest list");
        lowQuantities.Should().NotContain(15, "the highest item must never appear in the lowest list");
    }

    // ---------- Defect probe: soft-deleted items (see report) ----------
    [Fact]
    public async Task GetTopItemsAsync_ExcludesSoftDeletedItems()
    {
        var warehouseId = Guid.NewGuid();

        using var context = _fixture.CreateContext();
        context.Countries.Add(EntityBuilders.Country(_countryId));
        context.Warehouses.Add(EntityBuilders.Warehouse(warehouseId, _countryId, "Main"));
        context.WarehouseItems.AddRange(
            EntityBuilders.Item(Guid.NewGuid(), warehouseId, "Live Item", qty: 5, active: true),
            EntityBuilders.Item(Guid.NewGuid(), warehouseId, "Deleted Item", qty: 999, active: false));
        await context.SaveChangesAsync();

        var service = new DashboardService(context);

        var high = await service.GetTopItemsAsync(true);

        high.Should().NotContain(i => i.ItemName == "Deleted Item",
            "soft-deleted items must not appear in dashboard figures");
    }
}
