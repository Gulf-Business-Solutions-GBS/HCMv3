using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Abp.Authorization.Users;
using Abp.Domain.Repositories;
using Abp.Extensions;
using Abp.IdentityFramework;
using Abp.Notifications;
using Abp.UI;
using HCMv3.Authorization.Roles;
using HCMv3.Authorization.Users;
using HCMv3.Licensing;
using Microsoft.AspNetCore.Identity;

namespace HCMv3.PersonnelAdministration.Services;

/// <summary>
/// Legacy <c>Employee.AddSystemUser</c>: a new employee gets a login without anybody opening the Users screen.
///
/// <para>
/// As legacy: the Login ID is the one entered, or the employee code when left blank. If no user has that name,
/// one is created with the password <c>&lt;Login ID&gt;123</c>, must change it at first logon, and is given the
/// "Default Users" role (<see cref="StaticRoleNames.Tenants.DefaultUsers"/>, as legacy) plus the ESS and
/// Mobile licences when seats are free.
/// </para>
///
/// <para>
/// Differences from legacy, all forced by this port's identity model:
/// <list type="bullet">
/// <item><see cref="Employee.UserId"/> is set, because that link -- not the Login ID string -- is what Employee
/// Self Service resolves the signed-in employee by.</item>
/// <item>A user that already carries the Login ID is linked rather than ignored, unless it already belongs to
/// another employee. Legacy reached the same result through its string match.</item>
/// <item>A user must have an e-mail address, unique in the tenant. The employee's is used when it is free;
/// otherwise a placeholder under <see cref="PlaceholderEmailDomain"/>, which can never receive mail.</item>
/// <item>The initial password is NOT run through the tenant's password complexity rules -- legacy's would
/// often fail them, and it only lives until the first logon.</item>
/// <item>A tenant at its edition's maximum user count still gets the employee; only the user is skipped.</item>
/// </list>
/// </para>
///
/// Synchronous LINQ because HCMv3.Core does not use the EF Core async extensions (see
/// <c>EmployeeAbsenceCalculationService</c>).
/// </summary>
public class EmployeeUserProvisioner : HCMv3DomainServiceBase, IEmployeeUserProvisioner
{
    /// <summary>Legacy: <c>newUser.SetPassword(user + "123")</c>.</summary>
    public const string InitialPasswordSuffix = "123";

    /// <summary>".invalid" is reserved (RFC 2606): mail to it can never be delivered to anyone.</summary>
    public const string PlaceholderEmailDomain = "noemail.invalid";

    private readonly UserManager _userManager;
    private readonly RoleManager _roleManager;
    private readonly IRepository<User, long> _userRepository;
    private readonly IRepository<Employee> _employeeRepository;
    private readonly IPasswordHasher<User> _passwordHasher;
    private readonly IUserPolicy _userPolicy;
    private readonly IUserModuleLicenceManager _licenceManager;
    private readonly INotificationSubscriptionManager _notificationSubscriptionManager;

    public EmployeeUserProvisioner(
        UserManager userManager,
        RoleManager roleManager,
        IRepository<User, long> userRepository,
        IRepository<Employee> employeeRepository,
        IPasswordHasher<User> passwordHasher,
        IUserPolicy userPolicy,
        IUserModuleLicenceManager licenceManager,
        INotificationSubscriptionManager notificationSubscriptionManager)
    {
        _userManager = userManager;
        _roleManager = roleManager;
        _userRepository = userRepository;
        _employeeRepository = employeeRepository;
        _passwordHasher = passwordHasher;
        _userPolicy = userPolicy;
        _licenceManager = licenceManager;
        _notificationSubscriptionManager = notificationSubscriptionManager;
    }

    public void AssignLoginIdIfEmpty(Employee employee)
    {
        if (employee.LoginID.IsNullOrWhiteSpace() && !employee.Code.IsNullOrWhiteSpace())
        {
            employee.LoginID = employee.Code.Trim();
        }
    }

    public async Task EnsureUserAsync(Employee employee)
    {
        if (employee.UserId.HasValue || employee.LoginID.IsNullOrWhiteSpace())
        {
            return;
        }

        var loginId = employee.LoginID.Trim();
        var normalizedLoginId = loginId.ToUpperInvariant();

        var existingUserId = _userRepository.GetAll()
            .Where(u => u.NormalizedUserName == normalizedLoginId)
            .Select(u => (long?)u.Id)
            .FirstOrDefault();

        if (existingUserId.HasValue)
        {
            // Legacy created nothing here and its LoginID == UserName match then treated that user as this
            // employee. The explicit link says the same thing -- unless the user is already somebody else.
            var linkedElsewhere = _employeeRepository.GetAll()
                .Any(e => e.UserId == existingUserId.Value && e.Id != employee.Id);

            if (!linkedElsewhere)
            {
                employee.UserId = existingUserId.Value;
                await _licenceManager.AssignOnEmployeeLinkAsync(existingUserId.Value);
            }

            return;
        }

        if (await IsUserLimitReachedAsync(employee.TenantId))
        {
            return;
        }

        var role = _roleManager.Roles.FirstOrDefault(r => r.Name == StaticRoleNames.Tenants.DefaultUsers);
        if (role == null)
        {
            // Legacy: throw new Exception("Role \"Default Users\" not found").
            throw new UserFriendlyException(L("EmployeeUserRoleNotFound", StaticRoleNames.Tenants.DefaultUsers));
        }

        var user = new User
        {
            TenantId = employee.TenantId,
            UserName = loginId,
            Name = employee.FirstNameEn.Truncate(AbpUserBase.MaxNameLength),
            Surname = employee.LastNameEn.Truncate(AbpUserBase.MaxSurnameLength),
            EmailAddress = EmailFor(employee, loginId),
            IsActive = true,
            // Nobody is going to click a confirmation link sent to a placeholder address, and a tenant that
            // requires confirmed e-mail would otherwise lock every new employee out.
            IsEmailConfirmed = true,
            ShouldChangePasswordOnNextLogin = true,
            Roles = new List<UserRole>()
        };

        user.SetNormalizedNames();
        user.Password = _passwordHasher.HashPassword(user, loginId + InitialPasswordSuffix);
        user.Roles.Add(new UserRole(employee.TenantId, user.Id, role.Id));

        (await _userManager.CreateAsync(user)).CheckErrors(LocalizationManager);

        // To get the new user's Id.
        await CurrentUnitOfWork.SaveChangesAsync();

        employee.UserId = user.Id;

        await _notificationSubscriptionManager.SubscribeToAllAvailableNotificationsAsync(user.ToUserIdentifier());

        // Legacy gave a new employee user its ESS and Mobile licences when seats were free; skips quietly when
        // they are not.
        await _licenceManager.AssignOnEmployeeLinkAsync(user.Id);
    }

    /// <summary>
    /// The edition's Maximum User Count. Reaching it must not stop HR hiring somebody, so the employee is saved
    /// without a user and an administrator creates and links one once there is room.
    /// </summary>
    private async Task<bool> IsUserLimitReachedAsync(int tenantId)
    {
        try
        {
            await _userPolicy.CheckMaxUserCountAsync(tenantId);
            return false;
        }
        catch (UserFriendlyException)
        {
            Logger.Warn("No user was created for a new employee: the tenant has reached its maximum user count.");
            return true;
        }
    }

    private string EmailFor(Employee employee, string loginId)
    {
        var email = employee.Email?.Trim();

        if (!email.IsNullOrEmpty() && email.Length <= AbpUserBase.MaxEmailAddressLength)
        {
            var normalizedEmail = email.ToUpperInvariant();
            if (!_userRepository.GetAll().Any(u => u.NormalizedEmailAddress == normalizedEmail))
            {
                return email;
            }
        }

        return loginId + "@" + PlaceholderEmailDomain;
    }
}
