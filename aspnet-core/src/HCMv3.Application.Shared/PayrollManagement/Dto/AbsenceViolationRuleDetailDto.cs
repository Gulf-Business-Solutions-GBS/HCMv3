using Abp.Application.Services.Dto;

namespace HCMv3.PayrollManagement.Dto;

/// <summary>
/// Read/list DTO for <see cref="AbsenceViolationRuleDetail"/>.
/// </summary>
public class AbsenceViolationRuleDetailDto : EntityDto<int>
{
    public int AbsenceViolationRuleId { get; set; }

    public string AbsenceViolationRuleName { get; set; }

    public int Step { get; set; }

    public int DayInterval { get; set; }

    public AbsenceViolationAction Action { get; set; }

    public int? ActionTypeId { get; set; }

    /// <summary>
    /// Name of the absence type (Action = Leave) or disciplinary type (Action = Violation) that
    /// <see cref="ActionTypeId"/> points to; empty for a notification step.
    /// </summary>
    public string ActionTypeName { get; set; }

    public bool HoldTillPunchFound { get; set; }

    public int? NotificationConfigId { get; set; }

    public string NotificationConfigName { get; set; }
}
