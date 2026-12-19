using Entity.Context;
using Entity.Entity;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace Entity.SeedData
{
    public static class SeedUser
    {
        private const string DefaultSeedPassword = "P@ssw0rd";

        public static void Seed(AppDbContext appDbContext)
        {
            var path = Path.Combine(AppContext.BaseDirectory, "SeedData", "users.json");

            if (!File.Exists(path))
            {
                Console.WriteLine("users.json not found");
                return;
            }

            var jsonText = File.ReadAllText(path);
            var seedUsers = JsonConvert.DeserializeObject<List<User>>(jsonText);

            foreach (User item in seedUsers)
            {
                CreatePasswordHash(DefaultSeedPassword, out byte[] passwordHash, out byte[] passwordSalt);
                item.PasswordSalt = passwordSalt;
                item.PasswordHash = passwordHash;
                item.CreatedBy = "Seed";
                item.CreatedOn = DateTime.UtcNow;

                appDbContext.Users.Add(item);
            }

            appDbContext.SaveChanges();
        }

        /// <summary>
        /// Guarantees the built-in administrator exists and is usable. Idempotent, and
        /// safe to run on every start regardless of how many other users exist.
        /// Follows the per-row existence check already used by SeedRole.
        /// An existing administrator's password is never touched.
        /// </summary>
        public static void EnsureDefaultAdmin(AppDbContext appDbContext)
        {
            // Identity is the Id alone. Matching on email as well would let an
            // unrelated account that happens to use the reserved address be
            // silently treated as -- and reactivated as -- the built-in admin.
            var admin = appDbContext.Users
                .FirstOrDefault(u => u.Id == SystemUsers.DefaultAdminId);

            if (admin == null)
            {
                // The reserved address is covered by a unique index. If another
                // row already holds it, inserting would throw and take startup
                // down with it, so report and stop instead.
                var emailTaken = appDbContext.Users
                    .Any(u => u.Email == SystemUsers.DefaultAdminEmail
                           && u.Id != SystemUsers.DefaultAdminId);

                if (emailTaken)
                {
                    Console.WriteLine(
                        "Default admin could not be created: the address " +
                        SystemUsers.DefaultAdminEmail +
                        " is already assigned to a different user. Resolve the conflict manually.");
                    return;
                }

                var adminRoleId = appDbContext.Roles
                    .Where(r => r.Code == RoleEnum.Admin)
                    .Select(r => r.Id)
                    .FirstOrDefault();

                CreatePasswordHash(DefaultSeedPassword, out byte[] passwordHash, out byte[] passwordSalt);

                appDbContext.Users.Add(new User
                {
                    Id = SystemUsers.DefaultAdminId,
                    FullName = "System",
                    Email = SystemUsers.DefaultAdminEmail,
                    Mobile = "0780052253",
                    RoleId = adminRoleId == Guid.Empty ? (Guid?)null : adminRoleId,
                    PasswordHash = passwordHash,
                    PasswordSalt = passwordSalt,
                    Active = true,
                    IsDeleted = false,
                    CreatedBy = "Seed",
                    CreatedOn = DateTime.UtcNow
                });

                appDbContext.SaveChanges();
                Console.WriteLine("Default admin account created.");
                return;
            }

            // Restore a damaged administrator without resetting its password.
            var restored = false;

            if (admin.IsDeleted)
            {
                admin.IsDeleted = false;
                restored = true;
            }

            if (!admin.Active)
            {
                admin.Active = true;
                restored = true;
            }

            if (restored)
            {
                admin.ModifiedBy = "Seed";
                admin.ModifiedOn = DateTime.UtcNow;
                appDbContext.SaveChanges();
                Console.WriteLine("Default admin account restored.");
            }
        }

        private static void CreatePasswordHash(string password, out byte[] passwordHash, out byte[] passwordSalt)
        {
            using (var hmac = new System.Security.Cryptography.HMACSHA512())
            {
                passwordSalt = hmac.Key;
                passwordHash = hmac.ComputeHash(System.Text.Encoding.UTF8.GetBytes(password));
            }
        }
    }
}
