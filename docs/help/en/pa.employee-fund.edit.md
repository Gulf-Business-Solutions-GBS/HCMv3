---
helpId: pa.employee-fund.edit
lang: en
title: Employee Funds — Create / Edit
entity: HCMv3.PersonnelAdministration.EmployeeFund
surfaces:
  - angular/src/app/admin/personnel-administration/employee-detail/funds/create-or-edit-employee-fund-modal.component.html
audience: [admin]
permissions: [Pages.PersonnelAdministration.EmployeeFunds.Create]
---

## Overview

The employee's fund account -- for example a savings or provident fund -- over a period.

Payroll deducts the fund contribution according to the fund bands on the employee's grade, and creates this record itself if the employee has none. The account's totals are kept up to date from its fund details.

## Amount {#EmployeeFund.Amount}
<!-- alias: loc:Amount, dom:EmployeeFund_Amount -->

**What it is.** Everything put into this fund: the opening balance and all deductions. Added up from the fund's detail lines.

**Example.** 900.000

**Rules.** Optional. Number.

## PaidAmount {#EmployeeFund.PaidAmount}
<!-- alias: loc:PaidAmount, dom:EmployeeFund_PaidAmount -->

**What it is.** Everything paid out of this fund to the employee. Added up from the fund's detail lines.

**Example.** 300.000

**Rules.** Optional. Number.

## BalanceAmount {#EmployeeFund.BalanceAmount}
<!-- alias: loc:BalanceAmount, dom:EmployeeFund_BalanceAmount -->

**What it is.** What is left in the fund: Amount less Paid Amount.

**Example.** 600.000

**Why it matters.** It refreshes when a detail line changes and when payroll runs.

**Rules.** Optional. Number.
