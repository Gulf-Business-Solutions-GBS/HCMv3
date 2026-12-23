---
helpId: pa.employee-extd-work-location.edit
lang: ar
title: أماكن العمل الإضافية للموظف — إنشاء / تحرير
entity: HCMv3.PersonnelAdministration.EmployeeExtdWorkLocation
surfaces:
  - angular/src/app/admin/personnel-administration/employee-detail/extd-work-locations/create-or-edit-employee-extd-work-location-modal.component.html
audience: [admin]
permissions: [Pages.PersonnelAdministration.EmployeeExtdWorkLocations.Create]
---

## Overview

مكان عمل إضافي يمكن للموظف العمل فيه خلال فترة، إلى جانب مكان العمل في تعيينه التنظيمي. وخلال سريانه يستطيع الموظف تسجيل الحضور والانصراف منه أيضاً عبر البصمة الجغرافية، إذا كان السماح بتسجيل الحضور (أو الانصراف) من مكان عمل خارجي مفعّلاً في سياسة الوقت الخاصة به.

يبدأ السجل الجديد وينتهي اليوم ما لم تغيّر التواريخ. ولا يجوز تسجيل المكان نفسه مرتين لتواريخ متداخلة، ولا لتواريخ يكون فيها هو مكان عمل الموظف في تعيينه التنظيمي.

## Employee {#EmployeeExtdWorkLocation.EmployeeId}
<!-- alias: loc:Employee, dom:EmployeeExtdWorkLocation_EmployeeId, dom:EmployeeExtdWorkLocation_EmployeeName -->

**ما هو.** الموظف الذي يمكنه العمل في المكان الإضافي. يُختار من قائمة الموظفين عند فتح السجل من شاشة أماكن العمل الإضافية، ويكون ثابتاً عند فتحه من سجل الموظف نفسه.

**مثال.** 1025 - أحمد علي

**القواعد.** إلزامي. يُختار من قائمة الموظفين.

## WorkLocation {#EmployeeExtdWorkLocation.WorkLocationId}
<!-- alias: loc:WorkLocation, dom:EmployeeExtdWorkLocation_WorkLocationId -->

**ما هو.** مكان العمل الإضافي.

**مثال.** المستودع — الشويخ

**القواعد.** إلزامي. يُختار من قائمة أماكن العمل.

:::admin
يُدار من إدارة الهيكل التنظيمي ← أماكن العمل.
:::
