---
helpId: pa.employee-work-experience.edit
lang: ar
title: خبرات الموظف العملية — إنشاء / تحرير
entity: HCMv3.PersonnelAdministration.EmployeeWorkExperience
surfaces:
  - angular/src/app/admin/personnel-administration/employee-detail/work-experience/create-or-edit-employee-work-experience-modal.component.html
audience: [admin]
permissions: [Pages.PersonnelAdministration.EmployeeWorkExperiences.Create]
---

## Overview

وظيفة سابقة شغلها الموظف قبل التحاقه. ولا يجوز أن تتداخل فترات الموظف نفسه.

يُحتسب إجمالي الخبرة من التاريخين بالسنوات والأشهر المكتملة ولا يمكن كتابته: من 10/03/2015 إلى 09/05/2018 يظهر 3 سنة، 1 شهر. ويبدأ السجل الجديد بتاريخ نهاية 31/12/9999 فتمتد المدة إلى ذلك التاريخ، لذا أدخل تاريخ النهاية الفعلي لتظهر المدة الفعلية.

ويُحفظ السجل للرجوع إليه: فلا تقرؤه الرواتب ولا نهاية الخدمة.

## Employee {#EmployeeWorkExperience.EmployeeId}
<!-- alias: loc:Employee, dom:EmployeeWorkExperience_EmployeeId, dom:EmployeeWorkExperience_EmployeeName -->

**ما هو.** الموظف الذي شغل الوظيفة. يُختار من قائمة الموظفين عند فتح السجل من شاشة الخبرات العملية، ويكون ثابتاً عند فتحه من سجل الموظف نفسه.

**مثال.** 1025 - أحمد علي

**القواعد.** إلزامي. يُختار من قائمة الموظفين.

## TotalExperience {#EmployeeWorkExperience.TotalExperience}
<!-- alias: loc:TotalExperience, dom:EmployeeWorkExperience_TotalExperience -->

**ما هو.** عدد السنوات والأشهر الكاملة بين تاريخي البداية والنهاية. يحتسبه النظام.

**مثال.** 3 سنوات و4 أشهر

## Company {#EmployeeWorkExperience.Company}
<!-- alias: loc:Company, dom:EmployeeWorkExperience_Company -->

**ما هو.** جهة العمل السابقة.

**مثال.** شركة الخليج التجارية

**القواعد.** إلزامي. الحد الأقصى 256 حرفاً.

## Position {#EmployeeWorkExperience.Position}
<!-- alias: loc:Position, dom:EmployeeWorkExperience_Position -->

**ما هو.** المسمى الوظيفي فيها، كنص حر.

**مثال.** محاسب

**القواعد.** اختياري. الحد الأقصى 256 حرفاً.

## Location {#EmployeeWorkExperience.Location}
<!-- alias: loc:Location, dom:EmployeeWorkExperience_Location -->

**ما هو.** مكان العمل.

**مثال.** مدينة الكويت

**القواعد.** اختياري. الحد الأقصى 256 حرفاً.

## ReasonForLeaving {#EmployeeWorkExperience.ReasonForLeaving}
<!-- alias: loc:ReasonForLeaving, dom:EmployeeWorkExperience_ReasonForLeaving -->

**ما هو.** سبب ترك العمل.

**مثال.** التطور الوظيفي

**القواعد.** اختياري. الحد الأقصى 1000 حرف.
