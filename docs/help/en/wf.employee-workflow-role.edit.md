---
helpId: wf.employee-workflow-role.edit
lang: en
title: Employee Workflow Roles — Create / Edit
entity: HCMv3.Workflow.EmployeeWorkflowRole
surfaces:
  - angular/src/app/admin/personnel-administration/employee-detail/workflow-roles/create-or-edit-employee-workflow-role-modal.component.html
audience: [admin]
permissions: []
---

## Overview

Gives an employee an approval role for a period. Approval steps assigned to that role go to its current holders.

## WorkflowRole {#EmployeeWorkflowRole.WorkflowRoleId}
<!-- alias: loc:WorkflowRole, dom:EmployeeWorkflowRole_WorkflowRoleId -->

**What it is.** The approval role this employee holds. Approval steps assigned to the role go to its holders, and so do escalations and clearance checklist items.

**Example.** HR Officer

**Why it matters.** An employee counts as a holder only when the day the step is assigned falls between the start and end dates, both included.

**Rules.** Required. Chosen from Workflow Role master data.
