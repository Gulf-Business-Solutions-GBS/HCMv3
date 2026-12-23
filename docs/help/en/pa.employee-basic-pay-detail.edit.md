---
helpId: pa.employee-basic-pay-detail.edit
lang: en
title: Employee Basic Pay Details — Create / Edit
entity: HCMv3.PersonnelAdministration.EmployeeBasicPayDetail
surfaces:
  - angular/src/app/admin/personnel-administration/employee-basic-pay-details/create-or-edit-employee-basic-pay-detail-modal.component.html
audience: [admin]
permissions: [Pages.PersonnelAdministration.EmployeeBasicPayDetails.Create]
---

## Overview

One wagetype and amount within a basic pay record -- for example basic salary, housing allowance or transport allowance. Payroll calculates each wagetype from the detail line of the basic pay in force on the pay date.

A basic pay record can hold each wagetype only once.

## EmployeeBasicPayId {#EmployeeBasicPayDetail.EmployeeBasicPayId}
<!-- alias: loc:EmployeeBasicPayId, dom:EmployeeBasicPayDetail_EmployeeBasicPayId -->

**What it is.** The basic pay record this line belongs to.

**Rules.** Required. Chosen from a list.

## WageTypeId {#EmployeeBasicPayDetail.WageTypeId}
<!-- alias: loc:WageType, dom:EmployeeBasicPayDetail_WageTypeId -->

**What it is.** The pay element this line pays.

**Example.** Basic Salary

**Why it matters.** Each wagetype can appear once per basic pay record.

**Rules.** Required. Chosen from Wage Type master data.

:::admin
Maintained under Payroll Management → Wagetypes.
:::

## Amount {#EmployeeBasicPayDetail.Amount}
<!-- alias: loc:Amount, dom:EmployeeBasicPayDetail_Amount -->

**What it is.** The rate for this wagetype, per the basic pay's pay interval.

**Example.** 850.000

**Why it matters.** Payroll uses it as the monthly, daily or hourly rate for this wagetype, and it is carried into the cost and journal postings.

**Rules.** Optional. Number.

## CurrencyId {#EmployeeBasicPayDetail.CurrencyId}
<!-- alias: loc:CurrencyId, dom:EmployeeBasicPayDetail_CurrencyId, loc:Currency -->

**What it is.** The currency of the amount.

**Example.** KWD

**Why it matters.** The journal voucher export reads it to post the employee's pay in this currency.

**Rules.** Required. Chosen from Currency master data.
