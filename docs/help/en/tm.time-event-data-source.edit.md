---
helpId: tm.time-event-data-source.edit
lang: en
title: Time Event Data Sources — Create / Edit
entity: HCMv3.TimeManagement.TimeEventDataSource
surfaces:
  - angular/src/app/admin/time-management/time-event-data-sources/create-or-edit-time-event-data-source-modal.component.html
audience: [admin]
permissions: []
---

## Overview

A place that attendance punches come from. Access units can be linked to it.

## IsActive {#TimeEventDataSource.IsActive}
<!-- alias: loc:IsActive, dom:TimeEventDataSource_IsActive -->

**What it is.** Marks whether this source is in use. Recorded only: inactive sources can still be chosen on an access unit, and the punch import does not check it.

**Rules.** Yes or no.

## SourceType {#TimeEventDataSource.SourceType}
<!-- alias: loc:SourceType, dom:TimeEventDataSource_SourceType -->

**What it is.** Where punches come from: a database, or the BioTime attendance service.

**Example.** BioTimeAPI

**Why it matters.** BioTimeAPI makes the Time Attendance API field required. The punch import itself does not read this choice at present.

**Rules.** Required. One of: Database, BioTime API.

## TimeAttAPI {#TimeEventDataSource.TimeAttAPIId}
<!-- alias: loc:TimeAttAPI, dom:TimeEventDataSource_TimeAttAPIId -->

**What it is.** The connection settings used to reach the attendance service. Required when Source Type is BioTimeAPI.

**Why it matters.** The punch import currently uses the first Time Attendance API record on file, not the one chosen here.

**Rules.** Optional. Chosen from Time Attendance API master data.
