---
helpId: pa.employee-absence.edit
lang: en
title: Employee Absences — Create / Edit
entity: HCMv3.PersonnelAdministration.EmployeeAbsence
surfaces:
  - angular/src/app/admin/personnel-administration/employee-detail/absences/create-or-edit-employee-absence-modal.component.html
audience: [admin]
permissions: [Pages.PersonnelAdministration.EmployeeAbsences.Create]
---

## Overview

A period of leave or absence for the employee. Absences for the same employee cannot overlap.

Payroll pays leave according to the payment type and payment date, and the time engine marks the days as leave.

Saving an absence on this form charges its leave days to the Used figure of the employee's leave quota, the same as leave approved through self-service; changing or deleting it moves the days accordingly.

While the form is filled in, a **Leave Calculation** panel shows figures the server works out as the dates, type and times change; none of them is typed or stored by the panel:

- **Calendar Days** -- every day from start date to end date.
- **Total Leave Days** -- the days charged to the quota, after the leave type's excluded days (for example weekends and public holidays). This is the figure saved on the record.
- **Absence Hours** -- the hours between start time and end time, for leave taken in hours.
- **Current Balance** -- the balance of this leave type: for a type with quota accrual, the quota covering the whole leave; otherwise the days allowed for the period less every leave of the type in it, this one included.
- With a return date entered: **Paid Calendar Days** and **Deduct From Quota** for the paid part of a late return, and **Unpaid Calendar Days** and **Unpaid Days** for the unpaid part. Deduct From Quota always uses the annual leave type's (code 1) excluded days, and Unpaid Days the unpaid leave type's (code 2), whatever this leave's type.
- For sick leave, how the leave will be paid across the sick-leave deduction slabs.

**Late return.** When a return date is entered, four more fields appear: **Paid Leave Start Date** / **Paid Leave End Date** and **Unpaid Leave Start Date** / **Unpaid Leave End Date**. They split the days between the leave's last day and the return date into further paid leave of the same type and unpaid leave (the leave type with code 2). They are used only when a return date is first entered and is later than the leave's end. The paid part must start the day after the leave ends, the unpaid part must end the day before the return date, the two must not overlap, and together they must cover exactly the days missed, or the save is refused.

## AbsenceTypeId {#EmployeeAbsence.AbsenceTypeId}
<!-- alias: loc:LeaveType, dom:EmployeeAbsence_AbsenceTypeId -->

**What it is.** The kind of leave.

**Example.** Annual Leave

**Why it matters.** Decides how the days are paid and which quota they belong to.

**Rules.** Required. Chosen from Leave Type master data.

:::admin
Maintained under Payroll Management → Leave Types.
:::

## CalendarDays {#EmployeeAbsence.CalendarDays}
<!-- alias: loc:CalendarDays, dom:EmployeeAbsence_CalendarDays -->

**What it is.** Every day from the start date to the end date, both included, whatever kind of day it is. Worked out by the system.

**Example.** 01/03 to 10/03 = 10

**Why it matters.** This is not the figure taken from the balance; that is Total Leave Days.

**Rules.** Optional. Number.

## LeavePaymentType {#EmployeeAbsence.LeavePaymentType}
<!-- alias: loc:LeavePaymentType, dom:EmployeeAbsence_LeavePaymentType -->

**What it is.** When the leave is paid.

**Example.** Pay In Advance

**Why it matters.** Pay In Advance is paid in an off-cycle payroll on the payment date. Pay Full With Payroll pays leave that runs into later months in the payroll whose pay date matches the payment date.

**Rules.** Required. One of: None, PayWithPayroll, PayInAdvance, PayFullWithPayroll.

## TotalLeaveDays {#EmployeeAbsence.TotalLeaveDays}
<!-- alias: loc:TotalLeaveDays, dom:EmployeeAbsence_TotalLeaveDays -->

**What it is.** The days this leave really uses: calendar days without the weekly offs, public holidays and rest days that the leave type does not count. Hourly leave shows as part of a day.

**Example.** 8

**Why it matters.** This figure is checked against the balance and deducted from it. When the leave needs approval, it is deducted on approval.

**Rules.** Optional. Number.

## PaymentDate {#EmployeeAbsence.PaymentDate}
<!-- alias: loc:PaymentDate, dom:EmployeeAbsence_PaymentDate -->

**What it is.** The date the leave pay is due.

**Example.** 25 Jun 2026

**Why it matters.** Payroll matches it against the pay date of the run that should pay this leave. Advance-payment reminders can also be timed from it.

**Rules.** Optional. Date value.

## IsTravelling {#EmployeeAbsence.IsTravelling}
<!-- alias: loc:IsTravelling, dom:EmployeeAbsence_IsTravelling -->

**What it is.** Whether the employee is travelling during the leave.

**Why it matters.** Available to business rules.

**Rules.** Yes or no.

## CurrentBalance {#EmployeeAbsence.CurrentBalance}
<!-- alias: loc:CurrentBalance, dom:EmployeeAbsence_CurrentBalance -->

**What it is.** The balance the employee has now for this leave type. Worked out by the system.

**Example.** 12.35

**Why it matters.** For leave that builds up over time, the days being entered are not yet taken off this figure. Compare it with Total Leave Days.

## SettleFractionalBalance {#EmployeeAbsence.SettleFractionalBalance}
<!-- alias: loc:SettleFractionalBalance, dom:EmployeeAbsence_SettleFractionalBalance -->

**What it is.** Writes off the part-day left in the leave balance when this leave is saved. Shown only when Time Settings allow it.

**Example.** A balance of 12.35 loses 0.35

**Why it matters.** It works only when the leave takes effect on saving, not when it is sent for approval. The part-day is recorded as a leave adjustment dated the last day of the leave.

## HalfdayType {#EmployeeAbsence.HalfdayType}
<!-- alias: loc:HalfdayType, dom:EmployeeAbsence_HalfdayType -->

**What it is.** Whether the leave is a half day, and which half.

**Example.** Start Of Duty

**Why it matters.** Shown on the monthly attendance with tolerance reports.

**Rules.** Required. One of: None, Start Of Duty, End Of Duty.

## StartTime {#EmployeeAbsence.StartTime}
<!-- alias: loc:StartTime, dom:EmployeeAbsence_StartTime -->

**What it is.** The time the leave starts, for leave taken in hours.

**Example.** 08:00

**Rules.** Optional. Date value.

:::admin
The time and payroll engines treat an absence as hourly only when its absence hours are set, which this form does not do. An absence saved here counts as full days even if times are entered.
:::

## EndTime {#EmployeeAbsence.EndTime}
<!-- alias: loc:EndTime, dom:EmployeeAbsence_EndTime -->

**What it is.** The time the leave ends, for leave taken in hours.

**Example.** 12:00

**Rules.** Optional. Date value.

## AbsenceHours {#EmployeeAbsence.AbsenceHours}
<!-- alias: loc:AbsenceHours, dom:EmployeeAbsence_AbsenceHours -->

**What it is.** The hours between the start and end times, for leave taken by the hour or half day. Zero means full days.

**Example.** 2.5

**Why it matters.** The times can be entered only if the leave type allows part-day leave. For half-day leave they come from the employee's duty.

**Rules.** Optional. Number.

## LeaveType {#EmployeeAbsence.ExtAbsenceTypeName}
<!-- alias: loc:LeaveType, dom:EmployeeAbsence_ExtAbsenceTypeName -->

**What it is.** The unpaid leave type used for the days that go beyond the balance. The system chooses it.

**Why it matters.** When a leave is longer than the days available, saving offers to split it. The extra days are then saved as a separate unpaid leave record.

## ExtStartDate {#EmployeeAbsence.ExtStartDate}
<!-- alias: loc:StartDate, dom:EmployeeAbsence_ExtStartDate -->

**What it is.** The first day of the extension.

**Example.** 11 Jul 2026

**Rules.** Optional. Date value.

## ExtEndDate {#EmployeeAbsence.ExtEndDate}
<!-- alias: loc:EndDate, dom:EmployeeAbsence_ExtEndDate -->

**What it is.** The last day of the extension.

**Example.** 15 Jul 2026

**Rules.** Optional. Date value.

## TotalLeaveDays {#EmployeeAbsence.ExtTotalLeaveDays}
<!-- alias: loc:TotalLeaveDays, dom:EmployeeAbsence_ExtTotalLeaveDays -->

**What it is.** The unpaid days beyond the balance, without the off days and holidays that the main leave type does not count. This is the length saved on the unpaid leave record.

**Example.** 4

**Rules.** Optional. Number.

## CalendarDays {#EmployeeAbsence.ExtCalendarDays}
<!-- alias: loc:CalendarDays, dom:EmployeeAbsence_ExtCalendarDays -->

**What it is.** Every day of the extra unpaid period, first and last included.

**Example.** 5

## ReturnDate {#EmployeeAbsence.ReturnDate}
<!-- alias: loc:ReturnDate, dom:EmployeeAbsence_ReturnDate -->

**What it is.** The date the employee actually came back from leave.

**Example.** 16 Jul 2026

**Why it matters.** Entering it records the return. If it is earlier than planned, the leave is cut to end the day before and the unused days go back to the quota; if later, the days missed are booked as further paid and/or unpaid leave from the late-return fields that appear. Re-saving with the same date does nothing again.

**Rules.** Optional. Date value.

## IsReturned {#EmployeeAbsence.IsReturned}
<!-- alias: loc:IsReturned, dom:EmployeeAbsence_IsReturned -->

**What it is.** Whether the employee has returned from this leave.

**Rules.** Yes or no.

:::admin
For leave types that require a return date, an absence that has ended with neither a return date nor this box ticked is treated as not returned from leave: return reminders are sent, and payroll handles the employee as not returned when that payroll setting is on.
:::

## DaysDifference {#EmployeeAbsence.DaysDifference}
<!-- alias: loc:DaysDifference, dom:EmployeeAbsence_DaysDifference -->

**What it is.** How many days late or early the employee came back, measured from the end of the leave. Above zero is late, below zero is early. Shown once the return date is entered.

**Example.** 3

**Why it matters.** Late days must be booked as paid or unpaid below. An early return shortens the leave and gives the unused days back.

## PaidLeaveStartDate {#EmployeeAbsence.PaidStartDate}
<!-- alias: loc:PaidLeaveStartDate, dom:EmployeeAbsence_PaidStartDate -->

**What it is.** For a late return: the first late day to be booked as paid leave. It must be the day after the leave ended.

**Why it matters.** The paid range is saved as a new leave of the same type and is taken from the balance.

## PaidLeaveEndDate {#EmployeeAbsence.PaidEndDate}
<!-- alias: loc:PaidLeaveEndDate, dom:EmployeeAbsence_PaidEndDate -->

**What it is.** For a late return: the last late day to be booked as paid leave.

**Why it matters.** The paid and unpaid ranges together must cover every late day, without overlapping, up to the day before the return.

## CalendarDays {#EmployeeAbsence.PaidCalendarDays}
<!-- alias: loc:CalendarDays, dom:EmployeeAbsence_PaidCalendarDays -->

**What it is.** Every day of the paid late period, first and last included.

**Example.** 2

## DeductFromQuota {#EmployeeAbsence.DeductFromQuota}
<!-- alias: loc:DeductFromQuota, dom:EmployeeAbsence_DeductFromQuota -->

**What it is.** The days the paid late period takes from the leave balance, without the off days and holidays that annual leave does not count.

**Example.** 2

**Why it matters.** Shown once the return date is entered.

## UnpaidLeaveStartDate {#EmployeeAbsence.UnpaidStartDate}
<!-- alias: loc:UnpaidLeaveStartDate, dom:EmployeeAbsence_UnpaidStartDate -->

**What it is.** For a late return: the first late day to be booked as unpaid leave.

**Why it matters.** The unpaid range is saved as a separate unpaid leave record.

## UnpaidLeaveEndDate {#EmployeeAbsence.UnpaidEndDate}
<!-- alias: loc:UnpaidLeaveEndDate, dom:EmployeeAbsence_UnpaidEndDate -->

**What it is.** For a late return: the last late day to be booked as unpaid leave. When it is the later range, it ends the day before the return.

## CalendarDays {#EmployeeAbsence.UnpaidCalendarDays}
<!-- alias: loc:CalendarDays, dom:EmployeeAbsence_UnpaidCalendarDays -->

**What it is.** Every day of the unpaid late period, first and last included.

**Example.** 1

## UnpaidDays {#EmployeeAbsence.UnpaidDays}
<!-- alias: loc:UnpaidDays, dom:EmployeeAbsence_UnpaidDays -->

**What it is.** The unpaid late days, without the off days and holidays that unpaid leave does not count.

**Example.** 1

**Why it matters.** Shown once the return date is entered.
