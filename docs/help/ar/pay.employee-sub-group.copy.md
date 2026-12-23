---
helpId: pay.employee-sub-group.copy
lang: ar
title: Copy Grade
surfaces:
  - angular/src/app/admin/payroll-management/employee-sub-groups/copy-employee-sub-group-modal.component.html
audience: [admin]
permissions: []
---

## Overview

ينشئ درجة جديدة من درجة قائمة، مع اختيار الاستحقاقات المراد نقلها.

## EmployeeGroup {#pay.employee-sub-group.copy.group}
<!-- alias: dom:CopyGrade_EmployeeGroupId -->

**ما هو.** يحصر قائمة النسخ من الدرجة في ملف راتب واحد.

**لماذا يهم.** لا يحدد مكان الدرجة الجديدة، فهي تُضاف إلى ملف الراتب الذي فُتحت منه هذه النافذة.

## CopyFromGrade {#pay.employee-sub-group.copy.source}
<!-- alias: dom:CopyGrade_SourceEmployeeSubGroupId -->

**ما هو.** الدرجة المراد نسخها. تُنسخ دائماً درجة التذكرة وإعدادات العمل الإضافي وتذاكر السفر وحدود التأمين الصحي، ويعتمد الباقي على التبويبات المختارة أدناه.

## NameEn {#pay.employee-sub-group.copy.name-en}
<!-- alias: dom:CopyGrade_NameEn -->

**ما هو.** الاسم باللغة الإنجليزية للدرجة الجديدة. يجب ألا يكون مستخدماً.

## NameAr {#pay.employee-sub-group.copy.name-ar}
<!-- alias: dom:CopyGrade_NameAr -->

**ما هو.** الاسم باللغة العربية للدرجة الجديدة. إذا تُرك فارغاً يأخذ الاسم الإنجليزي.

## CopyTheseTabs {#pay.employee-sub-group.copy.tabs}
<!-- alias: dom:CopyGrade_copyLeave, dom:CopyGrade_copyIndemnity, dom:CopyGrade_copyAirTicket, dom:CopyGrade_copyPayment, dom:CopyGrade_copyFund, dom:CopyGrade_copyBenefit, dom:CopyGrade_copyHealthReimburse, dom:CopyGrade_copyAssetAllowance, dom:CopyGrade_copyCommission, dom:CopyGrade_copyLeaveTypes, dom:CopyGrade_copyBonus, dom:CopyGrade_copyWageType -->

**ما هو.** تبويبات الدرجة المراد نسخها، مثل الإجازات أو مكافأة نهاية الخدمة أو التذاكر. تكون جميعها مختارة في البداية.

**لماذا يهم.** التبويب غير المختار يكون فارغاً في الدرجة الجديدة، فلا يكون لموظفي هذه الدرجة ذلك الاستحقاق حتى تتم إضافته.
