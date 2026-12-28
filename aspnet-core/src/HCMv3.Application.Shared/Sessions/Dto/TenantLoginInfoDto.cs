using System;
using System.Collections.Generic;
using Abp.Application.Services.Dto;
using Abp.Timing;
using HCMv3.MultiTenancy.Payments;

namespace HCMv3.Sessions.Dto;

public class TenantLoginInfoDto : EntityDto
{
    public string TenancyName { get; set; }

    public string Name { get; set; }

    public virtual Guid? DarkLogoId { get; set; }

    public virtual string DarkLogoFileType { get; set; }

    public virtual Guid? DarkLogoMinimalId { get; set; }

    public virtual string DarkLogoMinimalFileType { get; set; }

    public virtual Guid? LightLogoId { get; set; }

    public virtual string LightLogoFileType { get; set; }

    public virtual Guid? LightLogoMinimalId { get; set; }

    public virtual string LightLogoMinimalFileType { get; set; }

    public Guid? CustomCssId { get; set; }

    public DateTime? SubscriptionEndDateUtc { get; set; }

    public bool IsInTrialPeriod { get; set; }

    public SubscriptionPaymentType SubscriptionPaymentType { get; set; }

    public EditionInfoDto Edition { get; set; }

    public List<NameValueDto> FeatureValues { get; set; }

    public DateTime CreationTime { get; set; }

    public PaymentPeriodType PaymentPeriodType { get; set; }

    public string SubscriptionDateString { get; set; }

    public string CreationTimeString { get; set; }

    /// <summary>
    /// Legacy <c>ManageGeneralSettings.StartupDashboard</c> (<c>WebApplication.SetupStartupDashboard</c>):
    /// the page the application opens on after login. In HCMv3 it is an application route such as
    /// <c>/app/main/home</c>; blank means the default landing page.
    /// </summary>
    public string StartupDashboard { get; set; }

    /// <summary>
    /// Legacy <c>ManageNotificationSettings.DisableNotificationWindow</c>
    /// (<c>NotificationsModule.ShowNotificationsWindow</c>, set at logon): when on, a new notification does
    /// not pop up by itself; it is still counted and listed under the bell.
    /// </summary>
    public bool DisableNotificationWindow { get; set; }

    /// <summary>
    /// Legacy <c>ManageGeneralSettings.DateEditMask</c> (<c>Module.cs</c>, "Apply DateTime format"): the format
    /// a date is typed in, in every date field. "dd/MM/yyyy" when the setting is blank, as in legacy.
    /// </summary>
    public string DateEditMask { get; set; }

    /// <summary>
    /// Legacy <c>ManageGeneralSettings.DateDisplayFormat</c>: the format a date is shown in. Kept as it is
    /// stored, a .NET composite format such as <c>{0:dd/MM/yyyy}</c>; the client takes the part inside.
    /// </summary>
    public string DateDisplayFormat { get; set; }

    /// <summary>Legacy <c>ManageGeneralSettings.TimeEditMask</c>; "HH:mm" when blank.</summary>
    public string TimeEditMask { get; set; }

    /// <summary>Legacy <c>ManageGeneralSettings.TimeDisplayFormat</c>; <c>{0:HH\:mm}</c> when blank.</summary>
    public string TimeDisplayFormat { get; set; }

    public TenantLoginInfoDto()
    {
        FeatureValues = new List<NameValueDto>();
    }

    public bool IsInTrial()
    {
        return IsInTrialPeriod;
    }

    public bool SubscriptionIsExpiringSoon(int subscriptionExpireNootifyDayCount)
    {
        if (SubscriptionEndDateUtc.HasValue)
        {
            return Clock.Now.ToUniversalTime().AddDays(subscriptionExpireNootifyDayCount) >= SubscriptionEndDateUtc.Value;
        }

        return false;
    }

    public int GetSubscriptionExpiringDayCount()
    {
        if (!SubscriptionEndDateUtc.HasValue)
        {
            return 0;
        }

        return Convert.ToInt32(SubscriptionEndDateUtc.Value.ToUniversalTime().Subtract(Clock.Now.ToUniversalTime()).TotalDays);
    }

    public bool HasRecurringSubscription()
    {
        return SubscriptionPaymentType != SubscriptionPaymentType.Manual;
    }

    public virtual bool HasLogo()
    {
        return (DarkLogoId != null && DarkLogoFileType != null) ||
               (LightLogoId != null && LightLogoFileType != null) ||
               (DarkLogoMinimalId != null && DarkLogoMinimalFileType != null) ||
               (LightLogoMinimalId != null && LightLogoMinimalFileType != null);
    }
}

