---
helpId: gmi.loan-type.copy
lang: ar
title: Copy Loan Type
surfaces:
  - angular/src/app/admin/general-master-info/loan-types/copy-loan-type-modal.component.html
audience: [admin]
permissions: []
---

## Overview

ينشئ نوع قرض جديداً من نوع قائم، بالإعدادات والبنود التفصيلية نفسها.

## NameEn {#gmi.loan-type.copy.name-en}
<!-- alias: dom:CopyLoanType_NameEn -->

**ما هو.** الاسم باللغة الإنجليزية لنوع القرض الجديد. تُنسخ إعداداته وبنوده التفصيلية من النوع الأصلي، ويحصل على رمز خاص به.

## NameAr {#gmi.loan-type.copy.name-ar}
<!-- alias: dom:CopyLoanType_NameAr -->

**ما هو.** الاسم باللغة العربية لنوع القرض الجديد.

## WageTypeForCopy {#gmi.loan-type.copy.wage-type}
<!-- alias: dom:CopyLoanType_WageType_Link, dom:CopyLoanType_WageType_CopyAndCreate -->

**ما هو.** يحدد ما إذا كان نوع القرض المنسوخ يستخدم نوع الأجر الأصلي نفسه أو يحصل على نوع أجر جديد. يظهر فقط إذا كان للنوع الأصلي نوع أجر.

**لماذا يهم.** يبدأ نوع الأجر الجديد بالإعدادات نفسها، بما فيها أدوار الصلاحيات، ويحصل على رمز خاص به. وفي الحالتين تحتفظ البنود التفصيلية بأنواع أجورها الأصلية.

## NewWageTypeName {#gmi.loan-type.copy.wage-type-name}
<!-- alias: dom:CopyLoanType_WageTypeName -->

**ما هو.** اسم نوع الأجر الذي سيتم إنشاؤه، ويُستخدم للغتين. يظهر ويكون إلزامياً فقط عند إنشاء نوع أجر جديد.

**مثال.** Car Loan Deduction

**لماذا يهم.** إذا كان لنوع الأجر الأصلي نوع أجر للمتأخرات فيُنسخ أيضاً مع إضافة كلمة Arrear إلى هذا الاسم.
