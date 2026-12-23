---
helpId: pa.employee-benefit-exception.edit
lang: ar
title: استثناءات مزايا الموظف — إنشاء / تحرير
entity: HCMv3.PersonnelAdministration.EmployeeBenefitException
surfaces:
  - angular/src/app/admin/personnel-administration/employee-detail/benefit-exceptions/create-or-edit-employee-benefit-exception-modal.component.html
audience: [admin]
permissions: [Pages.PersonnelAdministration.EmployeeBenefitExceptions.Create]
---

## Overview

يستبدل استحقاق الموظف نفسه من التذاكر أو تعويض المصاريف الصحية خلال فترة.

في تعويض المصاريف الصحية، يحل المبلغ محل حصة الموظف من استحقاق مجموعته الفرعية. وفي التذاكر، يستخدم محرك الوقت المبلغ عند احتساب تراكم تذكرة الموظف نفسه؛ ويعني المبلغ صفر عدم الاستحقاق.

يبدأ الاستثناء الجديد من اليوم وبلا نهاية (31/12/9999) ما لم تغيّر التواريخ. ولا يجوز أن يغطي استثناءان للموظف نفسه والميزة نفسها التواريخ ذاتها، بينما يجوز ذلك بين استثناء تذكرة واستثناء مصاريف صحية.

## Employee {#EmployeeBenefitException.EmployeeId}
<!-- alias: loc:Employee, dom:EmployeeBenefitException_EmployeeId, dom:EmployeeBenefitException_EmployeeName -->

**ما هو.** الموظف الذي يُستبدل استحقاقه. يُختار من قائمة الموظفين عند فتح السجل من شاشة استثناء المزايا، ويكون ثابتاً عند فتحه من سجل الموظف نفسه.

**مثال.** 1025 - أحمد علي

**القواعد.** إلزامي. يُختار من قائمة الموظفين.

## ExceptionBenefitType {#EmployeeBenefitException.ExceptionBenefitType}
<!-- alias: loc:ExceptionBenefitType, dom:EmployeeBenefitException_ExceptionBenefitType -->

**ما هو.** الميزة التي يُستبدل استحقاقها.

**مثال.** تعويض المصاريف الصحية

**القواعد.** إلزامي. إحدى القيم: التذكرة، استرداد المصاريف الصحية.

## Amount {#EmployeeBenefitException.Amount}
<!-- alias: loc:Amount, dom:EmployeeBenefitException_Amount -->

**ما هو.** مبلغ الاستحقاق الذي يُطبَّق بدلاً منه.

**مثال.** 300.000

**لماذا يهم.** في التذاكر، يعني الصفر أن الموظف غير مستحق خلال الفترة.

**القواعد.** اختياري. رقم.
