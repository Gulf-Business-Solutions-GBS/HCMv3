using System;
using System.Linq.Expressions;

namespace HCMv3.PayrollManagement;

/// <summary>
/// The wage types each Grade (EmployeeSubGroup) tab may pick, ported from the legacy XAF
/// <c>DataSourceProperty</c> collections on EmployeeSubGroupPayment, EmployeeSubGroupAssetAllowance,
/// EmployeeSubGroupCommission and EmployeeSubGroupWageType. Every one excludes inactive wage types, arrear
/// wage types and the system wage type <see cref="SystemWageTypeCode"/>.
/// </summary>
public static class WageTypeLookupFilters
{
    public const string SystemWageTypeCode = "9000";

    public static Expression<Func<WageType, bool>> For(WageTypeLookupPurpose purpose)
    {
        switch (purpose)
        {
            case WageTypeLookupPurpose.SubGroupPayment:
                return w => w.Status
                            && w.BillingType == BillingType.Earning
                            && w.IncludeInBasicPay
                            && !w.IncludeInArrearPay
                            && w.Code != SystemWageTypeCode;

            case WageTypeLookupPurpose.SubGroupAssetAllowance:
                return w => w.Status
                            && w.BillingType == BillingType.Deduction
                            && !w.IncludeInBasicPay
                            && !w.IncludeInCalculatedPay
                            && !w.IncludeInArrearPay
                            && w.Code != SystemWageTypeCode;

            case WageTypeLookupPurpose.SubGroupCommission:
                return w => w.Status
                            && w.BillingType == BillingType.Earning
                            && w.IncludeInCalculatedPay
                            && !w.IncludeInArrearPay
                            && w.Code != SystemWageTypeCode;

            case WageTypeLookupPurpose.SubGroupWageType:
                return w => w.Status
                            && w.BillingType == BillingType.Earning
                            && w.IncludeInBasicPay
                            && !w.IncludeInCalculatedPay
                            && !w.IncludeInArrearPay
                            && w.Code != SystemWageTypeCode;

            default:
                return w => true;
        }
    }
}
