---
helpId: wf.workflow-request.remark
lang: ar
title: Workflow Request — Action
surfaces:
  - angular/src/app/admin/workflow/workflow-requests/workflow-request-remark-modal.component.html
audience: [admin]
permissions: []
---

## Overview

يؤكد إجراءً على الطلب، مثل الاعتماد أو الرفض أو الإعادة أو إعادة الإسناد.

## DelegateTo {#wf.workflow-request.remark.delegate-to}
<!-- alias: dom:WorkflowRequestAction_NewApproverEmployeeId -->

**ما هو.** الموظف الذي يتولى اعتمادك المعلق على هذا الطلب. يظهر ويكون إلزامياً فقط عند إعادة الإسناد.

**لماذا يهم.** لا يمكنك اختيار نفسك أو شخص يقوم أصلاً باعتماد هذه الخطوة.

## Remark {#wf.workflow-request.remark.remark}
<!-- alias: dom:WorkflowRequestAction_Remark -->

**ما هو.** ملاحظة توضح سبب إجرائك. تُحفظ في سجل الطلب وتُرسل مع الإشعارات.

**لماذا يهم.** بعض خطوات الاعتماد تتطلب تعليقاً، ولا يُقبل الاعتماد فيها بدونه.
