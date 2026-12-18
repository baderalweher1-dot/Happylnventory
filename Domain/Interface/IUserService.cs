using DTO;
using Entity;
using SharedKernel;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Domain.Interface
{
    public interface IUserService
    {
        Task<OperationResult<UserForm>> CreateAccount(UserForm form ,string CurrentId);
        Task<OperationResult<UserForm>> UpdateAccount(UserForm form);
        Task<UserForm> GetUserByUsername(string username);
        Task<User> GetUserById(Guid id);
        Task<DataTable<UserList>> GetUsersDataTable(UserFilter filter);
        Task<OperationResult> DeleteUser(Guid id);
        Task<OperationResult<UserForm>> GetUserDetails(Guid Id);
        Task<UserFormData> GetUsersFormData();
        Task<OperationResult> ChangePassword(ChangePassword model);
    }
}

