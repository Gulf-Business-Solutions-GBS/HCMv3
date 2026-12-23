---
helpId: trn.training-schedule.edit
lang: en
title: Training Schedules — Create / Edit
entity: HCMv3.TrainingManagement.TrainingSchedule
surfaces:
  - angular/src/app/admin/training-management/training-schedules/create-or-edit-training-schedule-modal.component.html
audience: [admin]
permissions: [Pages.TrainingManagement.TrainingSchedules.Create]
---

## Overview

One run of a course, between a start and end date. The end date cannot be before the start date.

## TrainingCourseId {#TrainingSchedule.TrainingCourseId}
<!-- alias: loc:TrainingCourseId, dom:TrainingSchedule_TrainingCourseId -->

**What it is.** The course.

**Rules.** Required. Chosen from Training Course master data.

## Unit {#TrainingSchedule.Unit}
<!-- alias: loc:Unit, dom:TrainingSchedule_Unit -->

**What it is.** The unit the training length is given in: years, months, days, hours or minutes. Read together with Number.

**Example.** Hours

**Rules.** Required. One of: Year, Month, Day, Hours, Minute.

## Number {#TrainingSchedule.Number}
<!-- alias: loc:Number, dom:TrainingSchedule_Number -->

**What it is.** How long the training lasts, in the chosen unit.

**Example.** 16

**Why it matters.** For information only: it does not set the end date.

**Rules.** Optional. Number.
