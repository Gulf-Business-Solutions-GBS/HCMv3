---
helpId: pa.news.edit
lang: ar
title: الإعلانات — إنشاء / تحرير
entity: HCMv3.PersonnelAdministration.News
surfaces:
  - angular/src/app/admin/personnel-administration/announcements/create-or-edit-announcement-modal.component.html
audience: [admin]
permissions: [Pages.PersonnelAdministration.News.Create, Pages.PersonnelAdministration.News.Edit]
---

## Overview

إعلان من الشركة للموظفين.

يرى الموظف الإعلان في لوحة الخدمة الذاتية بين تاريخ الإصدار وتاريخ الانتهاء، إذا كان يتبع وحدة الشركة المختارة أو وحدة تحتها. وتُرسل الإشعارات ورسائل البريد مرة واحدة، عبر مهمة الإشعارات اليومية، خلال هذه الفترة.

## AnnouncementType {#News.NewsTypeId}
<!-- alias: loc:AnnouncementType, dom:Announcement_NewsTypeId -->

**ما هو.** نوع الإعلان.

**مثال.** عام

**القواعد.** إلزامي. يُختار من قائمة أنواع الإعلانات.

## OrganizationUnitType {#News.OrganizationUnitTypeId}
<!-- alias: loc:OrganizationUnitType, dom:Announcement_OrganizationUnitTypeId -->

**ما هو.** المستوى التنظيمي الموجَّه إليه الإعلان.

**مثال.** قسم

**لماذا يهم.** يحدد الوحدات التي يمكن اختيارها في وحدة الشركة.

**القواعد.** إلزامي. يُختار من قائمة أنواع وحدات الشركة.

## AnnouncementTitle {#News.Title}
<!-- alias: loc:AnnouncementTitle, dom:Announcement_Title -->

**ما هو.** عنوان الإعلان بالإنجليزية.

**مثال.** Office closed for National Day

**لماذا يهم.** يُستخدم عنواناً لرسالة البريد الإلكتروني.

**القواعد.** إلزامي. الحد الأقصى 256 حرفاً.

## TitleAr {#News.TitleAr}
<!-- alias: loc:TitleAr, dom:Announcement_TitleAr -->

**ما هو.** عنوان الإعلان بالعربية.

**مثال.** إغلاق المكتب بمناسبة العيد الوطني

**القواعد.** اختياري. الحد الأقصى 256 حرفاً.

## OrganizationUnit {#News.OrganizationUnitId}
<!-- alias: loc:OrganizationUnit, dom:Announcement_OrganizationUnitId -->

**ما هو.** الوحدة الموجَّه إليها الإعلان.

**مثال.** المالية

**لماذا يهم.** يصل إلى جميع موظفي الوحدة والوحدات التابعة لها. اختر الشركة نفسها ليصل إلى الجميع.

**القواعد.** إلزامي. يُختار من قائمة الوحدات التنظيمية.

## IssueDate {#News.IssueDate}
<!-- alias: loc:IssueDate, dom:Announcement_IssueDate -->

**ما هو.** تاريخ بدء ظهور الإعلان.

**مثال.** 20 فبراير 2027

**لماذا يهم.** لا يجوز أن يأتي بعد تاريخ الانتهاء.

**القواعد.** إلزامي. تاريخ.

## SendEmail {#News.SendEmail}
<!-- alias: loc:SendEmail, dom:Announcement_SendEmail -->

**ما هو.** هل يُرسل بريد إلكتروني للمستلمين.

**لماذا يهم.** يُرسل مرة واحدة إلى الموظفين المسجَّل لهم بريد إلكتروني.

**القواعد.** نعم أو لا.

## ExpiryDate {#News.ExpiryDate}
<!-- alias: loc:ExpiryDate, dom:Announcement_ExpiryDate -->

**ما هو.** تاريخ توقف ظهور الإعلان.

**مثال.** 27 فبراير 2027

**القواعد.** إلزامي. تاريخ.

## SendNotification {#News.SendNotification}
<!-- alias: loc:SendNotification, dom:Announcement_SendNotification -->

**ما هو.** هل يُبلَّغ المستلمون داخل التطبيق.

**لماذا يهم.** يُرسل مرة واحدة، ويُبلَّغ مفوَّض الموظف أيضاً.

**القواعد.** نعم أو لا.

## EmailSetup {#News.EmailSetup}
<!-- alias: loc:EmailSetup, dom:Announcement_EmailSetup -->

**ما هو.** عنوان المرسل وخادم البريد اللذان تُرسل منهما رسائل الإعلانات، ويؤخذان من إعدادات البريد الإلكتروني للشركة. للاطلاع فقط ولا يوجد ما يُختار هنا.

**لماذا يهم.** إذا ظهر أنه غير معدّ، فأكمل إعدادات البريد الإلكتروني أولاً.

## CommentEn {#News.Comments}
<!-- alias: loc:CommentEn, dom:Announcement_Comments -->

**ما هو.** نص الإعلان بالإنجليزية.

**مثال.** The office will be closed on 25 and 26 February.

**لماذا يهم.** هو نص لوحة الإعلانات والإشعار ورسالة البريد.

**القواعد.** اختياري. الحد الأقصى 500 حرف.

## CommentAr {#News.CommentAr}
<!-- alias: loc:CommentAr, dom:Announcement_CommentAr -->

**ما هو.** نص الإعلان بالعربية.

**مثال.** سيُغلق المكتب يومي 25 و26 فبراير.

**القواعد.** اختياري. الحد الأقصى 500 حرف.

## DocumentHtml {#News.DocumentHtml}
<!-- alias: loc:DocumentHtml, dom:Announcement_DocumentHtml -->

**ما هو.** الإعلان الكامل بتنسيقه.

**لماذا يهم.** يظهر نصه في اللوحة إذا كان التعليق الإنجليزي فارغاً.

**القواعد.** اختياري.
