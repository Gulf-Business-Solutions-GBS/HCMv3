---
helpId: pa.employee-fn-fpayment.edit
lang: en
title: Employee Full & Final Payments — Create / Edit
entity: HCMv3.PersonnelAdministration.EmployeeFnFPayment
surfaces:
  - angular/src/app/admin/personnel-administration/employee-detail/fnf-payments/create-or-edit-employee-fnf-payment-modal.component.html
audience: [admin]
permissions: [Pages.PersonnelAdministration.EmployeeFnFPayments.Create]
---

## Overview

The employee's full and final settlement at the end of service.

An end-of-service payroll run includes employees whose compensation date falls in its period, and needs a settlement whose compensation date equals the run's payment date. The amounts, days and counts on this form are recorded for reference: payroll calculates the settlement itself and does not read them at present.

When the employee still owes on a loan, the form shows **Settle the open loans in this payment**. Tick it to recover the whole remaining loan balance on the compensation date; without it, an employee with an open loan cannot be settled.

## CompensationDate {#EmployeeFnFPayment.CompensationDate}
<!-- alias: loc:CompensationDate, dom:EmployeeFnFPayment_CompensationDate -->

**What it is.** The date the settlement is paid.

**Example.** 15 Sep 2026

**Why it matters.** Decides which end-of-service run includes the employee. The employee information report shows the settlement as done once this date has passed.

**Rules.** Required. Date value.

## LeaveAccrualDays {#EmployeeFnFPayment.LeaveAccrualDays}
<!-- alias: loc:LeaveAccrualDays, dom:EmployeeFnFPayment_LeaveAccrualDays -->

**What it is.** All the annual leave days the employee has earned.

**Example.** 120.50

## LeaveRemainingDays {#EmployeeFnFPayment.LeaveRemainingDays}
<!-- alias: loc:LeaveRemainingDays, dom:EmployeeFnFPayment_LeaveRemainingDays -->

**What it is.** The annual leave days still untaken: earned, less used, adjusted and forfeited.

**Example.** 18.50

**Why it matters.** You cannot pay out more leave days than this.

## LeaveCompensateDays {#EmployeeFnFPayment.LeaveCompensateDays}
<!-- alias: loc:LeaveCompensateDays, dom:EmployeeFnFPayment_LeaveCompensateDays -->

**What it is.** Leave days compensated.

**Example.** 18

**Why it matters.** Recorded only; payroll and reports do not read it at present.

**Rules.** Optional. Number.

## ExpectedLeaveAmount {#EmployeeFnFPayment.ExpectedLeaveAmount}
<!-- alias: loc:ExpectedLeaveAmount, dom:EmployeeFnFPayment_ExpectedLeaveAmount -->

**What it is.** What the leave days being paid out come to: the days times the employee's daily leave pay on the compensation date.

**Example.** 18.5 days = 889.423

**Why it matters.** It is zero until the days and the compensation date are entered.

## IndemnityAccrualDays {#EmployeeFnFPayment.GratuityAccrualDays}
<!-- alias: loc:IndemnityAccrualDays, dom:EmployeeFnFPayment_GratuityAccrualDays -->

**What it is.** All the indemnity days earned up to the last day in service, after unpaid days are taken out. It is the full entitlement, before any reduction for resigning.

**Example.** 75

## IndemnityRemainingDays {#EmployeeFnFPayment.GratuityRemDays}
<!-- alias: loc:IndemnityRemainingDays, dom:EmployeeFnFPayment_GratuityRemDays -->

**What it is.** The indemnity days on the employee's quota that have not been paid yet.

**Example.** 60

**Why it matters.** You cannot pay out more indemnity days than this.

## GratuityCompensateDays {#EmployeeFnFPayment.GratuityCompensateDays}
<!-- alias: loc:GratuityCompensateDays, dom:EmployeeFnFPayment_GratuityCompensateDays -->

**What it is.** Indemnity days compensated.

**Example.** 255

**Why it matters.** Recorded only; payroll and reports do not read it at present.

**Rules.** Optional. Number.

## SuggestedCompensateDays {#EmployeeFnFPayment.SuggestedCompensateDays}
<!-- alias: loc:SuggestedCompensateDays, dom:EmployeeFnFPayment_SuggestedCompensateDays -->

**What it is.** The indemnity days the system suggests paying: the days earned, times the percentage due for this kind of separation and length of service.

**Example.** 75 days at 50% = 37.5

**Why it matters.** It is zero if no indemnity rule matches the employee.

## IndemnityCompensateAmount {#EmployeeFnFPayment.IndemnityCompensateAmount}
<!-- alias: loc:IndemnityCompensateAmount, dom:EmployeeFnFPayment_IndemnityCompensateAmount -->

**What it is.** The indemnity amount compensated.

**Example.** 4250.000

**Why it matters.** Recorded only; payroll and reports do not read it at present.

**Rules.** Optional. Number.

## SuggestedCompensateAmount {#EmployeeFnFPayment.SuggestedCompensateAmount}
<!-- alias: loc:SuggestedCompensateAmount, dom:EmployeeFnFPayment_SuggestedCompensateAmount -->

**What it is.** The value of the suggested indemnity days, using the pay lines that count towards indemnity.

**Example.** 1,802.885

## IndemnityPayAdjustment {#EmployeeFnFPayment.IndemnityPayAdjustment}
<!-- alias: loc:IndemnityPayAdjustment, dom:EmployeeFnFPayment_IndemnityPayAdjustment -->

**What it is.** An adjustment to the indemnity pay.

**Example.** -50.000

**Why it matters.** Recorded only; payroll and reports do not read it at present.

**Rules.** Optional. Number.

## TotalIndemnityPay {#EmployeeFnFPayment.TotalIndemnityPay}
<!-- alias: loc:TotalIndemnityPay, dom:EmployeeFnFPayment_TotalIndemnityPay -->

**What it is.** The indemnity that will be paid: the compensated amount plus any adjustment you entered.

**Example.** 1,850.000

## JoiningDate {#EmployeeFnFPayment.JoiningDate}
<!-- alias: loc:JoiningDate, dom:EmployeeFnFPayment_JoiningDate -->

**What it is.** The day the employee joined, from the employee's file.

## LastDayInService {#EmployeeFnFPayment.LastDayInService}
<!-- alias: loc:LastDayInService, dom:EmployeeFnFPayment_LastDayInService -->

**What it is.** The employee's last day, from the latest separation that has not been revoked.

**Why it matters.** If it is wrong, correct the separation record, not this form.

## TotalUnpaidDays {#EmployeeFnFPayment.TotalUnpaidDays}
<!-- alias: loc:TotalUnpaidDays, dom:EmployeeFnFPayment_TotalUnpaidDays -->

**What it is.** The unpaid and absent days between the start of the first contract and the last day in service. They reduce the service counted for indemnity.

**Example.** 14

## BasicPayStart {#EmployeeFnFPayment.BasicPayStart}
<!-- alias: loc:BasicPayStart, dom:EmployeeFnFPayment_BasicPayStart -->

**What it is.** The start date of the basic pay record in force today.

## BasicPayEnd {#EmployeeFnFPayment.BasicPayEnd}
<!-- alias: loc:BasicPayEnd, dom:EmployeeFnFPayment_BasicPayEnd -->

**What it is.** The end date of the basic pay record in force today.

## BasicTotal {#EmployeeFnFPayment.BasicTotal}
<!-- alias: loc:BasicTotal, dom:EmployeeFnFPayment_BasicTotal -->

**What it is.** The total of the basic pay record in force today.

**Example.** 1,250.000

**Why it matters.** If pay changed after the compensation date, this can differ from the pay the settlement uses.

## SuggestedBonusPay {#EmployeeFnFPayment.SuggestedBonusPay}
<!-- alias: loc:SuggestedBonusPay, dom:EmployeeFnFPayment_SuggestedBonusPay -->

**What it is.** The most that can be settled as bonus: the average of the bonus payments recorded for the employee while in service.

**Example.** 400.000

**Why it matters.** Compensate Bonus Pay cannot be more than this.

## CompensateBonusPay {#EmployeeFnFPayment.CompensateBonusPay}
<!-- alias: loc:CompensateBonusPay, dom:EmployeeFnFPayment_CompensateBonusPay -->

**What it is.** The bonus amount settled.

**Example.** 500.000

**Why it matters.** Recorded only; payroll and reports do not read it at present.

**Rules.** Optional. Number.
