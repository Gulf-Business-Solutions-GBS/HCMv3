namespace HCMv3.PayrollManagement.Dto;

/// <summary>
/// Which list a violation rule step's Action Type is picked from: absence types for
/// <see cref="AbsenceViolationAction.Leave"/>, disciplinary types for <see cref="AbsenceViolationAction.Violation"/>.
/// </summary>
public class GetActionTypeOptionsInput
{
    public AbsenceViolationAction Action { get; set; }
}
