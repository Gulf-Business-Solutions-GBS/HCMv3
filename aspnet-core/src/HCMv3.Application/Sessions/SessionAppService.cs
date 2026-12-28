using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.Auditing;
using Abp.Runtime.Session;
using Microsoft.EntityFrameworkCore;
using HCMv3.Authentication.TwoFactor;
using HCMv3.Editions;
using HCMv3.MultiTenancy.Payments;
using HCMv3.Sessions.Dto;
using HCMv3.SystemSettings.Services;
using HCMv3.UiCustomization;
using HCMv3.Authorization.Delegation;
using HCMv3.Authorization.Users;
using Abp.Domain.Uow;
using Abp.Localization;
using HCMv3.Features;
using HCMv3.Authorization.PasswordlessLogin;
using Abp.Domain.Repositories;
using Abp.Authorization.Users;
using Abp.Configuration;
using HCMv3.Configuration;
using HCMv3.SetupChecks;

namespace HCMv3.Sessions;

public class SessionAppService : HCMv3AppServiceBase, ISessionAppService
{
    private readonly IUiThemeCustomizerFactory _uiThemeCustomizerFactory;
    private readonly ISubscriptionPaymentRepository _subscriptionPaymentRepository;
    private readonly IUserDelegationConfiguration _userDelegationConfiguration;
    private readonly IUnitOfWorkManager _unitOfWorkManager;
    private readonly EditionManager _editionManager;
    private readonly ISettingManager _settingManager;
    private readonly ILocalizationContext _localizationContext;
    private readonly IRepository<UserLogin, long> _userLoginRepository;
    private readonly ISysSettingsAccessor _sysSettingsAccessor;

    public SessionAppService(
        IUiThemeCustomizerFactory uiThemeCustomizerFactory,
        ISubscriptionPaymentRepository subscriptionPaymentRepository,
        IUserDelegationConfiguration userDelegationConfiguration,
        IUnitOfWorkManager unitOfWorkManager,
        EditionManager editionManager,
        ISettingManager settingManager,
        ILocalizationContext localizationContext,
        IRepository<UserLogin, long> userLoginRepository,
        ISysSettingsAccessor sysSettingsAccessor)
    {
        _sysSettingsAccessor = sysSettingsAccessor;
        _uiThemeCustomizerFactory = uiThemeCustomizerFactory;
        _subscriptionPaymentRepository = subscriptionPaymentRepository;
        _userDelegationConfiguration = userDelegationConfiguration;
        _unitOfWorkManager = unitOfWorkManager;
        _editionManager = editionManager;
        _settingManager = settingManager;
        _localizationContext = localizationContext;
        _userLoginRepository = userLoginRepository;
    }

    [DisableAuditing]
    public async Task<GetCurrentLoginInformationsOutput> GetCurrentLoginInformations()
    {
        var isQrLoginEnabled = await _settingManager.GetSettingValueAsync<bool>(AppSettings.UserManagement.IsQrLoginEnabled);
        var isSessionManagementEnabled = await _settingManager.GetSettingValueAsync<bool>(AppSettings.UserManagement.SessionManagement.IsEnabled);
        var isSessionRevocationEnabled = await _settingManager.GetSettingValueAsync<bool>(AppSettings.UserManagement.SessionManagement.IsSessionRevocationEnabled);

        return await _unitOfWorkManager.WithUnitOfWorkAsync(async () =>
        {
            var output = new GetCurrentLoginInformationsOutput
            {
                IsSessionManagementEnabled = isSessionManagementEnabled,
                IsSessionRevocationEnabled = isSessionRevocationEnabled,
                Application = new ApplicationInfoDto
                {
                    Version = AppVersionHelper.Version,
                    ProductVersion = ReleaseLog.Embedded.Version,
                    ReleaseDate = AppVersionHelper.ReleaseDate,
                    Features = new Dictionary<string, bool>(),
                    Currency = HCMv3Consts.Currency,
                    CurrencySign = HCMv3Consts.CurrencySign,
                    AllowTenantsToChangeEmailSettings = HCMv3Consts.AllowTenantsToChangeEmailSettings,
                    UserDelegationIsEnabled = _userDelegationConfiguration.IsEnabled,
                    IsQrLoginEnabled = isQrLoginEnabled,
                    TwoFactorCodeExpireSeconds = TwoFactorCodeCacheItem.DefaultSlidingExpireTime.TotalSeconds,
                    PasswordlessLoginCodeExpireSeconds =
                        PasswordlessLoginCodeCacheItem.DefaultSlidingExpireTime.TotalSeconds,
                }
            };

            var uiCustomizer = await _uiThemeCustomizerFactory.GetCurrentUiCustomizer();
            output.Theme = await uiCustomizer.GetUiSettings();

            if (AbpSession.TenantId.HasValue)
            {
                output.Tenant = await GetTenantLoginInfo(AbpSession.GetTenantId());
            }

            if (AbpSession.ImpersonatorTenantId.HasValue)
            {
                output.ImpersonatorTenant = await GetTenantLoginInfo(AbpSession.ImpersonatorTenantId.Value);
            }

            if (AbpSession.UserId.HasValue)
            {
                output.User = ObjectMapper.Map<UserLoginInfoDto>(await GetCurrentUserAsync());
                output.User.LoginType = await GetUserLoginTypeAsync(output.User.Id);
            }

            if (AbpSession.ImpersonatorUserId.HasValue)
            {
                output.ImpersonatorUser = ObjectMapper.Map<UserLoginInfoDto>(await GetImpersonatorUserAsync());
            }

            if (output.Tenant == null)
            {
                return output;
            }

            if (output.Tenant.Edition != null)
            {
                var lastPayment =
                    await _subscriptionPaymentRepository.GetLastCompletedPaymentOrDefaultAsync(output.Tenant.Id,
                        null, null);
                if (lastPayment != null)
                {
                    output.Tenant.Edition.IsHighestEdition = IsEditionHighest(output.Tenant.Edition.Id,
                        lastPayment.GetPaymentPeriodType());
                }
            }

            output.Tenant.SubscriptionDateString = GetTenantSubscriptionDateString(output);
            output.Tenant.CreationTimeString = output.Tenant.CreationTime.ToString("d");

            return output;
        });
    }

    private async Task<TenantLoginInfoDto> GetTenantLoginInfo(int tenantId)
    {
        var tenant = await TenantManager.Tenants
            .Include(t => t.Edition)
            .FirstAsync(t => t.Id == AbpSession.GetTenantId());

        var tenantLoginInfo = ObjectMapper
            .Map<TenantLoginInfoDto>(tenant);

        // Legacy WebApplication.SetupStartupDashboard read ManageGeneralSettings.StartupDashboard at login.
        var generalSettings = await _sysSettingsAccessor.GetGeneralSettingsAsync();
        tenantLoginInfo.StartupDashboard = generalSettings?.StartupDashboard?.Trim();

        // Legacy Module.cs ("Apply DateTime format") read these four at startup and applied them to every
        // date and time field, with these same fallbacks for a blank setting.
        tenantLoginInfo.DateEditMask = ValueOrDefault(generalSettings?.DateEditMask, "dd/MM/yyyy");
        tenantLoginInfo.DateDisplayFormat = ValueOrDefault(generalSettings?.DateDisplayFormat, "{0:dd/MM/yyyy}");
        tenantLoginInfo.TimeEditMask = ValueOrDefault(generalSettings?.TimeEditMask, "HH:mm");
        tenantLoginInfo.TimeDisplayFormat = ValueOrDefault(generalSettings?.TimeDisplayFormat, "{0:HH\\:mm}");

        // Legacy Module.cs set NotificationsModule.ShowNotificationsWindow from this setting at logon.
        var notificationSettings = await _sysSettingsAccessor.GetNotificationSettingsAsync();
        tenantLoginInfo.DisableNotificationWindow = notificationSettings?.DisableNotificationWindow ?? false;

        if (!tenant.EditionId.HasValue)
        {
            return tenantLoginInfo;
        }

        var features = FeatureManager
            .GetAll()
            .Where(feature =>
                (feature[FeatureMetadata.CustomFeatureKey] as FeatureMetadata)?.IsVisibleOnPricingTable ?? false);

        var featureDictionary = features.ToDictionary(feature => feature.Name, f => f);

        tenantLoginInfo.FeatureValues = (await _editionManager.GetFeatureValuesAsync(tenant.EditionId.Value))
            .Where(featureValue => featureDictionary.ContainsKey(featureValue.Name))
            .Select(fv => new NameValueDto(
                featureDictionary[fv.Name].DisplayName.Localize(_localizationContext),
                featureDictionary[fv.Name].GetValueText(fv.Value, _localizationContext))
            )
            .ToList();

        return tenantLoginInfo;
    }

    private bool IsEditionHighest(int editionId, PaymentPeriodType paymentPeriodType)
    {
        var topEdition = GetHighestEditionOrNullByPaymentPeriodType(paymentPeriodType);
        if (topEdition == null)
        {
            return false;
        }

        return editionId == topEdition.Id;
    }

    private SubscribableEdition GetHighestEditionOrNullByPaymentPeriodType(PaymentPeriodType paymentPeriodType)
    {
        var editions = TenantManager.EditionManager.Editions;
        if (editions == null || !editions.Any())
        {
            return null;
        }

        var query = editions.Cast<SubscribableEdition>();

        switch (paymentPeriodType)
        {
            case PaymentPeriodType.Monthly:
                query = query.OrderByDescending(e => e.MonthlyPrice ?? 0);
                break;
            case PaymentPeriodType.Annual:
                query = query.OrderByDescending(e => e.AnnualPrice ?? 0);
                break;
        }

        return query.FirstOrDefault();
    }

    private static string ValueOrDefault(string value, string fallback)
    {
        return string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
    }

    private string GetTenantSubscriptionDateString(GetCurrentLoginInformationsOutput output)
    {
        return output.Tenant.SubscriptionEndDateUtc == null
            ? L("Unlimited")
            : output.Tenant.SubscriptionEndDateUtc?.ToString("d");
    }

    public async Task<UpdateUserSignInTokenOutput> UpdateUserSignInToken()
    {
        if (AbpSession.UserId <= 0)
        {
            throw new Exception(L("ThereIsNoLoggedInUser"));
        }

        var user = await UserManager.GetUserAsync(AbpSession.ToUserIdentifier());
        user.SetSignInToken();
        return new UpdateUserSignInTokenOutput
        {
            SignInToken = user.SignInToken,
            EncodedUserId = Convert.ToBase64String(Encoding.UTF8.GetBytes(user.Id.ToString())),
            EncodedTenantId = user.TenantId.HasValue
                ? Convert.ToBase64String(Encoding.UTF8.GetBytes(user.TenantId.Value.ToString()))
                : ""
        };
    }

    protected virtual async Task<User> GetImpersonatorUserAsync()
    {
        using (CurrentUnitOfWork.SetTenantId(AbpSession.ImpersonatorTenantId))
        {
            var user = await UserManager.FindByIdAsync(AbpSession.ImpersonatorUserId.ToString());
            if (user == null)
            {
                throw new Exception("User not found!");
            }

            return user;
        }
    }

    private async Task<LoginType> GetUserLoginTypeAsync(long userId)
    {
        if (await UserHasLoginRecordAAsync(userId))
        {
            return LoginType.External;
        }

        return LoginType.Local;
    }

    private async Task<bool> UserHasLoginRecordAAsync(long userId)
    {
        var query = await _userLoginRepository.GetAllAsync();
        var user = await query
            .AnyAsync(x => x.UserId == userId);
        return user;
    }
}
