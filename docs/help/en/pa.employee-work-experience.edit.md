---
helpId: pa.employee-work-experience.edit
lang: en
title: Employee Work Experiences — Create / Edit
entity: HCMv3.PersonnelAdministration.EmployeeWorkExperience
surfaces:
  - angular/src/app/admin/personnel-administration/employee-detail/work-experience/create-or-edit-employee-work-experience-modal.component.html
audience: [admin]
permissions: [Pages.PersonnelAdministration.EmployeeWorkExperiences.Create]
---

## Overview

A previous job the employee held before joining. Periods for the same employee cannot overlap.

Total Experience is worked out from the two dates, in complete years and months, and cannot be typed: 10/03/2015 to 09/05/2018 shows 3 years, 1 months. A new record starts with the end date 31/12/9999 and the count then runs to that date, so enter the real end date to see the real length.

The record is kept for reference: payroll and end-of-service do not read it.

## Employee {#EmployeeWorkExperience.EmployeeId}
<!-- alias: loc:Employee, dom:EmployeeWorkExperience_EmployeeId, dom:EmployeeWorkExperience_EmployeeName -->

**What it is.** The employee who held the job. Chosen from the list of employees when the record is opened from the Work Experience screen; fixed when it is opened from the employee's own record.

**Example.** 1025 - Ahmad Ali

**Rules.** Required. Chosen from the employee list.

## TotalExperience {#EmployeeWorkExperience.TotalExperience}
<!-- alias: loc:TotalExperience, dom:EmployeeWorkExperience_TotalExperience -->

**What it is.** The whole years and months between the start and end dates. Worked out by the system.

**Example.** 3 years 4 months

## Company {#EmployeeWorkExperience.Company}
<!-- alias: loc:Company, dom:EmployeeWorkExperience_Company -->

**What it is.** The previous employer.

**Example.** Gulf Trading Co.

**Rules.** Required. Maximum 256 characters.

## Position {#EmployeeWorkExperience.Position}
<!-- alias: loc:Position, dom:EmployeeWorkExperience_Position -->

**What it is.** The job title held there, as free text.

**Example.** Accountant

**Rules.** Optional. Maximum 256 characters.

## Location {#EmployeeWorkExperience.Location}
<!-- alias: loc:Location, dom:EmployeeWorkExperience_Location -->

**What it is.** Where the job was.

**Example.** Kuwait City

**Rules.** Optional. Maximum 256 characters.

## ReasonForLeaving {#EmployeeWorkExperience.ReasonForLeaving}
<!-- alias: loc:ReasonForLeaving, dom:EmployeeWorkExperience_ReasonForLeaving -->

**What it is.** Why the employee left.

**Example.** Career progression

**Rules.** Optional. Maximum 1000 characters.
