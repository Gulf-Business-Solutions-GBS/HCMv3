---
helpId: trv.travel-cancellation-request.edit
lang: en
title: Travel Cancellation Requests — Create / Edit
entity: HCMv3.TravelManagement.TravelCancellationRequest
surfaces:
  - angular/src/app/admin/travel-management/travel-cancellation-requests/create-or-edit-travel-cancellation-request-modal.component.html
audience: [admin]
permissions: []
---

## Overview

A request to cancel a planned trip. Once it is approved, the trip is removed with its legs and costs.

## Travel {#TravelCancellationRequest.TravelId}
<!-- alias: loc:Travel, dom:TravelCancellationRequest_TravelId -->

**What it is.** The trip to cancel. Only trips in effect, with no other cancellation request open or approved, are listed. It cannot be changed after saving.

**Why it matters.** When the request is approved, the trip is removed with its legs and costs. If no approval is needed, that happens on saving.

**Rules.** Required. Chosen from Travel master data.

## Employee {#TravelCancellationRequest.EmployeeId}
<!-- alias: loc:Employee, dom:TravelCancellationRequest_Employee -->

**What it is.** The employee who was to travel, filled in from the trip. The request follows this employee's approval chain.

**Rules.** Optional. Chosen from the employee list.

## Applicant {#TravelCancellationRequest.Applicant}
<!-- alias: loc:Applicant, dom:TravelCancellationRequest_Applicant -->

**What it is.** The job applicant who was to travel, filled in from the trip. Cancelling an applicant's trip needs no approval.

## TravelType {#TravelCancellationRequest.TravelType}
<!-- alias: loc:TravelType, dom:TravelCancellationRequest_TravelType -->

**What it is.** The trip's travel type, filled in from the trip.

## StartDate {#TravelCancellationRequest.StartDate}
<!-- alias: loc:StartDate, dom:TravelCancellationRequest_StartDate -->

**What it is.** The day the trip was to start, filled in from the trip.

## EndDate {#TravelCancellationRequest.EndDate}
<!-- alias: loc:EndDate, dom:TravelCancellationRequest_EndDate -->

**What it is.** The day the trip was to end, filled in from the trip.

## TravelCancelReason {#TravelCancellationRequest.TravelCancelReasonId}
<!-- alias: loc:TravelCancelReason, dom:TravelCancellationRequest_TravelCancelReasonId -->

**What it is.** Why the trip is being cancelled. Optional, and for information only.

**Example.** Meeting postponed

**Rules.** Optional. Chosen from Travel Cancellation Reason master data.

## RequestComments {#TravelCancellationRequest.RequestComments}
<!-- alias: loc:RequestComments, dom:TravelCancellationRequest_RequestComments -->

**What it is.** Anything else to note about the cancellation. For information only.

**Rules.** Optional. Maximum 1000 characters.
