namespace HCMv3.Authorization;

/// <summary>
/// Error codes returned to clients (as the <c>code</c> of the error) by the account services,
/// so a client can react to a specific failure instead of matching on localized text.
/// </summary>
public static class AccountErrorCodes
{
    /// <summary>
    /// The password reset code is missing, already used or replaced by a newer one.
    /// The change-password page it was issued for can no longer succeed; the user must log in again.
    /// </summary>
    public const int InvalidPasswordResetCode = 1101;
}
