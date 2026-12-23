---
helpId: wf.workflow-group.copy
lang: en
title: Copy Workflow Group
surfaces:
  - angular/src/app/admin/workflow/workflow-groups/copy-workflow-group-modal.component.html
audience: [admin]
permissions: []
---

## Overview

Creates a new workflow group with the same lines as an existing one.

## WorkflowGroup {#wf.workflow-group.copy.source}
<!-- alias: dom:CopyWorkflowGroup_Source -->

**What it is.** The workflow group to copy. All its lines are copied with their approval chains and field access.

**Why it matters.** Employees stay in the original group, and the copy is never the default group.

## NameEn {#wf.workflow-group.copy.name-en}
<!-- alias: dom:CopyWorkflowGroup_NameEn -->

**What it is.** The English name of the new workflow group. It must not already be in use.

## NameAr {#wf.workflow-group.copy.name-ar}
<!-- alias: dom:CopyWorkflowGroup_NameAr -->

**What it is.** The Arabic name of the new workflow group.
