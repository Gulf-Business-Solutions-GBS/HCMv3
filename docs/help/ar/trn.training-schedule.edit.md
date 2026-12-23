---
helpId: trn.training-schedule.edit
lang: ar
title: جداول التدريب — إنشاء / تحرير
entity: HCMv3.TrainingManagement.TrainingSchedule
surfaces:
  - angular/src/app/admin/training-management/training-schedules/create-or-edit-training-schedule-modal.component.html
audience: [admin]
permissions: [Pages.TrainingManagement.TrainingSchedules.Create]
---

## Overview

مرة انعقاد واحدة لدورة، بين تاريخ بدء وتاريخ انتهاء. ولا يمكن أن يكون تاريخ الانتهاء قبل تاريخ البدء.

## TrainingCourseId {#TrainingSchedule.TrainingCourseId}
<!-- alias: loc:TrainingCourseId, dom:TrainingSchedule_TrainingCourseId -->

**ما هو.** الدورة.

**القواعد.** إلزامي. يُختار من قائمة الدورات التدريبية.

## Unit {#TrainingSchedule.Unit}
<!-- alias: loc:Unit, dom:TrainingSchedule_Unit -->

**ما هو.** الوحدة المستخدمة لمدة التدريب: سنوات أو أشهر أو أيام أو ساعات أو دقائق. تُقرأ مع حقل الرقم.

**مثال.** ساعات

**القواعد.** إلزامي. إحدى القيم: السنة، الشهر، اليوم، ساعات، دقيقة.

## Number {#TrainingSchedule.Number}
<!-- alias: loc:Number, dom:TrainingSchedule_Number -->

**ما هو.** مدة التدريب بالوحدة المختارة.

**مثال.** 16

**لماذا يهم.** للاطلاع فقط: لا يحدد تاريخ النهاية.

**القواعد.** اختياري. رقم.
