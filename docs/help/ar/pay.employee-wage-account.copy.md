---
helpId: pay.employee-wage-account.copy
lang: ar
title: Copy Employee Wage Accounts
surfaces:
  - angular/src/app/admin/payroll-management/employee-wage-accounts/copy-employee-wage-accounts-modal.component.html
audience: [admin]
permissions: []
---

## Overview

ينسخ حسابات أجور الموظفين، إما من موظف إلى آخر أو من نوع أجر إلى آخر.

## CopyType {#pay.employee-wage-account.copy.type}
<!-- alias: dom:EmployeeWageAccountCopy_CopyType -->

**ما هو.** ما المراد نسخه. حسب الموظف: تُنسخ حسابات موظف إلى موظف آخر. حسب نوع الأجر: تُنسخ حسابات جميع الموظفين لنوع أجر معيّن إلى نوع أجر آخر.

**لماذا يهم.** تُنسخ السطور المفتوحة فقط، أي التي ليس لها تاريخ نهاية. لا يُحذف شيء، وإذا بدأ سطر جديد بتاريخ لاحق فينتهي السطر السابق في اليوم الذي قبله.

## FromEmployee {#pay.employee-wage-account.copy.from-employee}
<!-- alias: dom:EmployeeWageAccountCopy_FromEmployeeId -->

**ما هو.** الموظف الذي تُنسخ حسابات أجوره.

## ToEmployee {#pay.employee-wage-account.copy.to-employee}
<!-- alias: dom:EmployeeWageAccountCopy_ToEmployeeId -->

**ما هو.** الموظف الذي يستلم حسابات الأجور المنسوخة. يتم تجاوز الحسابات المفتوحة لديه أصلاً بنوع الأجر والحساب وعناصر التكلفة نفسها.

## ToEffectiveDate {#pay.employee-wage-account.copy.effective-date}
<!-- alias: dom:EmployeeWageAccountCopy_ToEffectiveDate -->

**ما هو.** التاريخ الذي تبدأ فيه الحسابات المنسوخة لدى الموظف المستلم.

**مثال.** 01/01/2027

**لماذا يهم.** يُستخدم عند النسخ حسب الموظف. أما النسخ حسب نوع الأجر فيحتفظ بتاريخ بداية كل سطر.

## FromWageType {#pay.employee-wage-account.copy.from-wage-type}
<!-- alias: dom:EmployeeWageAccountCopy_FromWageTypeId -->

**ما هو.** نوع الأجر الذي تُنسخ حساباته لجميع الموظفين الذين لديهم هذه الحسابات. تُعرض فقط أنواع الأجور المستخدمة فعلاً.

**مثال.** الراتب الأساسي

## ToWageType {#pay.employee-wage-account.copy.to-wage-type}
<!-- alias: dom:EmployeeWageAccountCopy_ToWageTypeId -->

**ما هو.** نوع الأجر الذي يستلم الحسابات المنسوخة. تُعرض فقط أنواع الأجور المشمولة في الترحيل المالي.

**مثال.** بدل السكن

**لماذا يهم.** إذا كان له نوع أجر للمتأخرات فيستلم الحسابات نفسها.
