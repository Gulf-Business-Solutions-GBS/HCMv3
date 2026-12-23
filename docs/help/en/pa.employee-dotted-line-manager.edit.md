---
helpId: pa.employee-dotted-line-manager.edit
lang: en
title: Employee Dotted Line Managers — Create / Edit
entity: HCMv3.PersonnelAdministration.EmployeeDottedLineManager
surfaces:
  - angular/src/app/admin/personnel-administration/employee-detail/dotted-line-managers/create-or-edit-employee-dotted-line-manager-modal.component.html
audience: [admin]
permissions: [Pages.PersonnelAdministration.EmployeeDottedLineManagers.Create]
---

## Overview

A secondary, dotted-line manager for a period -- for example a project lead the employee also answers to.

It is recorded for reference only: dotted-line managers do not see the employee in self-service, do not approve their requests and do not receive their notifications.

## Employee {#EmployeeDottedLineManager.EmployeeId}
<!-- alias: loc:Employee, dom:EmployeeDottedLineManager_EmployeeId, dom:EmployeeDottedLineManager_EmployeeName -->

**What it is.** The employee who has the dotted-line manager. Chosen from the list of employees when the record is opened from the Dotted Line Manager screen; fixed when it is opened from the employee's own record.

**Example.** 1025 - Ahmad Ali

**Rules.** Required. Chosen from the employee list.

## Manager {#EmployeeDottedLineManager.ManagerId}
<!-- alias: loc:Manager, dom:EmployeeDottedLineManager_ManagerId -->

**What it is.** The dotted-line manager for this period.

**Example.** Khaled Al-Rashidi (1044)

**Rules.** Required. Chosen from the employee list.
