---
helpId: pay.employee-sub-group.copy
lang: en
title: Copy Grade
surfaces:
  - angular/src/app/admin/payroll-management/employee-sub-groups/copy-employee-sub-group-modal.component.html
audience: [admin]
permissions: []
---

## Overview

Creates a new grade from an existing one. You choose which of its entitlements to bring across.

## EmployeeGroup {#pay.employee-sub-group.copy.group}
<!-- alias: dom:CopyGrade_EmployeeGroupId -->

**What it is.** Narrows the Copy From Grade list to one salary profile.

**Why it matters.** It does not decide where the new grade goes: that is the salary profile you opened this window from.

## CopyFromGrade {#pay.employee-sub-group.copy.source}
<!-- alias: dom:CopyGrade_SourceEmployeeSubGroupId -->

**What it is.** The grade to copy. Its ticket class, overtime, air ticket, and health limits are always copied; the rest depends on the tabs ticked below.

## NameEn {#pay.employee-sub-group.copy.name-en}
<!-- alias: dom:CopyGrade_NameEn -->

**What it is.** The English name of the new grade. It must not already be in use.

## NameAr {#pay.employee-sub-group.copy.name-ar}
<!-- alias: dom:CopyGrade_NameAr -->

**What it is.** The Arabic name of the new grade. If left empty, it takes the English name.

## CopyTheseTabs {#pay.employee-sub-group.copy.tabs}
<!-- alias: dom:CopyGrade_copyLeave, dom:CopyGrade_copyIndemnity, dom:CopyGrade_copyAirTicket, dom:CopyGrade_copyPayment, dom:CopyGrade_copyFund, dom:CopyGrade_copyBenefit, dom:CopyGrade_copyHealthReimburse, dom:CopyGrade_copyAssetAllowance, dom:CopyGrade_copyCommission, dom:CopyGrade_copyLeaveTypes, dom:CopyGrade_copyBonus, dom:CopyGrade_copyWageType -->

**What it is.** Which of the grade's tabs to copy, such as Leave, Indemnity or Ticket. All are ticked to begin with.

**Why it matters.** A tab left unticked is empty on the new grade, so employees given that grade have no such entitlement until you add it.
