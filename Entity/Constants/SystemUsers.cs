using System;

namespace Entity
{
    /// <summary>
    /// Identity of the built-in administrator account.
    /// Lives in the Entity project because it is the only assembly referenced by
    /// both the seeder (Entity.SeedData) and the services (Domain.Service), so the
    /// protection rules and the seed data cannot drift apart.
    /// </summary>
    public static class SystemUsers
    {
        /// <summary>Matches the first entry in Web/SeedData/users.json.</summary>
        public static readonly Guid DefaultAdminId =
            Guid.Parse("fd02cef4-d6af-429b-92b4-8c95ca0bb07e");

        public const string DefaultAdminEmail = "admin@happywarehouse.com";

        /// <summary>
        /// True only for the single built-in administrator -- not for every user
        /// holding the Admin role, and not for an unrelated account that merely
        /// happens to use the same email. The Id is the canonical identity: it
        /// survives an email change, and it cannot be claimed by impersonation.
        /// </summary>
        public static bool IsDefaultAdmin(User user)
        {
            if (user == null)
                return false;

            return user.Id == DefaultAdminId;
        }

        public static bool IsDefaultAdmin(Guid id)
        {
            return id == DefaultAdminId;
        }

        /// <summary>
        /// Whether an email matches the built-in administrator's reserved address.
        /// This is a conflict check for seeding -- NOT an identity check. Use
        /// <see cref="IsDefaultAdmin(User)"/> to decide whether a row is protected.
        /// </summary>
        public static bool IsDefaultAdminEmail(string email)
        {
            return string.Equals(email, DefaultAdminEmail, StringComparison.OrdinalIgnoreCase);
        }
    }
}
