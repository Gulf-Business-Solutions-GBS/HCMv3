---
helpId: pa.employee-extd-work-location.edit
lang: en
title: Employee Extended Work Locations — Create / Edit
entity: HCMv3.PersonnelAdministration.EmployeeExtdWorkLocation
surfaces:
  - angular/src/app/admin/personnel-administration/employee-detail/extd-work-locations/create-or-edit-employee-extd-work-location-modal.component.html
audience: [admin]
permissions: [Pages.PersonnelAdministration.EmployeeExtdWorkLocations.Create]
---

## Overview

An additional work location the employee may work at for a period, besides the one on their org assignment. While it is in force, the employee can also clock in and out there with Geo Punch, when their time policy has Allow Punch In (or Out) From External Work Location turned on.

A new record starts and ends today until you change the dates. The same location cannot be recorded twice for overlapping dates, nor for dates on which it is already the employee's work location in their org assignment.

## Employee {#EmployeeExtdWorkLocation.EmployeeId}
<!-- alias: loc:Employee, dom:EmployeeExtdWorkLocation_EmployeeId, dom:EmployeeExtdWorkLocation_EmployeeName -->

**What it is.** The employee who may also work at the location. Chosen from the list of employees when the record is opened from the Extended Worklocation screen; fixed when it is opened from the employee's own record.

**Example.** 1025 - Ahmad Ali

**Rules.** Required. Chosen from the employee list.

## WorkLocation {#EmployeeExtdWorkLocation.WorkLocationId}
<!-- alias: loc:WorkLocation, dom:EmployeeExtdWorkLocation_WorkLocationId -->

**What it is.** The additional work location.

**Example.** Warehouse — Shuwaikh

**Rules.** Required. Chosen from Work Location master data.

:::admin
Maintained under Organization Management → Work Locations.
:::
