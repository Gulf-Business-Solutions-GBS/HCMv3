using System;
using System.Threading.Tasks;
using Abp.Domain.Services;

namespace HCMv3.HcmNotifications.MissedPunch;

/// <summary>
/// The Time Policy "Notification" settings at work: tells the configured people when an employee has not
/// punched in (or out) by the duty start (or end) plus the policy's time limit. Ported from legacy
/// <c>NotificationService.SendMissedPunchInEmail</c> / <c>SendMissedPunchOutEmail</c>.
/// </summary>
public interface IMissedPunchNotificationService : IDomainService
{
    /// <summary>Employees notified as missing their punch in, as of <paramref name="now"/>.</summary>
    Task<int> SendMissedPunchInAsync(DateTime now);

    /// <summary>Employees notified as missing their punch out, as of <paramref name="now"/>.</summary>
    Task<int> SendMissedPunchOutAsync(DateTime now);
}
