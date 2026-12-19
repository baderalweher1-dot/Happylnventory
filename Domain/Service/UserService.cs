using Domain.Interface;
using Domain.Repositories;
using DTO;
using Entity;
using Entity.Context;
using Entity.Entity;
using Entity.WorkContext;
using Microsoft.EntityFrameworkCore;
using SharedKernel;

namespace Domain.Service;

public class UserService : IUserService
{
    private readonly AppDbContext _context;
    private readonly IRepository<User> _repository;

    public UserService(AppDbContext context, IRepository<User> repository)
    {
        _context = context;
        _repository = repository;
    }
    public async Task<OperationResult<UserForm>> CreateAccount(UserForm form,string CurrentId)
    {
        var result = new OperationResult<UserForm>();
        result.IsSuccessfull = true;
        result.Result = new UserForm();
        var userExists = await _context.Users.AnyAsync(u => u.Email == form.Email);
        if (userExists)
        {
            result.IsSuccessfull = false;
            result.ErrorCodes.Add(Errors.EmailExists);
            return result;
        }
        if (!await IsAllowedRoleAsync(form.RoleId))
        {
            result.IsSuccessfull = false;
            result.ErrorCodes.Add(Errors.ItemNotFound);
            return result;
        }
        byte[] passwordHash = null;
        byte[] passwordSalt = null;
        CreatePasswordHash(form.Password, out passwordHash, out passwordSalt);
        var user = new User
        {
            Id = Guid.NewGuid(),
            FullName = form.FullName,
            Email = form.Email,
            PasswordHash = passwordHash,
            PasswordSalt = passwordSalt,
            Mobile = form.Mobile,
            RoleId = form.RoleId,
            Active = form.Active ?? true,
            IsDeleted = false,
            CreatedBy = CurrentId,
            CreatedOn = DateTime.UtcNow
        };

        
        await _repository.AddAsync(user);
        await _repository.SaveAsync();

        form.Id = user.Id;
        result.Result = form;
        return result;
    }
    public async Task<OperationResult<UserForm>> GetUserDetails(Guid Id)
    {
        var result = new OperationResult<UserForm>();
        result.IsSuccessfull = true;
        result.Result = new UserForm();
        var user = await _context.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == Id);

        if (user == null)
        {
            result.IsSuccessfull = false;
            result.ErrorCodes.Add(Errors.ItemNotFound);
            return result;
        }
        var form = new UserForm
        {
            Id = user.Id,
            FullName = user.FullName,
            Email = user.Email,
            Mobile = user.Mobile,
            RoleId = user.RoleId,
            Active = user.Active,
        };
        result.Result = form;
        return result;
    }

    public async Task<OperationResult<UserForm>> UpdateAccount(UserForm form)
    {
        var result = new OperationResult<UserForm>();
        result.IsSuccessfull = true;
        var user = await _repository.GetByIdAsync(form.Id.Value);

        if (user == null)
        {
            result.IsSuccessfull = false;
            result.ErrorCodes.Add(Errors.ItemNotFound);
            return result;
        }
        var usernameTaken = await _context.Users.AnyAsync(u => u.Email == form.Email && u.Id != form.Id);
        if (usernameTaken)
        {
            result.IsSuccessfull = false;
            result.ErrorCodes.Add(Errors.EmailExists);
            return result;
        }
        if (!await IsAllowedRoleAsync(form.RoleId))
        {
            result.IsSuccessfull = false;
            result.ErrorCodes.Add(Errors.ItemNotFound);
            return result;
        }
        // The built-in administrator may never be deactivated.
        var requestedActive = form.Active ?? user.Active;
        if (SystemUsers.IsDefaultAdmin(user) && !requestedActive)
        {
            result.IsSuccessfull = false;
            result.ErrorCodes.Add(Errors.OperationNotAllowed);
            return result;
        }
        user.FullName = form.FullName;
        user.Email = form.Email;
        user.Mobile = form.Mobile;
        user.RoleId = form.RoleId;
        user.Active = requestedActive;
        user.ModifiedBy = "System";
        user.ModifiedOn = DateTime.UtcNow;
        await _repository.SaveAsync();
        result.Result = form;
        return result;
    }
    public async Task<DataTable<UserList>> GetUsersDataTable(UserFilter param)
    {
        bool fiteredByKeyword = !string.IsNullOrEmpty(param.Keyword);
        // Deleted users are hidden; inactive users stay visible with their status.
        var query = _context.Users
                             .Where(item => !item.IsDeleted
                                    &&
                                     (fiteredByKeyword ?
                                       item.FullName.Contains(param.Keyword)
                                    || item.Email.Contains(param.Keyword)
                                    || item.Mobile.Contains(param.Keyword)
                                : true)
                                )
                              .OrderByDescending(item => item.CreatedOn);

        int count = await query.CountAsync();
        var data = await query
                        .Skip(param.PageIndex * param.PageSize)
                        .Take(param.PageSize)
                        .Select(item => new UserList
                        {
                            Id = item.Id,
                            Email = item.Email,
                            Mobile = item.Mobile,
                            FullName = item.FullName,
                            RoleName = item.RoleId.HasValue ? item.Role.Name : null,
                            Active = item.Active
                        }).ToListAsync();
        var result = new DataTable<UserList>
        {
            Data = data,
            Count = count
        };
        return result;
    }
    public async Task<OperationResult> DeleteUser(Guid id)
    {
        var result = new OperationResult();
        result.IsSuccessfull = true;
        var user = await _repository.GetByIdAsync(id);

        if (user == null)
        {
            result.IsSuccessfull = false;
            result.ErrorCodes.Add(Errors.ItemNotFound);
            return result;
        }
        // The built-in administrator may never be deleted.
        if (SystemUsers.IsDefaultAdmin(user))
        {
            result.IsSuccessfull = false;
            result.ErrorCodes.Add(Errors.OperationNotAllowed);
            return result;
        }
        // Soft delete only. Active is deliberately left untouched so the
        // account's enabled state survives a future restore.
        user.IsDeleted = true;
        await _repository.SaveAsync();
        return result;
    }

    /// <summary>
    /// A role is assignable only when it exists and maps to one of the three
    /// allowed roles: Admin, Management, Auditor.
    /// </summary>
    private async Task<bool> IsAllowedRoleAsync(Guid? roleId)
    {
        if (!roleId.HasValue)
            return false;

        // Fully qualified: RoleEnum exists in both Entity.Entity and SharedKernel,
        // and Role.Code is the Entity.Entity one.
        return await _context.Roles.AnyAsync(r =>
            r.Id == roleId.Value
            && r.Code.HasValue
            && (r.Code == Entity.Entity.RoleEnum.Admin
             || r.Code == Entity.Entity.RoleEnum.Management
             || r.Code == Entity.Entity.RoleEnum.Auditor));
    }
    public async Task<User> GetUserById(Guid id)
    {
        var user = await _context.Users
               .Include(u => u.Role)
               .FirstOrDefaultAsync(u => u.Id == id);

        if (user == null) return null;

        return user;
    }
    public async Task<UserForm> GetUserByUsername(string username)
    {
        var user = await _context.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Email == username);
        if (user == null)
            return null;

        var form = new UserForm
        {
            Id = user.Id,
            FullName = user.FullName,
            Email = user.Email,
            Mobile = user.Mobile,
            RoleId = user.RoleId,
            Active = user.Active,
        };
        return form;
    }
    public async Task<UserFormData> GetUsersFormData()
    {
        UserFormData result = new()
        {
            Roles = await _context.Roles
                .Select(item => new Hook<Guid, string>
                {
                    Id = item.Id,
                    Text = item.Name
                }).Distinct().ToListAsync(),
        };
        return result;
    }
    public async Task<OperationResult> ChangePassword(ChangePassword model)
    {
        var result = new OperationResult();
        result.IsSuccessfull = true;
        var user = await _repository.GetByIdAsync(model.Id);
        if (user == null)
        {
            result.IsSuccessfull = false;
            return result;
        }
        if (result.IsSuccessfull)
        {
            byte[] passwordHash = null;
            byte[] passwordSalt = null;
            CreatePasswordHash(model.NewPassword, out passwordHash, out passwordSalt);

            user.PasswordHash = passwordHash;
            user.PasswordSalt = passwordSalt;

            await _repository.SaveAsync();
        }
        return result;
    }
    public void CreatePasswordHash(string password, out byte[] passwordHash, out byte[] passwordSalt)
    {
        using (var hmac = new System.Security.Cryptography.HMACSHA512())
        {
            passwordSalt = hmac.Key;
            passwordHash = hmac.ComputeHash(System.Text.Encoding.UTF8.GetBytes(password));
        }
    }
}
