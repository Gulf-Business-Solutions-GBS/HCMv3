---
helpId: trv.travel-cancellation-request.edit
lang: ar
title: طلبات إلغاء السفر — إنشاء / تحرير
entity: HCMv3.TravelManagement.TravelCancellationRequest
surfaces:
  - angular/src/app/admin/travel-management/travel-cancellation-requests/create-or-edit-travel-cancellation-request-modal.component.html
audience: [admin]
permissions: []
---

## Overview

طلب لإلغاء سفرة مقررة. وعند اعتماده تُزال السفرة مع مراحلها وتكاليفها.

## Travel {#TravelCancellationRequest.TravelId}
<!-- alias: loc:Travel, dom:TravelCancellationRequest_TravelId -->

**ما هو.** السفرة المراد إلغاؤها. تُعرض فقط السفرات النافذة التي ليس لها طلب إلغاء آخر قائم أو معتمد. لا يمكن تغييرها بعد الحفظ.

**لماذا يهم.** عند اعتماد الطلب تُزال السفرة مع مراحلها وتكاليفها. وإذا لم يكن الاعتماد مطلوباً فيتم ذلك عند الحفظ.

**القواعد.** إلزامي. يُختار من قائمة السفريات.

## Employee {#TravelCancellationRequest.EmployeeId}
<!-- alias: loc:Employee, dom:TravelCancellationRequest_Employee -->

**ما هو.** الموظف المسافر، ويُعبّأ من السفرة. ويتبع الطلب سلسلة اعتماد هذا الموظف.

**القواعد.** اختياري. يُختار من قائمة الموظفين.

## Applicant {#TravelCancellationRequest.Applicant}
<!-- alias: loc:Applicant, dom:TravelCancellationRequest_Applicant -->

**ما هو.** المتقدم للوظيفة الذي كان سيسافر، ويُعبّأ من السفرة. ولا يتطلب إلغاء سفرة المتقدم اعتماداً.

## TravelType {#TravelCancellationRequest.TravelType}
<!-- alias: loc:TravelType, dom:TravelCancellationRequest_TravelType -->

**ما هو.** نوع السفر، ويُعبّأ من السفرة.

## StartDate {#TravelCancellationRequest.StartDate}
<!-- alias: loc:StartDate, dom:TravelCancellationRequest_StartDate -->

**ما هو.** اليوم المقرر لبداية السفرة، ويُعبّأ منها.

## EndDate {#TravelCancellationRequest.EndDate}
<!-- alias: loc:EndDate, dom:TravelCancellationRequest_EndDate -->

**ما هو.** اليوم المقرر لنهاية السفرة، ويُعبّأ منها.

## TravelCancelReason {#TravelCancellationRequest.TravelCancelReasonId}
<!-- alias: loc:TravelCancelReason, dom:TravelCancellationRequest_TravelCancelReasonId -->

**ما هو.** سبب إلغاء السفرة. اختياري وللاطلاع فقط.

**مثال.** تأجيل الاجتماع

**القواعد.** اختياري. يُختار من قائمة أسباب إلغاء السفر.

## RequestComments {#TravelCancellationRequest.RequestComments}
<!-- alias: loc:RequestComments, dom:TravelCancellationRequest_RequestComments -->

**ما هو.** أي ملاحظات أخرى حول الإلغاء. للاطلاع فقط.

**القواعد.** اختياري. الحد الأقصى 1000 حرف.
