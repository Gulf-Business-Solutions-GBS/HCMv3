---
helpId: pa.overtime-batch.edit
lang: en
title: Overtime Batches — Create / Edit
entity: HCMv3.PersonnelAdministration.OvertimeBatch
surfaces:
  - angular/src/app/admin/personnel-administration/overtime-batches/create-or-edit-overtime-batch-modal.component.html
audience: [admin]
permissions: [Pages.PersonnelAdministration.OvertimeBatches.Create]
---

## Overview

Overtime for a whole department over a date range, put forward as one request for approval instead of one overtime record at a time.

Choose the department and the dates, tick **Overtime days only** to see just the days the time register calculated overtime on, and press **Get Data**. The grid then lists, from the time register, one line per day for every active employee assigned to the department or to any unit below it: shift start and end, sign in and out, planned hours, overtime hours, late in and early out. On each line you decide the **Approved hours**, the **Overtime Type** and a comment. Approved hours start at 0, and only lines with approved hours above 0 or a comment are kept; **Submit** stays disabled until there is at least one.

A day that is already on another batch still standing (not sent, waiting for approval, approved or recorded) is left out of the grid. A day that already has an overtime record is shown highlighted and cannot be filled in. Submitting refuses the same employee and day twice, a day outside the dates, a day already on another live batch, a day already recorded, and an employee who is not in the department.

The batch is routed by the person who submits it, so with approval switched on your user must be linked to an employee. Nothing is written to the employees' overtime until the batch is approved; then one overtime record is written per line, once, dated the line's day, with the line's overtime hours and approved hours. Every record is written under the overtime type with code 4, whatever type the line shows, as in the old system — so the code-4 type's rates apply. Without a code-4 overtime type the approval is refused. A day recorded by someone else while the batch was waiting also refuses the approval, and nothing from the batch is written.

When overtime batches are not set up for approval, submitting records the overtime at once and the list shows the batch as **Recorded**. A batch can be edited or deleted only while it is with nobody — sent back, or never routed and not yet recorded; a sent-back batch is sent again with **Submit** in its Actions menu.

:::admin
Overtime batches are the "Overtime Batch" type under Workflow Transaction Types; whether they go to approval is set there. Create the overtime type with code 4 under Overtime Types before the first approval.
:::

## Department {#OvertimeBatch.OrganizationUnitId}
<!-- alias: loc:Department, dom:OvertimeBatch_OrganizationUnitId -->

**What it is.** The organization unit whose people are loaded. Units below it are included.

**Example.** Operations — which also brings in Operations / Warehouse and Operations / Fleet.

**Why it matters.** Only active employees with an org assignment to this unit or one below it can be on the batch. The list shows every unit in tree order.

**Rules.** Required. Chosen from Organization Unit master data.

## StartDate {#OvertimeBatch.StartDate}
<!-- alias: loc:StartDate, dom:OvertimeBatch_StartDate -->

**What it is.** The first day of the period to load.

**Example.** 1 Oct 2026

**Why it matters.** Every line must fall between the start and end dates. Changing the dates after **Get Data** does not reload the grid; press it again. What you already entered on a day that is still in the new range is kept.

**Rules.** Required. Date value.

## EndDate {#OvertimeBatch.EndDate}
<!-- alias: loc:EndDate, dom:OvertimeBatch_EndDate -->

**What it is.** The last day of the period to load.

**Example.** 15 Oct 2026

**Why it matters.** It cannot be before the start date.

**Rules.** Required. Date value.

## OnlyOvertimeDays {#OvertimeBatch.OnlyOvertimeDays}
<!-- alias: loc:OnlyOvertimeDays, dom:OvertimeBatch_OnlyOvertimeDays -->

**What it is.** Ticked, Get Data loads only the days that have overtime. Unticked, it loads every day in the date range. The choice is not saved.

## RequestComments {#OvertimeBatch.Comments}
<!-- alias: loc:RequestComments, dom:OvertimeBatch_Comments -->

**What it is.** A note for the approvers about the whole batch. Each line has its own comment as well.

**Example.** Stock count weekend, overtime agreed with the warehouse manager.

**Rules.** Optional. Maximum 4000 characters.

## Employee {#OvertimeBatchDetail.EmployeeId}
<!-- alias: loc:Employee -->

**What it is.** The employee the day belongs to. Active employees of the chosen department and the units below it are loaded.

## Date {#OvertimeBatchDetail.Date}
<!-- alias: loc:Date -->

**What it is.** The working day. Days already in another batch are left out, and days that already have overtime are locked.

## ShiftStart {#OvertimeBatchDetail.ShiftStart}
<!-- alias: loc:ShiftStart -->

**What it is.** When the employee's shift was due to start, from the time register.

**Example.** 08:00

## ShiftEnd {#OvertimeBatchDetail.ShiftEnd}
<!-- alias: loc:ShiftEnd -->

**What it is.** When the employee's shift was due to end, from the time register.

**Example.** 16:00

## SignIn {#OvertimeBatchDetail.SignIn}
<!-- alias: loc:SignIn -->

**What it is.** When the employee actually signed in. Blank if there was no punch.

**Example.** 07:55

## SignOut {#OvertimeBatchDetail.SignOut}
<!-- alias: loc:SignOut -->

**What it is.** When the employee actually signed out. Blank if there was no punch.

**Example.** 18:30

## PlannedHours {#OvertimeBatchDetail.PlannedHours}
<!-- alias: loc:PlannedHours -->

**What it is.** The hours the employee was due to work that day.

**Example.** 8

## OvertimeHours {#OvertimeBatchDetail.TotalHours}
<!-- alias: loc:OvertimeHours -->

**What it is.** The overtime hours calculated for the day from the time register.

**Example.** 2.5

**Why it matters.** Payroll pays from the approved hours, not from this figure.

## LateIn {#OvertimeBatchDetail.LateIn}
<!-- alias: loc:LateIn -->

**What it is.** How late the employee arrived, in minutes.

**Example.** 10

## EarlyOut {#OvertimeBatchDetail.EarlyOut}
<!-- alias: loc:EarlyOut -->

**What it is.** How early the employee left, in minutes.

**Example.** 0

## OvertimeType {#OvertimeBatchDetail.OvertimeTypeId}
<!-- alias: loc:OvertimeType -->

**What it is.** The kind of overtime for the day. It starts from the time register.

**Why it matters.** Kept on this line only. When the batch is approved, every line is recorded under the overtime type with code 4, whatever is chosen here, and approval fails if that type does not exist.

## ApprovedHours {#OvertimeBatchDetail.ApprovedHours}
<!-- alias: loc:ApprovedHours -->

**What it is.** The overtime hours you agree to pay for the day, in quarter hours up to 24.

**Example.** 2.25

**Why it matters.** This is what payroll pays. Lines with no approved hours and no comment are not saved.
