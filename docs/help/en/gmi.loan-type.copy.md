---
helpId: gmi.loan-type.copy
lang: en
title: Copy Loan Type
surfaces:
  - angular/src/app/admin/general-master-info/loan-types/copy-loan-type-modal.component.html
audience: [admin]
permissions: []
---

## Overview

Creates a new loan type from an existing one, with the same settings and detail lines.

## NameEn {#gmi.loan-type.copy.name-en}
<!-- alias: dom:CopyLoanType_NameEn -->

**What it is.** The English name of the new loan type. Its settings and detail lines are copied from the original, and it gets its own code.

## NameAr {#gmi.loan-type.copy.name-ar}
<!-- alias: dom:CopyLoanType_NameAr -->

**What it is.** The Arabic name of the new loan type.

## WageTypeForCopy {#gmi.loan-type.copy.wage-type}
<!-- alias: dom:CopyLoanType_WageType_Link, dom:CopyLoanType_WageType_CopyAndCreate -->

**What it is.** Whether the copied loan type shares the original's wage type or gets a new one. Shown only when the original has a wage type.

**Why it matters.** A new wage type starts with the same settings, including its security roles, and gets its own code. The detail lines keep their original wage types either way.

## NewWageTypeName {#gmi.loan-type.copy.wage-type-name}
<!-- alias: dom:CopyLoanType_WageTypeName -->

**What it is.** The name of the wage type to create, used for both languages. Shown and required only when a new wage type is being created.

**Example.** Car Loan Deduction

**Why it matters.** If the original wage type has an arrear wage type, that is copied too, with "Arrear" added to this name.
