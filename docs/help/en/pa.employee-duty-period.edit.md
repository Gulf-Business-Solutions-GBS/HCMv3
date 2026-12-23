---
helpId: pa.employee-duty-period.edit
lang: en
title: Employee Duty Periods — Create / Edit
entity: HCMv3.TimeManagement.EmployeeDutyPeriod
surfaces:
  - angular/src/app/admin/personnel-administration/employee-detail/duty-periods/create-or-edit-employee-duty-period-modal.component.html
audience: [admin]
permissions: [Pages.TimeManagement.EmployeeDutyPeriods.Create]
---

## Overview

The duty pattern the employee works from a given date. Saving a new one closes the previous one on the day before the new start date.

For each day, the employee's duty comes from a substitute duty for that exact date if there is one, otherwise from the duty period in force. It decides working days for leave, the time engine's expected shift, and payroll day counts.

## DutyPeriod {#EmployeeDutyPeriod.DutyPeriodId}
<!-- alias: loc:DutyPeriod, dom:EmployeeDutyPeriod_DutyPeriodId -->

**What it is.** The duty period -- the weekly pattern of duties -- assigned from this date.

**Example.** Sunday–Thursday 8:00–16:00

**Why it matters.** The duty for each day is taken from this period's pattern for that day of the week.

**Rules.** Required. Chosen from Duty Period master data.

:::admin
Rotating patterns need a rotation start point, which this form does not set; an assignment saved here always uses the day-of-week pattern. Duty periods are maintained under Time Management → Duty Periods.
:::

## StartPoint {#EmployeeDutyPeriod.StartPoint}
<!-- alias: loc:StartPoint, dom:EmployeeDutyPeriod_StartPoint -->

**What it is.** The day of the shift rotation on which the employee begins, counted from the effective date. Day 1 is the first day of week 1. Shown only when roster duty is on in Time Settings.

**Example.** 8 = first day of week 2

**Why it matters.** Zero means no rotation: the employee follows the ordinary weekly duties. Give each crew a different start point so they rotate one after another.

**Rules.** Required. Whole number.
