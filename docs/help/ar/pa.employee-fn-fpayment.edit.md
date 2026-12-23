---
helpId: pa.employee-fn-fpayment.edit
lang: ar
title: الدفعات الكاملة والنهائية للموظف — إنشاء / تحرير
entity: HCMv3.PersonnelAdministration.EmployeeFnFPayment
surfaces:
  - angular/src/app/admin/personnel-administration/employee-detail/fnf-payments/create-or-edit-employee-fnf-payment-modal.component.html
audience: [admin]
permissions: [Pages.PersonnelAdministration.EmployeeFnFPayments.Create]
---

## Overview

التسوية النهائية الكاملة للموظف عند نهاية الخدمة.

تشمل مسيرة نهاية الخدمة الموظفين الذين يقع تاريخ تعويضهم في فترتها، وتحتاج إلى تسوية يساوي تاريخ تعويضها تاريخ دفع المسيرة. أما المبالغ والأيام والأعداد في هذا النموذج فتُسجَّل للرجوع إليها: إذ تحتسب الرواتب التسوية بنفسها ولا تقرؤها حالياً.

عندما يكون على الموظف رصيد قرض، يعرض النموذج **تسوية القروض القائمة ضمن هذه المدفوعات**. أشِّر عليه لاسترداد كامل رصيد القرض المتبقي في تاريخ التسوية؛ وبدونه لا يمكن إنهاء تسوية موظف لديه قرض قائم.

## CompensationDate {#EmployeeFnFPayment.CompensationDate}
<!-- alias: loc:CompensationDate, dom:EmployeeFnFPayment_CompensationDate -->

**ما هو.** تاريخ صرف التسوية.

**مثال.** 15 سبتمبر 2026

**لماذا يهم.** يحدد مسيرة نهاية الخدمة التي تشمل الموظف. ويُظهر تقرير بيانات الموظفين التسوية منجزة بعد مرور هذا التاريخ.

**القواعد.** إلزامي. تاريخ.

## LeaveAccrualDays {#EmployeeFnFPayment.LeaveAccrualDays}
<!-- alias: loc:LeaveAccrualDays, dom:EmployeeFnFPayment_LeaveAccrualDays -->

**ما هو.** جميع أيام الإجازة السنوية التي استحقها الموظف.

**مثال.** 120.50

## LeaveRemainingDays {#EmployeeFnFPayment.LeaveRemainingDays}
<!-- alias: loc:LeaveRemainingDays, dom:EmployeeFnFPayment_LeaveRemainingDays -->

**ما هو.** أيام الإجازة السنوية المتبقية: المستحق ناقص المستخدم والمعدّل والمُسقط.

**مثال.** 18.50

**لماذا يهم.** لا يمكن التعويض عن أيام إجازة تتجاوز هذا الرصيد.

## LeaveCompensateDays {#EmployeeFnFPayment.LeaveCompensateDays}
<!-- alias: loc:LeaveCompensateDays, dom:EmployeeFnFPayment_LeaveCompensateDays -->

**ما هو.** أيام الإجازة المعوَّضة.

**مثال.** 18

**لماذا يهم.** يُسجَّل فقط، ولا تقرؤه الرواتب ولا التقارير حالياً.

**القواعد.** اختياري. رقم.

## ExpectedLeaveAmount {#EmployeeFnFPayment.ExpectedLeaveAmount}
<!-- alias: loc:ExpectedLeaveAmount, dom:EmployeeFnFPayment_ExpectedLeaveAmount -->

**ما هو.** قيمة أيام الإجازة المراد تعويضها: عدد الأيام مضروباً في أجر الإجازة اليومي للموظف بتاريخ التعويض.

**مثال.** 18.5 يوماً = 889.423

**لماذا يهم.** يبقى صفراً حتى إدخال الأيام وتاريخ التعويض.

## IndemnityAccrualDays {#EmployeeFnFPayment.GratuityAccrualDays}
<!-- alias: loc:IndemnityAccrualDays, dom:EmployeeFnFPayment_GratuityAccrualDays -->

**ما هو.** جميع أيام مكافأة نهاية الخدمة المستحقة حتى آخر يوم عمل، بعد استبعاد الأيام غير المدفوعة. وهي الاستحقاق الكامل قبل أي تخفيض بسبب الاستقالة.

**مثال.** 75

## IndemnityRemainingDays {#EmployeeFnFPayment.GratuityRemDays}
<!-- alias: loc:IndemnityRemainingDays, dom:EmployeeFnFPayment_GratuityRemDays -->

**ما هو.** أيام مكافأة نهاية الخدمة في رصيد الموظف التي لم تُصرف بعد.

**مثال.** 60

**لماذا يهم.** لا يمكن التعويض عن أيام مكافأة تتجاوز هذا الرصيد.

## GratuityCompensateDays {#EmployeeFnFPayment.GratuityCompensateDays}
<!-- alias: loc:GratuityCompensateDays, dom:EmployeeFnFPayment_GratuityCompensateDays -->

**ما هو.** أيام مكافأة نهاية الخدمة المعوَّضة.

**مثال.** 255

**لماذا يهم.** يُسجَّل فقط، ولا تقرؤه الرواتب ولا التقارير حالياً.

**القواعد.** اختياري. رقم.

## SuggestedCompensateDays {#EmployeeFnFPayment.SuggestedCompensateDays}
<!-- alias: loc:SuggestedCompensateDays, dom:EmployeeFnFPayment_SuggestedCompensateDays -->

**ما هو.** أيام المكافأة التي يقترح النظام صرفها: الأيام المستحقة مضروبة في النسبة المقررة لنوع انتهاء الخدمة ومدتها.

**مثال.** 75 يوماً بنسبة 50% = 37.5

**لماذا يهم.** تكون صفراً إذا لم تنطبق على الموظف أي قاعدة للمكافأة.

## IndemnityCompensateAmount {#EmployeeFnFPayment.IndemnityCompensateAmount}
<!-- alias: loc:IndemnityCompensateAmount, dom:EmployeeFnFPayment_IndemnityCompensateAmount -->

**ما هو.** مبلغ مكافأة نهاية الخدمة المعوَّض.

**مثال.** 4250.000

**لماذا يهم.** يُسجَّل فقط، ولا تقرؤه الرواتب ولا التقارير حالياً.

**القواعد.** اختياري. رقم.

## SuggestedCompensateAmount {#EmployeeFnFPayment.SuggestedCompensateAmount}
<!-- alias: loc:SuggestedCompensateAmount, dom:EmployeeFnFPayment_SuggestedCompensateAmount -->

**ما هو.** قيمة أيام المكافأة المقترحة، باستخدام بنود الراتب التي تدخل في احتساب المكافأة.

**مثال.** 1,802.885

## IndemnityPayAdjustment {#EmployeeFnFPayment.IndemnityPayAdjustment}
<!-- alias: loc:IndemnityPayAdjustment, dom:EmployeeFnFPayment_IndemnityPayAdjustment -->

**ما هو.** تعديل على صرف مكافأة نهاية الخدمة.

**مثال.** -50.000

**لماذا يهم.** يُسجَّل فقط، ولا تقرؤه الرواتب ولا التقارير حالياً.

**القواعد.** اختياري. رقم.

## TotalIndemnityPay {#EmployeeFnFPayment.TotalIndemnityPay}
<!-- alias: loc:TotalIndemnityPay, dom:EmployeeFnFPayment_TotalIndemnityPay -->

**ما هو.** المكافأة التي ستُصرف: مبلغ التعويض مضافاً إليه أي تعديل تم إدخاله.

**مثال.** 1,850.000

## JoiningDate {#EmployeeFnFPayment.JoiningDate}
<!-- alias: loc:JoiningDate, dom:EmployeeFnFPayment_JoiningDate -->

**ما هو.** يوم التحاق الموظف بالعمل، من ملف الموظف.

## LastDayInService {#EmployeeFnFPayment.LastDayInService}
<!-- alias: loc:LastDayInService, dom:EmployeeFnFPayment_LastDayInService -->

**ما هو.** آخر يوم عمل للموظف، من آخر سجل انتهاء خدمة لم يتم التراجع عنه.

**لماذا يهم.** إذا كان غير صحيح فصحّحه في سجل انتهاء الخدمة وليس في هذا النموذج.

## TotalUnpaidDays {#EmployeeFnFPayment.TotalUnpaidDays}
<!-- alias: loc:TotalUnpaidDays, dom:EmployeeFnFPayment_TotalUnpaidDays -->

**ما هو.** الأيام غير المدفوعة وأيام الغياب بين بداية أول عقد وآخر يوم عمل. وهي تقلل مدة الخدمة المحتسبة للمكافأة.

**مثال.** 14

## BasicPayStart {#EmployeeFnFPayment.BasicPayStart}
<!-- alias: loc:BasicPayStart, dom:EmployeeFnFPayment_BasicPayStart -->

**ما هو.** تاريخ بداية سجل الراتب الأساسي الساري اليوم.

## BasicPayEnd {#EmployeeFnFPayment.BasicPayEnd}
<!-- alias: loc:BasicPayEnd, dom:EmployeeFnFPayment_BasicPayEnd -->

**ما هو.** تاريخ نهاية سجل الراتب الأساسي الساري اليوم.

## BasicTotal {#EmployeeFnFPayment.BasicTotal}
<!-- alias: loc:BasicTotal, dom:EmployeeFnFPayment_BasicTotal -->

**ما هو.** إجمالي سجل الراتب الأساسي الساري اليوم.

**مثال.** 1,250.000

**لماذا يهم.** إذا تغيّر الراتب بعد تاريخ التعويض فقد يختلف عن الراتب المستخدم في التسوية.

## SuggestedBonusPay {#EmployeeFnFPayment.SuggestedBonusPay}
<!-- alias: loc:SuggestedBonusPay, dom:EmployeeFnFPayment_SuggestedBonusPay -->

**ما هو.** الحد الأعلى للمكافأة التي يمكن تسويتها: متوسط دفعات المكافآت المسجلة للموظف خلال خدمته.

**مثال.** 400.000

**لماذا يهم.** لا يمكن أن يتجاوز تعويض المكافأة هذا المبلغ.

## CompensateBonusPay {#EmployeeFnFPayment.CompensateBonusPay}
<!-- alias: loc:CompensateBonusPay, dom:EmployeeFnFPayment_CompensateBonusPay -->

**ما هو.** مبلغ المكافأة المسوّى.

**مثال.** 500.000

**لماذا يهم.** يُسجَّل فقط، ولا تقرؤه الرواتب ولا التقارير حالياً.

**القواعد.** اختياري. رقم.
