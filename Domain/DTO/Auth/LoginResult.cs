using Entity.WorkContext;

namespace DTO;

public enum LoginFailureReason
{
    None = 0,
    /// <summary>Unknown email, wrong password, or a soft-deleted account.</summary>
    InvalidCredentials = 1,
    /// <summary>Credentials were correct but the account is not active.</summary>
    AccountDisabled = 2
}

public class LoginResult
{
    public LoggedInUser User { get; set; }

    public LoginFailureReason Reason { get; set; } = LoginFailureReason.None;

    public bool IsSuccessfull => User != null && Reason == LoginFailureReason.None;
}
