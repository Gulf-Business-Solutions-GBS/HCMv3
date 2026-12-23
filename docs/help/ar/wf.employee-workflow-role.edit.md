---
helpId: wf.employee-workflow-role.edit
lang: ar
title: أدوار سير العمل للموظف — إنشاء / تحرير
entity: HCMv3.Workflow.EmployeeWorkflowRole
surfaces:
  - angular/src/app/admin/personnel-administration/employee-detail/workflow-roles/create-or-edit-employee-workflow-role-modal.component.html
audience: [admin]
permissions: []
---

## Overview

يمنح الموظف دور اعتماد لفترة محددة. وتصل خطوات الاعتماد المسندة إلى هذا الدور إلى شاغليه الحاليين.

## WorkflowRole {#EmployeeWorkflowRole.WorkflowRoleId}
<!-- alias: loc:WorkflowRole, dom:EmployeeWorkflowRole_WorkflowRoleId -->

**ما هو.** دور الاعتماد الذي يشغله الموظف. خطوات الاعتماد المسندة إلى الدور تصل إلى شاغليه، وكذلك التصعيد وبنود إخلاء الطرف.

**مثال.** مسؤول الموارد البشرية

**لماذا يهم.** يُعتبر الموظف شاغلاً للدور فقط إذا وقع يوم إسناد الخطوة بين تاريخي البداية والنهاية، بما في ذلك هذان اليومان.

**القواعد.** إلزامي. يُختار من قائمة أدوار سير العمل.
