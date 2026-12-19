using System;

namespace DTO
{
  public class UserList
    {
        public Guid? Id { get; set; }
        public string FullName { get; set; }
        public string Email { get; set; }
        public string Mobile { get; set; }
        public string RoleName { get; set; }

        /// <summary>Account enabled flag. Deleted users are excluded from the list entirely.</summary>
        public bool Active { get; set; }
    }
}
