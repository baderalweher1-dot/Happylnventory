using Domain.Repositories;
using Domain.Service;
using Domain.UnitTests.Infrastructure;
using DTO;
using Entity;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Moq;
using SharedKernel;

namespace Domain.UnitTests.Services;

public class UserServiceTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    private static Mock<IRepository<User>> RepositoryOver(Entity.Context.AppDbContext context)
    {
        // Backs the mock with the real context so the service's _repository and
        // _context agree, while still allowing interaction verification.
        var repository = new Mock<IRepository<User>>();

        repository.Setup(r => r.GetByIdAsync(It.IsAny<Guid>()))
                  .Returns<Guid>(id => context.Users.FirstOrDefaultAsync(u => u.Id == id));

        repository.Setup(r => r.AddAsync(It.IsAny<User>()))
                  .Returns<User>(async u => await context.Users.AddAsync(u));

        repository.Setup(r => r.SaveAsync())
                  .Returns(() => context.SaveChangesAsync());

        return repository;
    }

    // ---------- 1. Successful account creation ----------
    [Fact]
    public async Task CreateAccount_WithUniqueEmailAndValidRole_PersistsUserWithSubmittedState()
    {
        using var context = _fixture.CreateContext();
        context.Roles.AddRange(EntityBuilders.AllRoles());
        await context.SaveChangesAsync();

        var repository = RepositoryOver(context);
        var service = new UserService(context, repository.Object);

        var form = new UserForm
        {
            FullName = "Jane Doe",
            Email = "jane@example.com",
            Mobile = "0781112222",
            Password = "P@ssw0rd",
            RoleId = EntityBuilders.ManagementRoleId,
            Active = true
        };

        var result = await service.CreateAccount(form, "tester");

        result.IsSuccessfull.Should().BeTrue();
        result.ErrorCodes.Should().BeEmpty();

        using var verifyContext = _fixture.CreateContext();
        var saved = await verifyContext.Users.SingleAsync(u => u.Email == "jane@example.com");

        saved.FullName.Should().Be("Jane Doe");
        saved.RoleId.Should().Be(EntityBuilders.ManagementRoleId);
        saved.Active.Should().BeTrue("Active must match the submitted value");
        saved.IsDeleted.Should().BeFalse("a newly created user is never soft-deleted");
        saved.PasswordHash.Should().NotBeNullOrEmpty();
        saved.PasswordSalt.Should().NotBeNullOrEmpty();
        saved.CreatedBy.Should().Be("tester");
    }

    [Fact]
    public async Task CreateAccount_WithActiveFalse_PersistsInactiveUser()
    {
        using var context = _fixture.CreateContext();
        context.Roles.AddRange(EntityBuilders.AllRoles());
        await context.SaveChangesAsync();

        var service = new UserService(context, RepositoryOver(context).Object);

        var result = await service.CreateAccount(new UserForm
        {
            FullName = "Inactive User",
            Email = "inactive@example.com",
            Password = "P@ssw0rd",
            RoleId = EntityBuilders.AuditorRoleId,
            Active = false
        }, "tester");

        result.IsSuccessfull.Should().BeTrue();

        using var verifyContext = _fixture.CreateContext();
        var saved = await verifyContext.Users.SingleAsync(u => u.Email == "inactive@example.com");
        saved.Active.Should().BeFalse("Active must honour the submitted value, not default to true");
        saved.IsDeleted.Should().BeFalse();
    }

    [Fact]
    public async Task CreateAccount_ForTwoUsersWithSamePassword_GeneratesDifferentHashes()
    {
        using var context = _fixture.CreateContext();
        context.Roles.AddRange(EntityBuilders.AllRoles());
        await context.SaveChangesAsync();

        var service = new UserService(context, RepositoryOver(context).Object);

        await service.CreateAccount(new UserForm
        {
            FullName = "A", Email = "a@example.com", Password = "SamePassword1",
            RoleId = EntityBuilders.AuditorRoleId, Active = true
        }, "tester");

        await service.CreateAccount(new UserForm
        {
            FullName = "B", Email = "b@example.com", Password = "SamePassword1",
            RoleId = EntityBuilders.AuditorRoleId, Active = true
        }, "tester");

        using var verifyContext = _fixture.CreateContext();
        var a = await verifyContext.Users.SingleAsync(u => u.Email == "a@example.com");
        var b = await verifyContext.Users.SingleAsync(u => u.Email == "b@example.com");

        a.PasswordSalt.Should().NotEqual(b.PasswordSalt, "each user must get a unique salt");
        a.PasswordHash.Should().NotEqual(b.PasswordHash, "identical passwords must not produce identical hashes");
    }

    // ---------- 2. Duplicate email ----------
    [Fact]
    public async Task CreateAccount_WithDuplicateEmail_FailsWithEmailExistsAndAddsNoRow()
    {
        using var context = _fixture.CreateContext();
        context.Roles.AddRange(EntityBuilders.AllRoles());
        context.Users.Add(EntityBuilders.User(
            Guid.NewGuid(), "taken@example.com", roleId: EntityBuilders.ManagementRoleId));
        await context.SaveChangesAsync();

        var service = new UserService(context, RepositoryOver(context).Object);

        var result = await service.CreateAccount(new UserForm
        {
            FullName = "Impostor",
            Email = "taken@example.com",
            Password = "P@ssw0rd",
            RoleId = EntityBuilders.ManagementRoleId,
            Active = true
        }, "tester");

        result.IsSuccessfull.Should().BeFalse();
        result.ErrorCodes.Should().Contain(Errors.EmailExists);

        using var verifyContext = _fixture.CreateContext();
        (await verifyContext.Users.CountAsync(u => u.Email == "taken@example.com"))
            .Should().Be(1, "the duplicate must not be inserted");
    }

    // ---------- 3. Default Admin deletion ----------
    [Fact]
    public async Task DeleteUser_ForDefaultAdmin_IsRejectedAndLeavesRowUntouched()
    {
        using var context = _fixture.CreateContext();
        context.Roles.AddRange(EntityBuilders.AllRoles());
        context.Users.Add(EntityBuilders.User(
            SystemUsers.DefaultAdminId,
            SystemUsers.DefaultAdminEmail,
            roleId: EntityBuilders.AdminRoleId,
            active: true,
            isDeleted: false));
        await context.SaveChangesAsync();

        var repository = RepositoryOver(context);
        var service = new UserService(context, repository.Object);

        var result = await service.DeleteUser(SystemUsers.DefaultAdminId);

        result.IsSuccessfull.Should().BeFalse();
        result.ErrorCodes.Should().Contain(Errors.OperationNotAllowed);

        repository.Verify(r => r.SaveAsync(), Times.Never,
            "the default admin guard must return before any save");

        using var verifyContext = _fixture.CreateContext();
        var admin = await verifyContext.Users.SingleAsync(u => u.Id == SystemUsers.DefaultAdminId);
        admin.Active.Should().BeTrue("Active must be unchanged");
        admin.IsDeleted.Should().BeFalse("IsDeleted must be unchanged");
    }

    [Fact]
    public async Task DeleteUser_ForNormalUser_SetsIsDeletedWithoutChangingActive()
    {
        var userId = Guid.NewGuid();

        using var context = _fixture.CreateContext();
        context.Roles.AddRange(EntityBuilders.AllRoles());
        // Deliberately inactive: deleting must not alter the account-enabled flag.
        context.Users.Add(EntityBuilders.User(
            userId, "normal@example.com", roleId: EntityBuilders.AuditorRoleId, active: false));
        await context.SaveChangesAsync();

        var service = new UserService(context, RepositoryOver(context).Object);

        var result = await service.DeleteUser(userId);

        result.IsSuccessfull.Should().BeTrue();

        using var verifyContext = _fixture.CreateContext();
        var deleted = await verifyContext.Users.SingleAsync(u => u.Id == userId);
        deleted.IsDeleted.Should().BeTrue();
        deleted.Active.Should().BeFalse("delete must never change Active");
    }
}
