---
helpId: wf.workflow-transaction-type.edit
lang: en
title: Workflow Transaction Types — Create / Edit
entity: HCMv3.Workflow.WorkflowTransactionType
surfaces:
  - angular/src/app/admin/workflow/workflow-transaction-types/create-or-edit-workflow-transaction-type-modal.component.html
audience: [admin]
permissions: []
---

## Overview

One kind of request or HR entry, such as leave or a loan. Here you decide whether it needs approval, which approval chain it follows, and whether employees see it in self-service.

## DisplayOrder {#WorkflowTransactionType.DisplayOrder}
<!-- alias: loc:DisplayOrder, dom:WorkflowTransactionType_DisplayOrder -->

**What it is.** The position of this transaction among the self-service home tiles and in the Workflow Setup grid. The lowest number comes first; equal numbers are sorted by code.

**Example.** 10

**Why it matters.** It does not reorder the self-service side menu, whose grouping is fixed.

**Rules.** Optional. Whole number.

## DefaultRequestMaster {#WorkflowTransactionType.DefaultRequestMasterId}
<!-- alias: loc:DefaultRequestMaster, dom:WorkflowTransactionType_DefaultRequestMasterId -->

**What it is.** The approval chain a request follows when no rule below, routing rule or workflow group gives a more specific one.

**Example.** Manager then HR

**Why it matters.** With Workflow Enabled on, the record cannot be saved without it.

**Rules.** Optional. Chosen from Request Master master data.

## EssRoute {#WorkflowTransactionType.EssRoute}
<!-- alias: loc:EssRoute, dom:WorkflowTransactionType_EssRoute -->

**What it is.** The address of the self-service page this transaction opens, both from its home tile and from My Requests.

**Example.** /app/main/ess/my-leaves

**Why it matters.** Required when Self-Service Enabled is on. A wrong address gives employees a tile that opens nothing.

**Rules.** Optional. Maximum 256 characters.

## EssPermissionName {#WorkflowTransactionType.EssPermissionName}
<!-- alias: loc:EssPermissionName, dom:WorkflowTransactionType_EssPermissionName -->

**What it is.** The permission an employee must hold for this transaction to be offered to them in self-service. Leave it empty to add no extra check.

**Why it matters.** The name is not checked when you save. If it is misspelled, no one holds it and the transaction disappears from self-service.

**Rules.** Optional. Maximum 256 characters.

## IconClass {#WorkflowTransactionType.IconClass}
<!-- alias: loc:IconClass, dom:WorkflowTransactionType_IconClass -->

**What it is.** The style name of the icon shown on the self-service tile and beside the request in My Requests.

**Example.** flaticon-file-2

**Why it matters.** If it is empty, the tile uses a plain document icon.

**Rules.** Optional. Maximum 128 characters.

## SubTypeSource {#WorkflowTransactionType.SubTypeSource}
<!-- alias: loc:SubTypeSource, dom:WorkflowTransactionType_SubTypeSource -->

**What it is.** The master list this transaction takes its sub types from, such as leave types for a leave request. It fills the Sub Type choices in the rules below and on Workflow Group lines.

**Example.** AbsenceType

**Why it matters.** Empty means the transaction has no sub types, so rules cannot use one. Changing it clears the sub type on every rule below.

**Rules.** Optional. Maximum 128 characters.

## Active {#WorkflowTransactionType.IsActive}
<!-- alias: loc:Active, dom:WorkflowTransactionType_IsActive -->

**What it is.** Whether this transaction is in use.

**Why it matters.** Switching it off removes the transaction from self-service and from Workflow Group choices, and HR entries then take effect without approval. Requests already waiting may fail when rejected or sent back, so finish them first.

**Rules.** Yes or no.

## WorkflowEnabled {#WorkflowTransactionType.IsWorkflowEnabled}
<!-- alias: loc:WorkflowEnabled, dom:WorkflowTransactionType_IsWorkflowEnabled -->

**What it is.** On: records HR enters are saved as a draft and go through approval. Off: they take effect as soon as they are saved.

**Why it matters.** Changing an already approved record through a request also needs this on. Imported records never go through approval.

**Rules.** Yes or no.

## AllowDirectEntry {#WorkflowTransactionType.AllowDirectEntry}
<!-- alias: loc:AllowDirectEntry, dom:WorkflowTransactionType_AllowDirectEntry -->

**What it is.** Lets HR users who hold the "record without approval" permission enter this transaction as final, skipping its approval chain. Shown only while Workflow Enabled is on.

**Why it matters.** Such a record gets no request number; the log shows that it was recorded directly.

**Rules.** Yes or no.

## EssEnabled {#WorkflowTransactionType.IsEssEnabled}
<!-- alias: loc:EssEnabled, dom:WorkflowTransactionType_IsEssEnabled -->

**What it is.** Whether employees see this transaction in self-service, both as a home tile and in the side menu.

**Why it matters.** Employees already signed in may need to reload the page to see the change.

**Rules.** Yes or no.

## SubType {#WorkflowTransactionTypeRule.RequestSubTypeId}
<!-- alias: loc:SubType -->

**What it is.** The sub type this rule is for. Empty means any sub type.

**Example.** Sick Leave

**Why it matters.** A rule naming only an action is tried before a rule naming only a sub type; a rule naming both is tried first.

## Action {#WorkflowTransactionTypeRule.RequestAction}
<!-- alias: loc:Action -->

**What it is.** What is being requested: a new record, or an amendment, cancellation or return of an existing one. Only actions this transaction supports are offered. Empty means any action.

**Example.** Cancellation

**Why it matters.** Two rules with the same sub type and action are not accepted.

## ApprovalChain {#WorkflowTransactionTypeRule.RequestMasterId}
<!-- alias: loc:ApprovalChain -->

**What it is.** The approval chain used by requests that match this rule.

**Why it matters.** Routing rules and the employee's workflow group are normally tried before these rules; the default chain is used last.
