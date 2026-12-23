---
helpId: pa.employee-fund.edit
lang: ar
title: صناديق الموظف — إنشاء / تحرير
entity: HCMv3.PersonnelAdministration.EmployeeFund
surfaces:
  - angular/src/app/admin/personnel-administration/employee-detail/funds/create-or-edit-employee-fund-modal.component.html
audience: [admin]
permissions: [Pages.PersonnelAdministration.EmployeeFunds.Create]
---

## Overview

حساب الصندوق الخاص بالموظف -- كصندوق الادخار أو الصندوق التقاعدي -- خلال فترة.

تقتطع الرواتب اشتراك الصندوق وفق شرائح الصندوق في الدرجة للموظف، وتنشئ هذا السجل بنفسها إن لم يكن للموظف سجل. وتُحدَّث مجاميع الحساب من تفاصيل الصندوق.

## Amount {#EmployeeFund.Amount}
<!-- alias: loc:Amount, dom:EmployeeFund_Amount -->

**ما هو.** كل ما أُودع في هذا الصندوق: الرصيد الافتتاحي وجميع الاستقطاعات. يُجمع من بنود الصندوق التفصيلية.

**مثال.** 900.000

**القواعد.** اختياري. رقم.

## PaidAmount {#EmployeeFund.PaidAmount}
<!-- alias: loc:PaidAmount, dom:EmployeeFund_PaidAmount -->

**ما هو.** كل ما صُرف للموظف من هذا الصندوق. يُجمع من بنود الصندوق التفصيلية.

**مثال.** 300.000

**القواعد.** اختياري. رقم.

## BalanceAmount {#EmployeeFund.BalanceAmount}
<!-- alias: loc:BalanceAmount, dom:EmployeeFund_BalanceAmount -->

**ما هو.** المتبقي في الصندوق: المبلغ ناقص المبلغ المدفوع.

**مثال.** 600.000

**لماذا يهم.** يتحدّث عند تغيير أي بند تفصيلي وعند تشغيل الرواتب.

**القواعد.** اختياري. رقم.
