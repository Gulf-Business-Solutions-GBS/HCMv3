---
helpId: pay.employee-wage-account.copy
lang: en
title: Copy Employee Wage Accounts
surfaces:
  - angular/src/app/admin/payroll-management/employee-wage-accounts/copy-employee-wage-accounts-modal.component.html
audience: [admin]
permissions: []
---

## Overview

Copies employees' wage accounts, either from one employee to another or from one wagetype to another.

## CopyType {#pay.employee-wage-account.copy.type}
<!-- alias: dom:EmployeeWageAccountCopy_CopyType -->

**What it is.** What to copy. By employee: one employee's accounts are given to another. By wagetype: every employee's accounts for one wagetype are given to a second wagetype.

**Why it matters.** Only open rows are copied, meaning those with no end date. Nothing is deleted; where a new row starts later, the earlier one is ended the day before.

## FromEmployee {#pay.employee-wage-account.copy.from-employee}
<!-- alias: dom:EmployeeWageAccountCopy_FromEmployeeId -->

**What it is.** The employee whose wage accounts are copied.

## ToEmployee {#pay.employee-wage-account.copy.to-employee}
<!-- alias: dom:EmployeeWageAccountCopy_ToEmployeeId -->

**What it is.** The employee who receives the copied wage accounts. Accounts this employee already has open with the same wagetype, account and cost elements are skipped.

## ToEffectiveDate {#pay.employee-wage-account.copy.effective-date}
<!-- alias: dom:EmployeeWageAccountCopy_ToEffectiveDate -->

**What it is.** The date the copied accounts start for the receiving employee.

**Example.** 01/01/2027

**Why it matters.** Used when copying by employee. Copying by wagetype keeps each row's own start date.

## FromWageType {#pay.employee-wage-account.copy.from-wage-type}
<!-- alias: dom:EmployeeWageAccountCopy_FromWageTypeId -->

**What it is.** The wagetype whose accounts are copied, for every employee who has them. Only wagetypes already in use are listed.

**Example.** Basic Pay

## ToWageType {#pay.employee-wage-account.copy.to-wage-type}
<!-- alias: dom:EmployeeWageAccountCopy_ToWageTypeId -->

**What it is.** The wagetype that receives the copied accounts. Only wagetypes included in finance posting are listed.

**Example.** Housing Allowance

**Why it matters.** If it has an arrear wagetype, that receives the same accounts.
