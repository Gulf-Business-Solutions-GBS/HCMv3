---
helpId: trv.travel-detail.edit
lang: en
title: Travel Details — Create / Edit
entity: HCMv3.TravelManagement.TravelDetail
surfaces:
  - angular/src/app/admin/travel-management/travel-details/create-or-edit-travel-detail-modal.component.html
audience: [admin]
permissions: [Pages.TravelManagement.TravelDetails.Create]
---

## Overview

One leg of a trip: from where to where, when, and where the employee stays. A leg cannot be deleted while it still has costs. The form can work out the expected per diem for the leg from the per-diem rates: choose the salary profile and grade, and it multiplies the nights by the rate for this route.

## Travel {#TravelDetail.TravelId}
<!-- alias: loc:Travel, dom:TravelDetail_TravelId -->

**What it is.** The trip.

**Rules.** Required. Chosen from Travel master data.

## Departure {#TravelDetail.DepartureId}
<!-- alias: loc:Departure, dom:TravelDetail_DepartureId, dom:TravelLeg_DepartureId -->

**What it is.** Where the leg starts.

**Example.** Kuwait

**Rules.** Required. Chosen from Travel Destination master data.

## Arrival {#TravelDetail.ArrivalId}
<!-- alias: loc:Arrival, dom:TravelDetail_ArrivalId, dom:TravelLeg_ArrivalId -->

**What it is.** Where the leg ends.

**Example.** Dubai

**Rules.** Required. Chosen from Travel Destination master data.

## DepartureDate {#TravelDetail.DepartureDate}
<!-- alias: loc:DepartureDate, dom:TravelDetail_DepartureDate, dom:TravelLeg_DepartureDate -->

**What it is.** The departure date.

**Rules.** Required. Date value.

## DepartureTime {#TravelDetail.DepartureTime}
<!-- alias: loc:DepartureTime, dom:TravelDetail_DepartureTime, dom:TravelLeg_DepartureTime -->

**What it is.** The departure time.

**Example.** 09:45

**Rules.** Required. Date value.

## ArrivalDate {#TravelDetail.ArrivalDate}
<!-- alias: loc:ArrivalDate, dom:TravelDetail_ArrivalDate, dom:TravelLeg_ArrivalDate -->

**What it is.** The arrival date.

**Rules.** Required. Date value.

## ArrivalTime {#TravelDetail.ArrivalTime}
<!-- alias: loc:ArrivalTime, dom:TravelDetail_ArrivalTime, dom:TravelLeg_ArrivalTime -->

**What it is.** The arrival time.

**Example.** 09:45

**Rules.** Required. Date value.

## Hotel {#TravelDetail.HotelId}
<!-- alias: loc:Hotel, dom:TravelDetail_HotelId, dom:TravelLeg_HotelId -->

**What it is.** The hotel, if any.

**Rules.** Optional. Chosen from Hotel master data.

## TravelAirlines {#TravelDetail.TravelAirlineId}
<!-- alias: loc:TravelAirline, dom:TravelDetail_TravelAirlineId, dom:TravelLeg_TravelAirlineId -->

**What it is.** The airline, if any.

**Rules.** Optional. Chosen from Airline master data.

## TotalNights {#TravelDetail.TotalNights}
<!-- alias: loc:TotalNights, dom:TravelDetail_TotalNights, dom:TravelLeg_TotalNights -->

**What it is.** How many nights are spent at the destination. Used for the expected per diem.

**Example.** 3

**Rules.** Optional. Whole number.

## PerDiemPayPercentage {#TravelDetail.PerDiemPayPercentage}
<!-- alias: loc:PerDiemPayPercentage, dom:TravelDetail_PerDiemPayPercentage, dom:TravelLeg_PerDiemPayPercentage -->

**What it is.** The share of this leg's per diem that is to be paid, as a percentage. New legs start at 100.

**Example.** `50` -- half the per diem, for a leg where meals are provided.

**Why it matters.** It does not change the per diem itself, which is the nights times the rate. The expected per diem panel shows both the per diem and the amount to be paid at this percentage. Values below 0 or above 100 are refused. Payroll does not pay travel per diem yet, so nothing is paid from it at present.

**Rules.** Optional. Number.

## NightStay {#TravelDetail.NightStay}
<!-- alias: loc:NightStay, dom:TravelDetail_NightStay, dom:TravelLeg_NightStay -->

**What it is.** Whether the leg includes an overnight stay.

**Rules.** Yes or no.

## VisaRequired {#TravelDetail.IsVisaRequired}
<!-- alias: loc:VisaRequired, dom:TravelDetail_IsVisaRequired, dom:TravelLeg_IsVisaRequired -->

**What it is.** Marks that this leg needs a visa, and opens a box for visa notes.

**Why it matters.** For information only: it does not start a visa request or add a cost.

**Rules.** Yes or no.

## HotelRequired {#TravelDetail.IsHotelRequired}
<!-- alias: loc:HotelRequired, dom:TravelDetail_IsHotelRequired, dom:TravelLeg_IsHotelRequired -->

**What it is.** Marks that this leg needs a hotel, and opens a box for hotel notes.

**Why it matters.** For information only: nothing is booked and no cost is added.

**Rules.** Yes or no.

## AnyOtherExpense {#TravelDetail.AnyOtherExpense}
<!-- alias: loc:AnyOtherExpense, dom:TravelDetail_AnyOtherExpense, dom:TravelLeg_AnyOtherExpense -->

**What it is.** Marks that other expenses are expected on this leg, and opens a box to describe them.

**Why it matters.** For information only. To count an expense in the total, add it as a cost line.

**Rules.** Yes or no.

## PerDiemRate {#TravelDetail.PerDiemRate}
<!-- alias: loc:PerDiemRate, dom:TravelDetail_PerDiemRate, dom:TravelLeg_PerDiemRate -->

**What it is.** The daily allowance for this route, found from the destination and the employee's salary profile and grade on the departure date.

**Example.** 25.000

**Why it matters.** Zero means no matching Travel Per Diem line exists, or the trip is for an applicant.

## PerDiemAmount {#TravelDetail.PerDiemAmount}
<!-- alias: loc:PerDiemAmount, dom:TravelDetail_PerDiemAmount, dom:TravelLeg_PerDiemAmount -->

**What it is.** The full daily allowance for the leg: Total Nights times the rate.

**Example.** 4 x 25.000 = 100.000

**Why it matters.** A new leg gets a cost line for this amount. Changing the leg later does not update that line, so correct it yourself.

## PerDiemPayAmount {#TravelDetail.PerDiemPayAmount}
<!-- alias: loc:PerDiemPayAmount, dom:TravelDetail_PerDiemPayAmount, dom:TravelLeg_PerDiemPayAmount -->

**What it is.** The part of the daily allowance paid with salary: Per Diem Amount times the pay percentage.

**Example.** 100.000 at 50% = 50.000

**Why it matters.** Payroll works it out again in the month the trip starts, for trips in effect.

## TotalAmount {#TravelDetail.TotalAmount}
<!-- alias: loc:TotalAmount, dom:TravelDetail_TotalAmount, dom:TravelLeg_TotalAmount -->

**What it is.** The sum of this leg's cost lines. The trip's total adds up its legs.

**Example.** 430.000

**Rules.** Optional. Number.
