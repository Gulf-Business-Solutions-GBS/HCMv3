---
helpId: rec.application-status.edit
lang: ar
title: حالات الطلبات — إنشاء / تحرير
entity: HCMv3.Recruitment.ApplicationStatus
surfaces:
  - angular/src/app/admin/recruitment/application-statuses/create-or-edit-application-status-modal.component.html
audience: [admin]
permissions: [Pages.Recruitment.ApplicationStatuses.Create]
---

## Overview

طلب مرشح لشاغر بإحدى سيره الذاتية، والمرحلة التي بلغها -- تم التقديم أو القائمة المختصرة أو المقابلة أو العرض أو التعيين أو الرفض أو الالتحاق.

وضبطه على *التحق* ينشئ سجل الموظف من المتقدم (انظر صفحة المتقدم)، ويجب ملء تاريخي الالتحاق ونهاية التجربة للمتقدم أولاً. وبعد أن يتجاوز الطلب مرحلة *تم التقديم* لا يعود المرشح قادراً على تعديل تلك السيرة أو حذفها في موقع الوظائف.

يفتح خيار التفاصيل على أي طلب في القائمة صفحته الخاصة: الشاغر والحالة في الأعلى مع زر التحرير، ثم ثلاثة تبويبات -- ملخص المتقدم (بيانات المرشح والسيرة الذاتية المستخدمة)، وتفاصيل المقابلات (مقابلات الطلب، ويمكن إضافتها وتعديلها من هناك)، وسجل الحالة (كل تغيير في الحالة، الأحدث أولاً، مع من أجراه ومتى). ولا تظهر تغييرات الحالة التي سبقت تفعيل السجل التاريخي للطلبات.

## Vacancy {#ApplicationStatus.VacancyId}
<!-- alias: loc:Vacancy, dom:ApplicationStatus_VacancyId -->

**ما هو.** الشاغر المُتقدَّم إليه.

**مثال.** محاسب أول

**القواعد.** اختياري. يُختار من قائمة الوظائف الشاغرة.

## ApplicantCVs {#ApplicationStatus.ApplicantCVId}
<!-- alias: loc:ApplicantCV, dom:ApplicationStatus_ApplicantCVId -->

**ما هو.** السيرة الذاتية التي تقدّم بها المرشح.

**القواعد.** اختياري. يُختار من قائمة السير الذاتية للمتقدمين.

## AppStatus {#ApplicationStatus.AppStatus}
<!-- alias: loc:AppStatus, dom:ApplicationStatus_AppStatus -->

**ما هو.** المرحلة التي بلغها الطلب.

**مثال.** القائمة المختصرة

**لماذا يهم.** تنشئ مرحلة *التحق* الموظف. ويمكن لتقرير حالة الشواغر التصفية بها.

**القواعد.** إلزامي. إحدى القيم: تم التقديم، مدرج في القائمة المختصرة، تمت المقابلة، عرض وظيفي، تم التعيين، مرفوض، باشر العمل، Interview2، Interview3، OfferAccepted، OfferAcceptedNoShow، RejectOffer، معلق، InternalHire.

:::admin
يحصل الموظف المُنشأ عند *التحق* على رمز الموظف التالي، ويُبنى اسماه الكاملان من كل أجزاء الاسم، تماماً كما يحدث عند الحفظ في شاشة الموظف. ولا يُنشأ موظف إذا وُجد موظف له الأسماء الإنجليزية نفسها وتاريخ الميلاد نفسه. ويُرفض تغيير الحالة ولا يُنشأ موظف إذا لم تكن للمتقدم جنسية، أو إذا لم يكن تاريخ الالتحاق بعد تاريخ الميلاد، أو إذا كان لموظف نشط الرقم المدني نفسه. صحّح بيانات المتقدم ثم اضبط *التحق* مرة أخرى.
:::

## FullNameEn {#ApplicationStatus.ApplicantFullNameEn}
<!-- alias: loc:FullNameEn, dom:ApplicationStatus_ApplicantFullNameEn -->

**ما هو.** اسم المتقدم صاحب السيرة الذاتية المختارة. يتبع السيرة الذاتية ولا يمكن إدخاله.

## CoverLetter {#ApplicationStatus.CoverLetter}
<!-- alias: loc:CoverLetter, dom:ApplicationStatus_CoverLetter -->

**ما هو.** خطاب التقديم من المرشح.

**القواعد.** اختياري. الحد الأقصى 4000 حرف.
