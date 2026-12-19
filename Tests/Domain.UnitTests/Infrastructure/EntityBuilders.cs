using Entity;
using Entity.Entity;

namespace Domain.UnitTests.Infrastructure;

/// <summary>
/// Minimal, explicit builders for seed data. Each test seeds only what it
/// asserts on, so failures point at one thing.
/// </summary>
public static class EntityBuilders
{
    public static readonly Guid AdminRoleId = Guid.Parse("d37c877e-3ef2-4aa2-a237-8be4f4725731");
    public static readonly Guid ManagementRoleId = Guid.Parse("333e8827-5673-49fd-a7d7-775571dfbabc");
    public static readonly Guid AuditorRoleId = Guid.Parse("9838ec29-da1f-4911-a417-c25b758f5ce1");

    public static Role Role(Guid id, string name, RoleEnum code) => new()
    {
        Id = id,
        Name = name,
        Code = code,
        Active = true,
        CreatedBy = "Test",
        CreatedOn = DateTime.UtcNow
    };

    public static IEnumerable<Role> AllRoles() => new[]
    {
        Role(AdminRoleId, "Administrator", RoleEnum.Admin),
        Role(ManagementRoleId, "Management", RoleEnum.Management),
        Role(AuditorRoleId, "Auditor", RoleEnum.Auditor)
    };

    public static User User(
        Guid id,
        string email,
        string password = "P@ssw0rd",
        Guid? roleId = null,
        bool active = true,
        bool isDeleted = false,
        string fullName = "Test User")
    {
        CreatePasswordHash(password, out var hash, out var salt);

        return new User
        {
            Id = id,
            Email = email,
            FullName = fullName,
            Mobile = "0000000000",
            RoleId = roleId,
            Active = active,
            IsDeleted = isDeleted,
            PasswordHash = hash,
            PasswordSalt = salt,
            CreatedBy = "Test",
            CreatedOn = DateTime.UtcNow
        };
    }

    public static Country Country(Guid id, string name = "Jordan") => new()
    {
        Id = id,
        Name = name,
        Active = true,
        CreatedBy = "Test",
        CreatedOn = DateTime.UtcNow
    };

    public static Warehouse Warehouse(Guid id, Guid countryId, string name, bool active = true) => new()
    {
        Id = id,
        Name = name,
        Address = "1 Test Street",
        City = "Amman",
        CountryId = countryId,
        Active = active,
        CreatedBy = "Test",
        CreatedOn = DateTime.UtcNow
    };

    public static WarehouseItem Item(
        Guid id,
        Guid warehouseId,
        string name,
        int qty,
        bool active = true,
        DateTime? createdOn = null) => new()
    {
        Id = id,
        WarehouseId = warehouseId,
        ItemName = name,
        SkuCode = "SKU-" + name,
        Qty = qty,
        CostPrice = 10m,
        MsrpPrice = 20m,
        Active = active,
        CreatedBy = "Test",
        CreatedOn = createdOn ?? DateTime.UtcNow
    };

    /// <summary>
    /// Mirrors the production hashing in UserService/AuthService so seeded users
    /// can authenticate. This duplicates the algorithm deliberately rather than
    /// changing production code to expose it.
    /// </summary>
    public static void CreatePasswordHash(string password, out byte[] passwordHash, out byte[] passwordSalt)
    {
        using var hmac = new System.Security.Cryptography.HMACSHA512();
        passwordSalt = hmac.Key;
        passwordHash = hmac.ComputeHash(System.Text.Encoding.UTF8.GetBytes(password));
    }
}
