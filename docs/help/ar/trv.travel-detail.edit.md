---
helpId: trv.travel-detail.edit
lang: ar
title: تفاصيل السفر — إنشاء / تحرير
entity: HCMv3.TravelManagement.TravelDetail
surfaces:
  - angular/src/app/admin/travel-management/travel-details/create-or-edit-travel-detail-modal.component.html
audience: [admin]
permissions: [Pages.TravelManagement.TravelDetails.Create]
---

## Overview

مرحلة واحدة من رحلة: من أين إلى أين، ومتى، وأين يقيم الموظف. لا يمكن حذف المرحلة ما دامت لها تكاليف. ويمكن للنموذج حساب البدل اليومي المتوقع للمرحلة من أسعار البدل اليومي: اختر مجموعة الموظف ومجموعته الفرعية، فيضرب عدد الليالي في السعر المحدد لهذا المسار.

## Travel {#TravelDetail.TravelId}
<!-- alias: loc:Travel, dom:TravelDetail_TravelId -->

**ما هو.** الرحلة.

**القواعد.** إلزامي. يُختار من قائمة السفريات.

## Departure {#TravelDetail.DepartureId}
<!-- alias: loc:Departure, dom:TravelDetail_DepartureId, dom:TravelLeg_DepartureId -->

**ما هو.** مكان بدء المرحلة.

**مثال.** الكويت

**القواعد.** إلزامي. يُختار من قائمة وجهات السفر.

## Arrival {#TravelDetail.ArrivalId}
<!-- alias: loc:Arrival, dom:TravelDetail_ArrivalId, dom:TravelLeg_ArrivalId -->

**ما هو.** مكان انتهاء المرحلة.

**مثال.** دبي

**القواعد.** إلزامي. يُختار من قائمة وجهات السفر.

## DepartureDate {#TravelDetail.DepartureDate}
<!-- alias: loc:DepartureDate, dom:TravelDetail_DepartureDate, dom:TravelLeg_DepartureDate -->

**ما هو.** تاريخ المغادرة.

**القواعد.** إلزامي. تاريخ.

## DepartureTime {#TravelDetail.DepartureTime}
<!-- alias: loc:DepartureTime, dom:TravelDetail_DepartureTime, dom:TravelLeg_DepartureTime -->

**ما هو.** وقت المغادرة.

**مثال.** 09:45

**القواعد.** إلزامي. تاريخ.

## ArrivalDate {#TravelDetail.ArrivalDate}
<!-- alias: loc:ArrivalDate, dom:TravelDetail_ArrivalDate, dom:TravelLeg_ArrivalDate -->

**ما هو.** تاريخ الوصول.

**القواعد.** إلزامي. تاريخ.

## ArrivalTime {#TravelDetail.ArrivalTime}
<!-- alias: loc:ArrivalTime, dom:TravelDetail_ArrivalTime, dom:TravelLeg_ArrivalTime -->

**ما هو.** وقت الوصول.

**مثال.** 09:45

**القواعد.** إلزامي. تاريخ.

## Hotel {#TravelDetail.HotelId}
<!-- alias: loc:Hotel, dom:TravelDetail_HotelId, dom:TravelLeg_HotelId -->

**ما هو.** الفندق، إن وُجد.

**القواعد.** اختياري. يُختار من قائمة الفنادق.

## TravelAirlines {#TravelDetail.TravelAirlineId}
<!-- alias: loc:TravelAirline, dom:TravelDetail_TravelAirlineId, dom:TravelLeg_TravelAirlineId -->

**ما هو.** شركة الطيران، إن وُجدت.

**القواعد.** اختياري. يُختار من قائمة شركات الطيران.

## TotalNights {#TravelDetail.TotalNights}
<!-- alias: loc:TotalNights, dom:TravelDetail_TotalNights, dom:TravelLeg_TotalNights -->

**ما هو.** عدد الليالي في الوجهة. يُستخدم لحساب البدل اليومي المتوقع.

**مثال.** 3

**القواعد.** اختياري. رقم صحيح.

## PerDiemPayPercentage {#TravelDetail.PerDiemPayPercentage}
<!-- alias: loc:PerDiemPayPercentage, dom:TravelDetail_PerDiemPayPercentage, dom:TravelLeg_PerDiemPayPercentage -->

**ما هو.** النسبة المئوية التي تُصرف من البدل اليومي لهذه الرحلة. وتبدأ الرحلة الجديدة بـ 100.

**مثال.** `50` -- نصف البدل اليومي، لرحلة تُوفَّر فيها الوجبات.

**لماذا يهم.** لا تغيّر البدل اليومي نفسه، وهو عدد الليالي مضروباً في السعر. وتعرض لوحة البدل اليومي المتوقع البدل والمبلغ الذي يُصرف بهذه النسبة كليهما. وتُرفض القيم التي تقل عن 0 أو تزيد على 100. ولا تصرف الرواتب البدل اليومي للسفر بعد، فلا يُصرف منه شيء حالياً.

**القواعد.** اختياري. رقم.

## NightStay {#TravelDetail.NightStay}
<!-- alias: loc:NightStay, dom:TravelDetail_NightStay, dom:TravelLeg_NightStay -->

**ما هو.** ما إذا كانت المرحلة تتضمن مبيتاً.

**القواعد.** نعم أو لا.

## VisaRequired {#TravelDetail.IsVisaRequired}
<!-- alias: loc:VisaRequired, dom:TravelDetail_IsVisaRequired, dom:TravelLeg_IsVisaRequired -->

**ما هو.** يبيّن أن هذه المرحلة تتطلب تأشيرة، ويفتح خانة لملاحظات التأشيرة.

**لماذا يهم.** للاطلاع فقط: لا ينشئ طلب تأشيرة ولا يضيف تكلفة.

**القواعد.** نعم أو لا.

## HotelRequired {#TravelDetail.IsHotelRequired}
<!-- alias: loc:HotelRequired, dom:TravelDetail_IsHotelRequired, dom:TravelLeg_IsHotelRequired -->

**ما هو.** يبيّن أن هذه المرحلة تتطلب فندقاً، ويفتح خانة لملاحظات الفندق.

**لماذا يهم.** للاطلاع فقط: لا يتم أي حجز ولا تُضاف تكلفة.

**القواعد.** نعم أو لا.

## AnyOtherExpense {#TravelDetail.AnyOtherExpense}
<!-- alias: loc:AnyOtherExpense, dom:TravelDetail_AnyOtherExpense, dom:TravelLeg_AnyOtherExpense -->

**ما هو.** يبيّن أنه من المتوقع وجود مصاريف أخرى في هذه المرحلة، ويفتح خانة لوصفها.

**لماذا يهم.** للاطلاع فقط. لإدخال المصروف في الإجمالي أضفه كبند تكلفة.

**القواعد.** نعم أو لا.

## PerDiemRate {#TravelDetail.PerDiemRate}
<!-- alias: loc:PerDiemRate, dom:TravelDetail_PerDiemRate, dom:TravelLeg_PerDiemRate -->

**ما هو.** البدل اليومي لهذا المسار، ويُحدد حسب الوجهة وملف راتب الموظف ودرجته في تاريخ المغادرة.

**مثال.** 25.000

**لماذا يهم.** الصفر يعني عدم وجود سطر مطابق في البدل اليومي للسفر، أو أن السفرة لمتقدم.

## PerDiemAmount {#TravelDetail.PerDiemAmount}
<!-- alias: loc:PerDiemAmount, dom:TravelDetail_PerDiemAmount, dom:TravelLeg_PerDiemAmount -->

**ما هو.** البدل اليومي الكامل للمرحلة: مجموع الليالي مضروباً في القيمة اليومية.

**مثال.** 4 × 25.000 = 100.000

**لماذا يهم.** تُضاف للمرحلة الجديدة تكلفة بهذا المبلغ. وتعديل المرحلة لاحقاً لا يحدّث ذلك البند، فصحّحه بنفسك.

## PerDiemPayAmount {#TravelDetail.PerDiemPayAmount}
<!-- alias: loc:PerDiemPayAmount, dom:TravelDetail_PerDiemPayAmount, dom:TravelLeg_PerDiemPayAmount -->

**ما هو.** الجزء الذي يُصرف مع الراتب من البدل اليومي: مبلغ البدل اليومي مضروباً في نسبة الصرف.

**مثال.** 100.000 بنسبة 50% = 50.000

**لماذا يهم.** يعيد نظام الرواتب احتسابه في الشهر الذي تبدأ فيه السفرة، للسفرات النافذة.

## TotalAmount {#TravelDetail.TotalAmount}
<!-- alias: loc:TotalAmount, dom:TravelDetail_TotalAmount, dom:TravelLeg_TotalAmount -->

**ما هو.** مجموع بنود تكلفة هذه المرحلة. وإجمالي السفرة هو مجموع مراحلها.

**مثال.** 430.000

**القواعد.** اختياري. رقم.
