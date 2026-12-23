---
helpId: tm.time-event-data-source.edit
lang: ar
title: مصادر بيانات أحداث الوقت — إنشاء / تحرير
entity: HCMv3.TimeManagement.TimeEventDataSource
surfaces:
  - angular/src/app/admin/time-management/time-event-data-sources/create-or-edit-time-event-data-source-modal.component.html
audience: [admin]
permissions: []
---

## Overview

جهة تأتي منها بصمات الحضور، ويمكن ربط وحدات الدخول بها.

## IsActive {#TimeEventDataSource.IsActive}
<!-- alias: loc:IsActive, dom:TimeEventDataSource_IsActive -->

**ما هو.** يبيّن ما إذا كان هذا المصدر مستخدماً. للتسجيل فقط: يمكن اختيار المصادر غير المفعّلة في وحدة الدخول، ولا يتحقق منه استيراد البصمات.

**القواعد.** نعم أو لا.

## SourceType {#TimeEventDataSource.SourceType}
<!-- alias: loc:SourceType, dom:TimeEventDataSource_SourceType -->

**ما هو.** مصدر البصمات: قاعدة بيانات أو خدمة BioTime للحضور.

**مثال.** BioTimeAPI

**لماذا يهم.** اختيار BioTimeAPI يجعل حقل واجهة ربط أجهزة البصمة إلزامياً. أما استيراد البصمات نفسه فلا يقرأ هذا الخيار حالياً.

**القواعد.** إلزامي. إحدى القيم: قاعدة بيانات، واجهة BioTime.

## TimeAttAPI {#TimeEventDataSource.TimeAttAPIId}
<!-- alias: loc:TimeAttAPI, dom:TimeEventDataSource_TimeAttAPIId -->

**ما هو.** إعدادات الاتصال بخدمة الحضور. إلزامي عندما يكون نوع المصدر BioTimeAPI.

**لماذا يهم.** يستخدم استيراد البصمات حالياً أول سجل لواجهة ربط أجهزة البصمة، وليس السجل المختار هنا.

**القواعد.** اختياري. يُختار من قائمة واجهات ربط أجهزة البصمة.
