using Domain.DTO.Item;
using Domain.Repositories;
using Domain.Service;
using Domain.UnitTests.Infrastructure;
using Entity.Entity;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Moq;
using SharedKernel;

namespace Domain.UnitTests.Services;

public class ItemsServiceTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _countryId = Guid.NewGuid();
    private readonly Guid _warehouseId = Guid.NewGuid();

    public void Dispose() => _fixture.Dispose();

    private async Task SeedWarehouseAsync(Entity.Context.AppDbContext context)
    {
        context.Countries.Add(EntityBuilders.Country(_countryId));
        context.Warehouses.Add(EntityBuilders.Warehouse(_warehouseId, _countryId, "Main Warehouse"));
        await context.SaveChangesAsync();
    }

    private static Mock<IRepository<WarehouseItem>> RepositoryOver(Entity.Context.AppDbContext context)
    {
        var repository = new Mock<IRepository<WarehouseItem>>();

        repository.Setup(r => r.GetByIdAsync(It.IsAny<Guid>()))
                  .Returns<Guid>(id => context.WarehouseItems.FirstOrDefaultAsync(i => i.Id == id));

        repository.Setup(r => r.AddAsync(It.IsAny<WarehouseItem>()))
                  .Returns<WarehouseItem>(async i => await context.WarehouseItems.AddAsync(i));

        repository.Setup(r => r.SaveAsync())
                  .Returns(() => context.SaveChangesAsync());

        return repository;
    }

    // ---------- 1. Successful item creation ----------
    [Fact]
    public async Task CreateItems_WithNewName_PersistsItemAsActiveAndPopulatesFormId()
    {
        using var context = _fixture.CreateContext();
        await SeedWarehouseAsync(context);

        var service = new ItemsService(context, RepositoryOver(context).Object);

        var form = new ItemForm
        {
            ItemName = "Blue Widget",
            SkuCode = "BW-1",
            Qty = 25,
            CostPrice = 9.99m,
            MsrpPrice = 19.99m,
            WarehouseId = _warehouseId
        };

        var result = await service.CreateItems(form);

        result.IsSuccessfull.Should().BeTrue();
        form.Id.Should().NotBeNull().And.NotBe(Guid.Empty, "the generated id must be written back to the form");

        using var verifyContext = _fixture.CreateContext();
        var saved = await verifyContext.WarehouseItems.SingleAsync(i => i.ItemName == "Blue Widget");

        saved.Id.Should().Be(form.Id!.Value);
        saved.Active.Should().BeTrue();
        saved.CreatedBy.Should().Be("System");
        saved.Qty.Should().Be(25);
        saved.WarehouseId.Should().Be(_warehouseId);
    }

    // ---------- 2. Update a non-existent item ----------
    [Fact]
    public async Task UpdateItem_WhenItemDoesNotExist_ReturnsItemNotFoundAndDoesNotSave()
    {
        using var context = _fixture.CreateContext();
        await SeedWarehouseAsync(context);

        var repository = RepositoryOver(context);
        var service = new ItemsService(context, repository.Object);

        var result = await service.UpdateItem(new ItemForm
        {
            Id = Guid.NewGuid(),
            ItemName = "Ghost Item",
            Qty = 1,
            CostPrice = 1m,
            WarehouseId = _warehouseId
        });

        result.IsSuccessfull.Should().BeFalse();
        result.ErrorCodes.Should().Contain(Errors.ItemNotFound);

        repository.Verify(r => r.SaveAsync(), Times.Never,
            "nothing may be saved when the target row does not exist");
    }

    // ---------- 3. Soft delete ----------
    [Fact]
    public async Task DeleteItem_SoftDeletesRowAndExcludesItFromDataTable()
    {
        var keptId = Guid.NewGuid();
        var deletedId = Guid.NewGuid();

        using var context = _fixture.CreateContext();
        await SeedWarehouseAsync(context);
        context.WarehouseItems.AddRange(
            EntityBuilders.Item(keptId, _warehouseId, "Kept Item", 10),
            EntityBuilders.Item(deletedId, _warehouseId, "Doomed Item", 5));
        await context.SaveChangesAsync();

        var service = new ItemsService(context, RepositoryOver(context).Object);

        var before = await service.GetItemsDataTable(new ItemFilter { Keyword = "", PageIndex = 0, PageSize = 10 });
        before.Count.Should().Be(2);

        var result = await service.DeleteItem(deletedId);
        result.IsSuccessfull.Should().BeTrue();

        // The row must still physically exist.
        using var verifyContext = _fixture.CreateContext();
        var row = await verifyContext.WarehouseItems.SingleAsync(i => i.Id == deletedId);
        row.Should().NotBeNull("a soft delete must not remove the row");
        row.Active.Should().BeFalse();

        // ...but must be gone from the list, and the count must drop.
        var afterService = new ItemsService(verifyContext, RepositoryOver(verifyContext).Object);
        var after = await afterService.GetItemsDataTable(new ItemFilter { Keyword = "", PageIndex = 0, PageSize = 10 });

        after.Count.Should().Be(1, "the soft-deleted item must not be counted");
        after.Data.Should().ContainSingle(i => i.Id == keptId);
        after.Data.Should().NotContain(i => i.Id == deletedId);
    }

    // ---------- Defect probe: WarehouseId reassignment (see report) ----------
    [Fact]
    public async Task UpdateItem_ChangingWarehouse_PersistsTheSubmittedWarehouseId()
    {
        var itemId = Guid.NewGuid();
        var secondWarehouseId = Guid.NewGuid();

        using var context = _fixture.CreateContext();
        await SeedWarehouseAsync(context);
        context.Warehouses.Add(EntityBuilders.Warehouse(secondWarehouseId, _countryId, "Second Warehouse"));
        context.WarehouseItems.Add(EntityBuilders.Item(itemId, _warehouseId, "Movable Item", 7));
        await context.SaveChangesAsync();

        var service = new ItemsService(context, RepositoryOver(context).Object);

        var result = await service.UpdateItem(new ItemForm
        {
            Id = itemId,
            ItemName = "Movable Item",
            SkuCode = "MV-1",
            Qty = 7,
            CostPrice = 10m,
            MsrpPrice = 20m,
            WarehouseId = secondWarehouseId
        });

        result.IsSuccessfull.Should().BeTrue();

        using var verifyContext = _fixture.CreateContext();
        var saved = await verifyContext.WarehouseItems.SingleAsync(i => i.Id == itemId);

        saved.WarehouseId.Should().Be(secondWarehouseId,
            "UpdateItem must persist the submitted WarehouseId");
    }
}
