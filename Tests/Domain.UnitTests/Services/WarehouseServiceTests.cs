using Domain.DTO.Warehous;
using Domain.Repositories;
using Domain.Service;
using Domain.UnitTests.Infrastructure;
using Entity.Entity;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Moq;
using SharedKernel;

namespace Domain.UnitTests.Services;

public class WarehouseServiceTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _countryId = Guid.NewGuid();

    public void Dispose() => _fixture.Dispose();

    private static Mock<IRepository<Warehouse>> RepositoryOver(Entity.Context.AppDbContext context)
    {
        var repository = new Mock<IRepository<Warehouse>>();

        repository.Setup(r => r.GetByIdAsync(It.IsAny<Guid>()))
                  .Returns<Guid>(id => context.Warehouses.FirstOrDefaultAsync(w => w.Id == id));

        repository.Setup(r => r.AddAsync(It.IsAny<Warehouse>()))
                  .Returns<Warehouse>(async w => await context.Warehouses.AddAsync(w));

        repository.Setup(r => r.SaveAsync())
                  .Returns(() => context.SaveChangesAsync());

        return repository;
    }

    // ---------- 1. Successful warehouse creation ----------
    [Fact]
    public async Task CreateWarehous_WithUniqueName_PersistsWarehouseAsActiveAndReturnsId()
    {
        using var context = _fixture.CreateContext();
        context.Countries.Add(EntityBuilders.Country(_countryId));
        await context.SaveChangesAsync();

        var service = new WarehouseService(context, RepositoryOver(context).Object);

        var result = await service.CreateWarehous(new WarehousForm
        {
            Name = "North Depot",
            Address = "12 North Road",
            City = "Irbid",
            CountryId = _countryId
        });

        result.IsSuccessfull.Should().BeTrue();
        result.Result.Should().NotBeNull();
        result.Result.Id.Should().NotBeNull().And.NotBe(Guid.Empty);

        using var verifyContext = _fixture.CreateContext();
        var saved = await verifyContext.Warehouses.SingleAsync(w => w.Name == "North Depot");

        saved.Id.Should().Be(result.Result.Id!.Value);
        saved.Active.Should().BeTrue();
        saved.City.Should().Be("Irbid");
        saved.CountryId.Should().Be(_countryId);
        saved.CreatedBy.Should().Be("System");
    }

    // ---------- 2. Duplicate warehouse name ----------
    [Fact]
    public async Task CreateWarehous_WithDuplicateName_FailsAndCreatesNoSecondWarehouse()
    {
        using var context = _fixture.CreateContext();
        context.Countries.Add(EntityBuilders.Country(_countryId));
        context.Warehouses.Add(EntityBuilders.Warehouse(Guid.NewGuid(), _countryId, "North Depot"));
        await context.SaveChangesAsync();

        var service = new WarehouseService(context, RepositoryOver(context).Object);

        var result = await service.CreateWarehous(new WarehousForm
        {
            Name = "North Depot",
            Address = "99 Other Road",
            City = "Amman",
            CountryId = _countryId
        });

        result.IsSuccessfull.Should().BeFalse();

        // A duplicate NAME must report a name conflict, not "item not found".
        result.ErrorCodes.Should().Contain(Errors.NameFieldAlreadyExist,
            "a duplicate warehouse name must be reported as a name conflict");

        using var verifyContext = _fixture.CreateContext();
        (await verifyContext.Warehouses.CountAsync(w => w.Name == "North Depot"))
            .Should().Be(1, "the duplicate must not be inserted");
    }

    // ---------- 3. Warehouse items filtering and pagination ----------
    [Fact]
    public async Task GetWarehouseItemsDataTable_ScopesToRequestedWarehouseAndPagesCorrectly()
    {
        var warehouseA = Guid.NewGuid();
        var warehouseB = Guid.NewGuid();
        var baseTime = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        using var context = _fixture.CreateContext();
        context.Countries.Add(EntityBuilders.Country(_countryId));
        context.Warehouses.AddRange(
            EntityBuilders.Warehouse(warehouseA, _countryId, "Warehouse A"),
            EntityBuilders.Warehouse(warehouseB, _countryId, "Warehouse B"));

        // Warehouse A: 5 items, newest first by CreatedOn (the service orders desc).
        for (var i = 0; i < 5; i++)
        {
            context.WarehouseItems.Add(EntityBuilders.Item(
                Guid.NewGuid(), warehouseA, $"A-Item-{i}", qty: 10 + i,
                createdOn: baseTime.AddMinutes(i)));
        }

        // Warehouse B: 3 items that must never appear in A's results.
        for (var i = 0; i < 3; i++)
        {
            context.WarehouseItems.Add(EntityBuilders.Item(
                Guid.NewGuid(), warehouseB, $"B-Item-{i}", qty: 100 + i,
                createdOn: baseTime.AddMinutes(i)));
        }

        await context.SaveChangesAsync();

        var service = new WarehouseService(context, RepositoryOver(context).Object);

        var page = await service.GetWarehouseItemsDataTable(new WarehouseFilter
        {
            Id = warehouseA,
            Keyword = "",
            PageSize = 2,
            PageIndex = 1
        });

        page.Count.Should().Be(5, "Count must reflect warehouse A's total, not the global total of 8");

        var rows = page.Data.ToList();
        rows.Should().HaveCount(2, "PageSize is 2");
        rows.Should().OnlyContain(r => r.ItemName.StartsWith("A-Item-"),
            "results must be scoped to the requested warehouse");
        rows.Should().OnlyContain(r => r.Warehouse == "Warehouse A");

        // Ordered by CreatedOn descending => A-Item-4, 3 | 2, 1 | 0.
        // PageIndex 1 (second page) must therefore be items 2 and 1.
        rows[0].ItemName.Should().Be("A-Item-2");
        rows[1].ItemName.Should().Be("A-Item-1");
    }
}
