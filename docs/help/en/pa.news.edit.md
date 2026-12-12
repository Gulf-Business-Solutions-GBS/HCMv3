---
helpId: pa.news.edit
lang: en
title: Announcements — Create / Edit
entity: HCMv3.PersonnelAdministration.News
surfaces:
  - angular/src/app/admin/personnel-administration/announcements/create-or-edit-announcement-modal.component.html
audience: [admin]
permissions: [Pages.PersonnelAdministration.News.Create, Pages.PersonnelAdministration.News.Edit]
---

## Overview

A company announcement for employees.

Employees see an announcement on their self-service dashboard between the issue date and the expiry date, if they belong to the chosen organization unit or to a unit below it. Notifications and emails are sent once, by the daily notification job, while the announcement is in that period.

## AnnouncementType {#News.NewsTypeId}
<!-- alias: loc:AnnouncementType, dom:Announcement_NewsTypeId -->

**What it is.** The kind of announcement.

**Example.** General

**Rules.** Required. Chosen from Announcement Types.

## OrganizationUnitType {#News.OrganizationUnitTypeId}
<!-- alias: loc:OrganizationUnitType, dom:Announcement_OrganizationUnitTypeId -->

**What it is.** The level of the organization the announcement is for.

**Example.** Department

**Why it matters.** Decides which units can be chosen under Organization Unit.

**Rules.** Required.

## AnnouncementTitle {#News.Title}
<!-- alias: loc:AnnouncementTitle, dom:Announcement_Title -->

**What it is.** The announcement title in English.

**Example.** Office closed for National Day

**Why it matters.** Used as the subject of the email.

**Rules.** Required. Maximum 256 characters.

## TitleAr {#News.TitleAr}
<!-- alias: loc:TitleAr, dom:Announcement_TitleAr -->

**What it is.** The announcement title in Arabic.

**Example.** إغلاق المكتب بمناسبة العيد الوطني

**Rules.** Optional. Maximum 256 characters.

## OrganizationUnit {#News.OrganizationUnitId}
<!-- alias: loc:OrganizationUnit, dom:Announcement_OrganizationUnitId -->

**What it is.** The unit the announcement is for.

**Example.** Finance

**Why it matters.** Everyone in the unit and in the units below it receives it. Choose the company itself to reach everyone.

**Rules.** Required. Must be of the chosen organization unit type.

## IssueDate {#News.IssueDate}
<!-- alias: loc:IssueDate, dom:Announcement_IssueDate -->

**What it is.** The date the announcement starts showing.

**Example.** 20 Feb 2027

**Why it matters.** Cannot be after the expiry date.

**Rules.** Required. Starts as today.

## SendEmail {#News.SendEmail}
<!-- alias: loc:SendEmail, dom:Announcement_SendEmail -->

**What it is.** Whether to email the recipients.

**Why it matters.** Sent once, to employees with an email address on their record.

**Rules.** Yes or no.

## ExpiryDate {#News.ExpiryDate}
<!-- alias: loc:ExpiryDate, dom:Announcement_ExpiryDate -->

**What it is.** The date the announcement stops showing.

**Example.** 27 Feb 2027

**Rules.** Required. Starts as 31 Dec 9999, meaning no end.

## SendNotification {#News.SendNotification}
<!-- alias: loc:SendNotification, dom:Announcement_SendNotification -->

**What it is.** Whether to notify the recipients in the app.

**Why it matters.** Sent once. An employee's delegate is notified too.

**Rules.** Yes or no.

## CommentEn {#News.Comments}
<!-- alias: loc:CommentEn, dom:Announcement_Comments -->

**What it is.** The announcement text in English.

**Example.** The office will be closed on 25 and 26 February.

**Why it matters.** This is the text of the dashboard panel, the notification and the email.

**Rules.** Optional. Maximum 500 characters.

## CommentAr {#News.CommentAr}
<!-- alias: loc:CommentAr, dom:Announcement_CommentAr -->

**What it is.** The announcement text in Arabic.

**Example.** سيُغلق المكتب يومي 25 و26 فبراير.

**Rules.** Optional. Maximum 500 characters.

## DocumentHtml {#News.DocumentHtml}
<!-- alias: loc:DocumentHtml, dom:Announcement_DocumentHtml -->

**What it is.** The full announcement, with formatting.

**Why it matters.** Its text is shown on the dashboard when the English comment is empty.

**Rules.** Optional.
