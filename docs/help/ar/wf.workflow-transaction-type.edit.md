---
helpId: wf.workflow-transaction-type.edit
lang: ar
title: أنواع معاملات سير العمل — إنشاء / تحرير
entity: HCMv3.Workflow.WorkflowTransactionType
surfaces:
  - angular/src/app/admin/workflow/workflow-transaction-types/create-or-edit-workflow-transaction-type-modal.component.html
audience: [admin]
permissions: []
---

## Overview

نوع من الطلبات أو إدخالات الموارد البشرية، مثل الإجازة أو القرض. تحدد هنا ما إذا كان يتطلب اعتماداً، وسلسلة الاعتماد التي يتبعها، وما إذا كان يظهر للموظفين في الخدمة الذاتية.

## DisplayOrder {#WorkflowTransactionType.DisplayOrder}
<!-- alias: loc:DisplayOrder, dom:WorkflowTransactionType_DisplayOrder -->

**ما هو.** ترتيب هذه المعاملة بين مربعات الصفحة الرئيسية للخدمة الذاتية وفي جدول إعداد سير العمل. يظهر الرقم الأصغر أولاً، وعند تساوي الأرقام يكون الترتيب حسب الرمز.

**مثال.** 10

**لماذا يهم.** لا يغيّر ترتيب القائمة الجانبية للخدمة الذاتية، فتقسيمها ثابت.

**القواعد.** اختياري. رقم صحيح.

## DefaultRequestMaster {#WorkflowTransactionType.DefaultRequestMasterId}
<!-- alias: loc:DefaultRequestMaster, dom:WorkflowTransactionType_DefaultRequestMasterId -->

**ما هو.** سلسلة الاعتماد التي يتبعها الطلب عندما لا تحدد القواعد أدناه أو قواعد التوجيه أو مجموعة سير العمل سلسلة أكثر تحديداً.

**مثال.** المدير ثم الموارد البشرية

**لماذا يهم.** عند تفعيل دورة الاعتماد لا يمكن حفظ السجل بدونها.

**القواعد.** اختياري. يُختار من قائمة الطلبات الأساسية.

## EssRoute {#WorkflowTransactionType.EssRoute}
<!-- alias: loc:EssRoute, dom:WorkflowTransactionType_EssRoute -->

**ما هو.** عنوان صفحة الخدمة الذاتية التي تفتحها هذه المعاملة، سواء من مربعها في الصفحة الرئيسية أو من شاشة طلباتي.

**مثال.** /app/main/ess/my-leaves

**لماذا يهم.** إلزامي عند تفعيل الخدمة الذاتية. العنوان الخاطئ يعرض للموظفين مربعاً لا يفتح أي صفحة.

**القواعد.** اختياري. الحد الأقصى 256 حرفاً.

## EssPermissionName {#WorkflowTransactionType.EssPermissionName}
<!-- alias: loc:EssPermissionName, dom:WorkflowTransactionType_EssPermissionName -->

**ما هو.** الصلاحية التي يجب أن يملكها الموظف كي تُعرض عليه هذه المعاملة في الخدمة الذاتية. اتركها فارغة لعدم إضافة شرط.

**لماذا يهم.** لا يتم التحقق من الاسم عند الحفظ. إذا كُتب خطأً فلن يملكه أحد وتختفي المعاملة من الخدمة الذاتية.

**القواعد.** اختياري. الحد الأقصى 256 حرفاً.

## IconClass {#WorkflowTransactionType.IconClass}
<!-- alias: loc:IconClass, dom:WorkflowTransactionType_IconClass -->

**ما هو.** اسم نمط الأيقونة التي تظهر على مربع الخدمة الذاتية وبجانب الطلب في شاشة طلباتي.

**مثال.** flaticon-file-2

**لماذا يهم.** إذا تُرك فارغاً يستخدم المربع أيقونة مستند عادية.

**القواعد.** اختياري. الحد الأقصى 128 حرفاً.

## SubTypeSource {#WorkflowTransactionType.SubTypeSource}
<!-- alias: loc:SubTypeSource, dom:WorkflowTransactionType_SubTypeSource -->

**ما هو.** القائمة الرئيسية التي تأخذ منها المعاملة أنواعها الفرعية، مثل أنواع الإجازات لطلب الإجازة. وهي مصدر خيارات النوع الفرعي في القواعد أدناه وفي بنود مجموعة سير العمل.

**مثال.** AbsenceType

**لماذا يهم.** تركها فارغة يعني أن المعاملة بلا أنواع فرعية فلا يمكن استخدامها في القواعد. وتغييرها يمسح النوع الفرعي من جميع القواعد أدناه.

**القواعد.** اختياري. الحد الأقصى 128 حرفاً.

## Active {#WorkflowTransactionType.IsActive}
<!-- alias: loc:Active, dom:WorkflowTransactionType_IsActive -->

**ما هو.** يحدد ما إذا كانت هذه المعاملة مستخدمة.

**لماذا يهم.** إيقافها يزيل المعاملة من الخدمة الذاتية ومن خيارات مجموعة سير العمل، وتصبح إدخالات الموارد البشرية نافذة بدون اعتماد. وقد يتعذر رفض الطلبات المعلقة أو إعادتها، لذا يُستحسن إنهاؤها أولاً.

**القواعد.** نعم أو لا.

## WorkflowEnabled {#WorkflowTransactionType.IsWorkflowEnabled}
<!-- alias: loc:WorkflowEnabled, dom:WorkflowTransactionType_IsWorkflowEnabled -->

**ما هو.** عند التفعيل: تُحفظ السجلات التي تدخلها الموارد البشرية كمسودة وتمر بدورة الاعتماد. عند الإيقاف: تصبح نافذة فور حفظها.

**لماذا يهم.** تعديل سجل معتمد عن طريق طلب يتطلب تفعيل هذا الخيار أيضاً. أما السجلات المستوردة فلا تمر بالاعتماد إطلاقاً.

**القواعد.** نعم أو لا.

## AllowDirectEntry {#WorkflowTransactionType.AllowDirectEntry}
<!-- alias: loc:AllowDirectEntry, dom:WorkflowTransactionType_AllowDirectEntry -->

**ما هو.** يسمح لمستخدمي الموارد البشرية الذين يملكون صلاحية التسجيل بدون اعتماد بإدخال هذه المعاملة نهائياً دون المرور بسلسلة الاعتماد. يظهر فقط عند تفعيل دورة الاعتماد.

**لماذا يهم.** لا يحصل هذا السجل على رقم طلب، ويبيّن سجل الحركات أنه سُجّل مباشرة.

**القواعد.** نعم أو لا.

## EssEnabled {#WorkflowTransactionType.IsEssEnabled}
<!-- alias: loc:EssEnabled, dom:WorkflowTransactionType_IsEssEnabled -->

**ما هو.** يحدد ما إذا كان الموظفون يرون هذه المعاملة في الخدمة الذاتية، كمربع في الصفحة الرئيسية وفي القائمة الجانبية.

**لماذا يهم.** قد يحتاج الموظفون المسجلون دخولهم إلى إعادة تحميل الصفحة لرؤية التغيير.

**القواعد.** نعم أو لا.

## SubType {#WorkflowTransactionTypeRule.RequestSubTypeId}
<!-- alias: loc:SubType -->

**ما هو.** النوع الفرعي الذي تنطبق عليه هذه القاعدة. تركه فارغاً يعني أي نوع فرعي.

**مثال.** إجازة مرضية

**لماذا يهم.** القاعدة التي تحدد الإجراء والنوع الفرعي معاً تُطبق أولاً، ثم التي تحدد الإجراء فقط، ثم التي تحدد النوع الفرعي فقط.

## Action {#WorkflowTransactionTypeRule.RequestAction}
<!-- alias: loc:Action -->

**ما هو.** المطلوب في الطلب: سجل جديد، أو تعديل سجل قائم أو إلغاؤه أو العودة منه. تُعرض فقط الإجراءات التي تدعمها المعاملة. تركه فارغاً يعني أي إجراء.

**مثال.** إلغاء

**لماذا يهم.** لا تُقبل قاعدتان بالنوع الفرعي والإجراء نفسيهما.

## ApprovalChain {#WorkflowTransactionTypeRule.RequestMasterId}
<!-- alias: loc:ApprovalChain -->

**ما هو.** سلسلة الاعتماد التي تتبعها الطلبات المطابقة لهذه القاعدة.

**لماذا يهم.** تُطبق عادةً قواعد التوجيه ومجموعة سير العمل الخاصة بالموظف قبل هذه القواعد، وتُستخدم السلسلة الافتراضية أخيراً.
