using Domain.Service;
using Domain.UnitTests.Infrastructure;
using DTO;
using Entity.Entity;
using Entity.WorkContext;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Moq;

namespace Domain.UnitTests.Services;

public class AuthServiceTests : IDisposable
{
    private const string CorrectPassword = "P@ssw0rd";
    private const string WrongPassword = "NotTheP@ssword";

    private readonly SqliteInMemoryFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    private static (AuthService service, SessionProvider session) CreateService(Entity.Context.AppDbContext context)
    {
        var session = new SessionProvider();
        var configuration = new Mock<IConfiguration>();
        return (new AuthService(context, configuration.Object, session), session);
    }

    // ---------- 1. Successful login ----------
    [Fact]
    public async Task LoginUser_WithCorrectCredentialsForActiveUser_SucceedsAndInitialisesSession()
    {
        var userId = Guid.NewGuid();

        using var context = _fixture.CreateContext();
        context.Roles.AddRange(EntityBuilders.AllRoles());
        context.Users.Add(EntityBuilders.User(
            userId, "active@example.com", CorrectPassword,
            roleId: EntityBuilders.ManagementRoleId, active: true, isDeleted: false));
        await context.SaveChangesAsync();

        var (service, session) = CreateService(context);

        var result = await service.LoginUser(new LoginUser
        {
            Email = "active@example.com",
            Password = CorrectPassword
        });

        result.IsSuccessfull.Should().BeTrue();
        result.Reason.Should().Be(LoginFailureReason.None);
        result.User.Should().NotBeNull();
        result.User!.Id.Should().Be(userId);
        result.User.RoleCode.Should().Be(RoleEnum.Management);

        session.CurrentUser.Should().NotBeNull();
        session.CurrentUser.Id.Should().Be(userId, "the session must be initialised for a successful login");
    }

    // ---------- 2. Wrong password ----------
    [Fact]
    public async Task LoginUser_WithWrongPassword_ReturnsInvalidCredentialsAndLeavesSessionUninitialised()
    {
        using var context = _fixture.CreateContext();
        context.Roles.AddRange(EntityBuilders.AllRoles());
        context.Users.Add(EntityBuilders.User(
            Guid.NewGuid(), "active@example.com", CorrectPassword,
            roleId: EntityBuilders.ManagementRoleId));
        await context.SaveChangesAsync();

        var (service, session) = CreateService(context);

        var result = await service.LoginUser(new LoginUser
        {
            Email = "active@example.com",
            Password = WrongPassword
        });

        result.IsSuccessfull.Should().BeFalse();
        result.Reason.Should().Be(LoginFailureReason.InvalidCredentials);
        result.User.Should().BeNull();

        session.CurrentUser.Id.Should().Be(Guid.Empty,
            "the session must not be initialised before the password is verified");
    }

    // ---------- 3. Account state and edge cases ----------
    [Fact]
    public async Task LoginUser_ForInactiveUserWithCorrectPassword_ReturnsAccountDisabledAndNoUser()
    {
        using var context = _fixture.CreateContext();
        context.Roles.AddRange(EntityBuilders.AllRoles());
        context.Users.Add(EntityBuilders.User(
            Guid.NewGuid(), "disabled@example.com", CorrectPassword,
            roleId: EntityBuilders.AuditorRoleId, active: false, isDeleted: false));
        await context.SaveChangesAsync();

        var (service, session) = CreateService(context);

        var result = await service.LoginUser(new LoginUser
        {
            Email = "disabled@example.com",
            Password = CorrectPassword
        });

        result.Reason.Should().Be(LoginFailureReason.AccountDisabled);
        result.IsSuccessfull.Should().BeFalse();
        result.User.Should().BeNull("no token material may be produced for a disabled account");
        session.CurrentUser.Id.Should().Be(Guid.Empty);
    }

    [Fact]
    public async Task LoginUser_ForSoftDeletedUser_ReturnsInvalidCredentialsNotAccountDisabled()
    {
        using var context = _fixture.CreateContext();
        context.Roles.AddRange(EntityBuilders.AllRoles());
        context.Users.Add(EntityBuilders.User(
            Guid.NewGuid(), "deleted@example.com", CorrectPassword,
            roleId: EntityBuilders.AuditorRoleId, active: true, isDeleted: true));
        await context.SaveChangesAsync();

        var (service, _) = CreateService(context);

        var result = await service.LoginUser(new LoginUser
        {
            Email = "deleted@example.com",
            Password = CorrectPassword
        });

        result.IsSuccessfull.Should().BeFalse();
        result.Reason.Should().Be(LoginFailureReason.InvalidCredentials,
            "a deleted account must be indistinguishable from an unknown one");
        result.User.Should().BeNull();
    }

    [Fact]
    public async Task LoginUser_ForUserWithNullRoleId_DoesNotThrow()
    {
        var userId = Guid.NewGuid();

        using var context = _fixture.CreateContext();
        context.Users.Add(EntityBuilders.User(
            userId, "norole@example.com", CorrectPassword, roleId: null, active: true));
        await context.SaveChangesAsync();

        var (service, _) = CreateService(context);

        var act = async () => await service.LoginUser(new LoginUser
        {
            Email = "norole@example.com",
            Password = CorrectPassword
        });

        await act.Should().NotThrowAsync("a null RoleId must be handled safely, not crash login");

        var result = await service.LoginUser(new LoginUser
        {
            Email = "norole@example.com",
            Password = CorrectPassword
        });
        result.User.Should().NotBeNull();
        result.User!.RoleId.Should().BeNull();
    }
}
