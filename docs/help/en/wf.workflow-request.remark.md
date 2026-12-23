---
helpId: wf.workflow-request.remark
lang: en
title: Workflow Request — Action
surfaces:
  - angular/src/app/admin/workflow/workflow-requests/workflow-request-remark-modal.component.html
audience: [admin]
permissions: []
---

## Overview

Confirms an action on a request, such as approving, rejecting, sending back or reassigning it.

## DelegateTo {#wf.workflow-request.remark.delegate-to}
<!-- alias: dom:WorkflowRequestAction_NewApproverEmployeeId -->

**What it is.** The employee who takes over your pending approval on this request. Shown and required only when reassigning.

**Why it matters.** You cannot choose yourself or someone who is already approving this step.

## Remark {#wf.workflow-request.remark.remark}
<!-- alias: dom:WorkflowRequestAction_Remark -->

**What it is.** A note explaining your action. It is kept in the request's history and included in the notifications.

**Why it matters.** Some approval steps require a comment; approving one of those without it is refused.
