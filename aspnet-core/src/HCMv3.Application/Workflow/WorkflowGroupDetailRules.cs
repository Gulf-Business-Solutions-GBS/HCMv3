using System;

namespace HCMv3.Workflow;

/// <summary>
/// The per-request-type rules of legacy <c>WorkflowGroupDetail</c> (its <c>Classify</c>,
/// <c>RequestSubTypeCaption</c>, <c>RequestSubTypeName</c> and <c>CustomSubTypeName</c> members), restated
/// against HCMv3's transaction type catalog: legacy classified a request by its class name, here the
/// catalog's <c>SubTypeSource</c> already says which table the sub type comes from.
/// </summary>
public static class WorkflowGroupDetailRules
{
    /// <summary>
    /// Localization key of the Request SubType caption for a sub type source. Legacy changed the caption with
    /// the request type: "Leave Type" for leave, "Violation Type" for disciplinary, and so on.
    /// </summary>
    public static string SubTypeCaptionKey(string subTypeSource)
    {
        return subTypeSource switch
        {
            WorkflowSubTypeSources.AbsenceType => "LeaveType",
            WorkflowSubTypeSources.DocumentType => "DocumentType",
            WorkflowSubTypeSources.DisciplinaryType => "ViolationType",
            WorkflowSubTypeSources.PersonalAction => "PersonalAction",
            WorkflowSubTypeSources.HRServiceType => "ServiceType",
            WorkflowSubTypeSources.ITServiceType => "ServiceType",
            WorkflowSubTypeSources.FormType => "FormType",
            WorkflowSubTypeSources.LoanType => "LoanType",
            WorkflowSubTypeSources.AttendanceType => "AttendanceType",
            WorkflowSubTypeSources.TransType => "PunchType",
            WorkflowSubTypeSources.ClearanceRequestType => "ClearanceType",
            WorkflowSubTypeSources.TravelType => "TravelType",
            WorkflowSubTypeSources.Duty => "Duty",
            _ => "RequestSubType"
        };
    }

    /// <summary>
    /// The table a request type's Custom SubType comes from, or null when the type has none. Legacy offered a
    /// Custom SubType (a leave type) only on its absence-request type and hid the field for every other.
    /// </summary>
    public static string CustomSubTypeSource(string requestTypeName)
    {
        return Contains(requestTypeName, "absencerequest") ? WorkflowSubTypeSources.AbsenceType : null;
    }

    /// <summary>
    /// The restriction legacy put on a sub type dropdown: active leave types only; document requests list
    /// the updatable document types and letter requests the letter types. Null means every row.
    /// </summary>
    public static (string Property, bool Value)? SubTypeFilter(string subTypeSource, string requestTypeName)
    {
        if (subTypeSource == WorkflowSubTypeSources.AbsenceType)
        {
            return ("IsActive", true);
        }

        if (subTypeSource == WorkflowSubTypeSources.DocumentType)
        {
            if (Contains(requestTypeName, "letter"))
            {
                return ("IsLetterType", true);
            }

            if (string.Equals(requestTypeName, "EmployeeDocument", StringComparison.OrdinalIgnoreCase))
            {
                return ("IsLetterType", false);
            }
        }

        return null;
    }

    private static bool Contains(string value, string part)
    {
        return value != null && value.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0;
    }
}
