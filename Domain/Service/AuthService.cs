using Domain.Interface;
using DTO;
using Entity;
using Entity.Context;
using Entity.WorkContext;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Domain.Service
{
    public class AuthService : IAuthService
    {
        private readonly AppDbContext _efDbContext;
        private readonly IConfiguration _configuration;
        private readonly SessionProvider _sessionProvider;

        public AuthService(AppDbContext efDbContext,IConfiguration configuration, SessionProvider sessionProvider)
        {
          
            _efDbContext = efDbContext;
            _configuration = configuration;
            _sessionProvider = sessionProvider;
        }
        public async Task<LoginResult> LoginUser(LoginUser model)
        {
            var result = new LoginResult();

            if (model == null || string.IsNullOrWhiteSpace(model.Email))
            {
                result.Reason = LoginFailureReason.InvalidCredentials;
                return result;
            }

            var user = await GetUserByEmail(model.Email.ToLower());

            if (user == null)
            {
                result.Reason = LoginFailureReason.InvalidCredentials;
                return result;
            }

            // Password is verified first: no account state is revealed to a caller
            // who has not proven ownership of the account.
            if (!Verifypassword_hash(model.Password, user.PasswordHash, user.PasswordSalt))
            {
                result.Reason = LoginFailureReason.InvalidCredentials;
                return result;
            }

            // A soft-deleted account must be indistinguishable from an unknown one.
            if (user.IsDeleted)
            {
                result.Reason = LoginFailureReason.InvalidCredentials;
                return result;
            }

            // Disabled accounts are rejected here -- before any token is built.
            if (!user.Active)
            {
                result.Reason = LoginFailureReason.AccountDisabled;
                return result;
            }

            var loggedInUser = new LoggedInUser
            {
                    Id = user.Id,
                    Email = user.Email,
                    FullName = user.FullName,
                    Mobile = user.Mobile,
                    RoleId = user.RoleId,
                    // Null-safe: RoleId is nullable, so a user may have no role.
                    RoleCode = user.Role != null && user.Role.Code.HasValue
                        ? user.Role.Code.Value
                        : default
            };

            // Session is initialised only after every check has passed.
            _sessionProvider.InitialiseCurrentUser(loggedInUser);

            result.User = loggedInUser;
            return result;
        }
        private static bool Verifypassword_hash(string password, byte[] password_hash, byte[] password_salt)
        {
            if (password == null || password_hash == null || password_salt == null)
            {
                return false;
            }
            using (var hmac = new System.Security.Cryptography.HMACSHA512(password_salt))
            {
                var computedHash = hmac.ComputeHash(Encoding.UTF8.GetBytes(password));
                if (computedHash.Length != password_hash.Length)
                {
                    return false;
                }
                for (int i = 0; i < computedHash.Length; i++)
                {
                    if (computedHash[i] != password_hash[i]) return false;
                }
            }
            return true;
        }
        public async Task<User> GetUserByEmail(string email)
        {
            var user = await _efDbContext.Users.Include(r => r.Role).FirstOrDefaultAsync(x => x.Email == email);

            if ( user == null)
            {
                return null;
            }
            return user;
        }
    }
}
