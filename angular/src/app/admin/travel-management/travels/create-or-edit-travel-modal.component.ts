import { Component, computed, inject, OnDestroy, output, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    CalculateTravelPerDiemInput,
    CreateOrEditTravelDetailCostDto,
    CreateOrEditTravelDetailDto,
    CreateOrEditTravelDto,
    CurrenciesServiceProxy,
    CurrencyDto,
    EmployeeDto,
    EmployeesServiceProxy,
    ExpenseTypesServiceProxy,
    GetAllCurrenciesInput,
    GetAllEmployeesInput,
    GetAllSimpleLookupsInput,
    GetAllTravelTypesInput,
    HotelsServiceProxy,
    SimpleLookupDto,
    TravelAirlinesServiceProxy,
    TravelApplicantLookupDto,
    TravelDestinationsServiceProxy,
    TravelTypeDto,
    TravelTypesServiceProxy,
    TravelsServiceProxy,
} from '@shared/service-proxies/service-proxies';
import { ModalDirective } from 'ngx-bootstrap/modal';
import { finalize } from 'rxjs/operators';
import { Subscription } from 'rxjs';
import { AppBsModalDirective } from '@shared/common/appBsModal/app-bs-modal.directive';
import { FormsModule } from '@angular/forms';
import { DecimalPipe } from '@angular/common';
import { ValidationMessagesComponent } from '@shared/utils/validation-messages.component';
import { ButtonBusyDirective } from '@shared/utils/button-busy.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { DateTime } from 'luxon';
import { DateInputDirective } from '@shared/common/dates/date-input.directive';

/** A cost line of a leg being edited; the key identifies it on screen, as a new line has no id yet. */
interface TravelCostRow {
    key: number;
    id?: number;
    expenseTypeId?: number;
    currencyId?: number;
    amount?: number | null;
    comments?: string;
}

/** A leg (legacy Travel Detail) being edited; the key identifies it on screen, as a new leg has no id yet. */
interface TravelLegRow {
    key: number;
    id?: number;
    departureId?: number;
    arrivalId?: number;
    departureDate?: DateTime;
    /** HH:mm as typed; anchored to the departure date when the leg is posted. */
    departureTime: string;
    arrivalDate?: DateTime;
    /** HH:mm as typed; anchored to the arrival date when the leg is posted. */
    arrivalTime: string;
    hotelId?: number;
    travelAirlineId?: number;
    nightStay: boolean;
    /** Typed by the user, never derived from the dates (legacy TravelDetail.TotalNights). */
    totalNights?: number | null;
    perDiemPayPercentage?: number | null;
    isVisaRequired: boolean;
    visaComments?: string;
    isHotelRequired: boolean;
    hotelComments?: string;
    anyOtherExpense: boolean;
    otherComments?: string;
    comments?: string;
    /** Read-only, worked out by the server (legacy TravelDetail.PerDiemRate / PerDiemAmount). */
    perDiemRate: number;
    perDiemAmount: number;
    costs: TravelCostRow[];
}

/**
 * Travel with its legs and their cost lines, edited and saved together as in the LHRMS Travel detail view
 * (Code / Employee / Travel Type on the left, Start / End Date / Total Travel Cost on the right, the Travel
 * Detail grid below, each leg carrying its own Travel Detail Cost grid).
 */
@Component({
    selector: 'createOrEditTravelModal',
    templateUrl: './create-or-edit-travel-modal.component.html',
    imports: [
        DateInputDirective,
        AppBsModalDirective,
        FormsModule,
        ValidationMessagesComponent,
        ButtonBusyDirective,
        LocalizePipe,
        DecimalPipe,
    ],
})
export class CreateOrEditTravelModalComponent extends AppComponentBase implements OnDestroy {
    private _service = inject(TravelsServiceProxy);
    private _employeesService = inject(EmployeesServiceProxy);
    private _travelTypesService = inject(TravelTypesServiceProxy);
    private _travelDestinationsService = inject(TravelDestinationsServiceProxy);
    private _hotelsService = inject(HotelsServiceProxy);
    private _travelAirlinesService = inject(TravelAirlinesServiceProxy);
    private _expenseTypesService = inject(ExpenseTypesServiceProxy);
    private _currenciesService = inject(CurrenciesServiceProxy);

    readonly modal = viewChild<ModalDirective>('createOrEditModal');
    readonly modalSave = output<void>();

    readonly active = signal<boolean>(false);
    readonly saving = signal<boolean>(false);
    readonly record = signal<CreateOrEditTravelDto>(new CreateOrEditTravelDto());
    readonly employees = signal<EmployeeDto[]>([]);
    readonly applicants = signal<TravelApplicantLookupDto[]>([]);

    /**
     * Who the trip is for (legacy Travel.Employee / Travel.Applicant). Exactly one is sent; the server refuses
     * neither or both. An applicant's trip is recorded directly rather than sent for approval.
     */
    readonly partyType = signal<'employee' | 'applicant'>('employee');
    readonly travelTypes = signal<TravelTypeDto[]>([]);
    readonly destinations = signal<SimpleLookupDto[]>([]);
    readonly hotels = signal<SimpleLookupDto[]>([]);
    readonly travelAirlines = signal<SimpleLookupDto[]>([]);
    readonly expenseTypes = signal<SimpleLookupDto[]>([]);
    readonly currencies = signal<CurrencyDto[]>([]);

    readonly legs = signal<TravelLegRow[]>([]);

    /** The leg open in the editor under the grid, if any. */
    readonly editingKey = signal<number | null>(null);
    readonly editingLeg = computed(() => this.legs().find((leg) => leg.key === this.editingKey()));
    readonly editingLegInvalid = computed(() => {
        const leg = this.editingLeg();
        return !!leg && this.legInvalid(leg);
    });

    /** Per-diem lookups still on their way; drives the spinner beside the legs heading. */
    readonly pendingPerDiemCalls = signal<number>(0);

    /**
     * Legacy Travel.TotalTravelCost as it will stand after saving: the sum of the legs' totals. The server
     * works out the stored figure itself; this is the same sum shown while typing.
     */
    readonly totalTravelCost = computed(() =>
        this.round3(this.legs().reduce((sum, leg) => sum + this.legTotal(leg), 0))
    );

    readonly endDateBeforeStartDate = computed(() => {
        const record = this.record();
        return (
            !!record.startDate?.isValid &&
            !!record.endDate?.isValid &&
            record.endDate.startOf('day') < record.startDate.startOf('day')
        );
    });

    /** An employee's new trip is sent for approval, and a trip with nowhere to go cannot be approved. */
    readonly legRequired = computed(
        () => !this.record().id && this.partyType() === 'employee' && this.legs().length === 0
    );

    readonly hasInvalidLeg = computed(() => this.legs().some((leg) => this.legInvalid(leg)));

    readonly canSave = computed(() => !this.endDateBeforeStartDate() && !this.legRequired() && !this.hasInvalidLeg());

    private _nextKey = 1;
    private _perDiemTimers = new Map<number, ReturnType<typeof setTimeout>>();
    private _perDiemSubscriptions = new Map<number, Subscription>();

    ngOnDestroy(): void {
        this.cancelPerDiemCalls();
    }

    show(id?: number): void {
        this.active.set(true);
        this.legs.set([]);
        this.editingKey.set(null);
        this.cancelPerDiemCalls();

        this._employeesService
            .getAll(
                new GetAllEmployeesInput({ maxResultCount: 1000, skipCount: 0, sorting: undefined, filter: undefined })
            )
            .subscribe((result) => this.employees.set(result.items));

        this._service.getApplicantsForLookup().subscribe((result) => this.applicants.set(result.items));

        this._travelTypesService
            .getAll(
                new GetAllTravelTypesInput({
                    maxResultCount: 1000,
                    skipCount: 0,
                    sorting: undefined,
                    filter: undefined,
                })
            )
            .subscribe((result) => this.travelTypes.set(result.items));

        this._travelDestinationsService
            .getAll(this.allLookups())
            .subscribe((result) => this.destinations.set(result.items));

        this._hotelsService.getAll(this.allLookups()).subscribe((result) => this.hotels.set(result.items));

        this._travelAirlinesService
            .getAll(this.allLookups())
            .subscribe((result) => this.travelAirlines.set(result.items));

        this._expenseTypesService.getAll(this.allLookups()).subscribe((result) => this.expenseTypes.set(result.items));

        this._currenciesService
            .getAll(
                new GetAllCurrenciesInput({ maxResultCount: 1000, skipCount: 0, sorting: undefined, filter: undefined })
            )
            .subscribe((result) => this.currencies.set(result.items));

        if (!id) {
            // Legacy Travel.AfterConstruction: both dates start at today.
            const today = DateTime.local().startOf('day');
            const record = new CreateOrEditTravelDto();
            record.startDate = today;
            record.endDate = today;
            this.record.set(record);
            this.partyType.set('employee');
            this.modal().show();
        } else {
            this._service.getTravelForEdit(id).subscribe((result) => {
                const record = result.travel;
                this.legs.set((record.travelDetails ?? []).map((detail) => this.toLegRow(detail)));
                this.record.set(record);
                this.partyType.set(record.applicantId ? 'applicant' : 'employee');
                this.modal().show();
            });
        }
    }

    onShown(): void {
        document.getElementById('Travel_EmployeeId')?.focus();
    }

    employeeLabel(employee: EmployeeDto): string {
        return `${employee.code} - ${employee.fullNameEn}`;
    }

    applicantLabel(applicant: TravelApplicantLookupDto): string {
        return `${applicant.code} - ${applicant.fullNameEn}`;
    }

    currencyLabel(currency: CurrencyDto): string {
        return currency.code || currency.nameEn;
    }

    destinationName(id?: number): string {
        return this.destinations().find((item) => item.id === id)?.nameEn ?? '';
    }

    airlineName(id?: number): string {
        return this.travelAirlines().find((item) => item.id === id)?.nameEn ?? '';
    }

    /** Switching clears the other side, so the record never carries both. */
    setPartyType(type: 'employee' | 'applicant'): void {
        this.partyType.set(type);
        this.updateField(type === 'employee' ? 'applicantId' : 'employeeId', undefined);

        // The per diem belongs to the employee; an applicant's trip has none.
        this.recalculateAllPerDiems();
    }

    updateField(field: keyof CreateOrEditTravelDto, value: any): void {
        const current = this.record();
        (current as any)[field] = value;
        const next = new CreateOrEditTravelDto();
        Object.assign(next, current);
        this.record.set(next);

        if (field === 'employeeId') {
            // The rate depends on the employee's group and sub group, so every leg is looked up again.
            this.recalculateAllPerDiems();
        }
    }

    updateDateField(field: keyof CreateOrEditTravelDto, value: string): void {
        const current = this.record();
        (current as any)[field] = value ? DateTime.fromISO(value) : (undefined as any);
        const next = new CreateOrEditTravelDto();
        Object.assign(next, current);
        this.record.set(next);
    }

    // ------------------------------------------------------------------ legs

    addLeg(): void {
        if (this.editingLegInvalid()) {
            return;
        }

        const key = this._nextKey++;
        this.legs.update((legs) => [
            ...legs,
            {
                key,
                departureTime: '',
                arrivalTime: '',
                nightStay: false,
                totalNights: 0,
                // Legacy TravelDetail.AfterConstruction: Per Diem Pay (%) starts at 100.
                perDiemPayPercentage: 100,
                isVisaRequired: false,
                isHotelRequired: false,
                anyOtherExpense: false,
                perDiemRate: 0,
                perDiemAmount: 0,
                costs: [],
            },
        ]);
        this.editingKey.set(key);
        setTimeout(() => document.getElementById('TravelLeg_DepartureId')?.focus());
    }

    editLeg(key: number): void {
        if (this.editingLegInvalid() && this.editingKey() !== key) {
            return;
        }

        this.editingKey.set(key);
        setTimeout(() => document.getElementById('TravelLeg_DepartureId')?.focus());
    }

    closeLegEditor(): void {
        if (this.editingLegInvalid()) {
            return;
        }

        this.editingKey.set(null);
    }

    /** Legacy rule: a leg that still has cost lines is not deleted; the cost lines are removed first. */
    removeLeg(key: number): void {
        const leg = this.legs().find((item) => item.key === key);
        if (!leg) {
            return;
        }

        if (leg.costs.length > 0) {
            this.message.warn(this.l('DeleteTravelDetailCostsFirst'));
            return;
        }

        this.cancelPerDiemCall(key);
        this.legs.update((legs) => legs.filter((item) => item.key !== key));
        if (this.editingKey() === key) {
            this.editingKey.set(null);
        }
    }

    /** `recalculate` is set by the fields the per diem depends on: departure, arrival and total nights. */
    updateLeg(key: number, changes: Partial<TravelLegRow>, recalculate = false): void {
        this.legs.update((legs) => legs.map((leg) => (leg.key === key ? { ...leg, ...changes } : leg)));

        if (recalculate) {
            this.schedulePerDiem(key);
        }
    }

    updateLegDate(key: number, field: 'departureDate' | 'arrivalDate', value: string): void {
        const date = value ? DateTime.fromISO(value) : undefined;
        if (field === 'departureDate') {
            // The per-diem rate is the one in force on the departure date.
            this.updateLeg(key, { departureDate: date }, true);
        } else {
            this.updateLeg(key, { arrivalDate: date });
        }
    }

    arrivalBeforeDeparture(leg: TravelLegRow): boolean {
        return (
            !!leg.departureDate?.isValid &&
            !!leg.arrivalDate?.isValid &&
            leg.arrivalDate.startOf('day') < leg.departureDate.startOf('day')
        );
    }

    /**
     * Whether the leg can be posted as it stands. The open leg's fields show their own messages; this is what
     * keeps Save, and leaving the editor, off until they are put right.
     */
    legInvalid(leg: TravelLegRow): boolean {
        const nights = leg.totalNights;
        const percentage = leg.perDiemPayPercentage;

        return (
            !leg.departureId ||
            !leg.arrivalId ||
            !leg.departureDate?.isValid ||
            !leg.arrivalDate?.isValid ||
            this.arrivalBeforeDeparture(leg) ||
            !this.isNumber(nights) ||
            !Number.isInteger(Number(nights)) ||
            Number(nights) < 0 ||
            !this.isNumber(percentage) ||
            Number(percentage) < 0 ||
            Number(percentage) > 100 ||
            leg.costs.some((cost) => !cost.expenseTypeId || !this.isNumber(cost.amount) || Number(cost.amount) < 0)
        );
    }

    /**
     * Legacy TravelDetail.TotalAmount: the sum of the leg's cost lines. A leg that has not been saved yet gets
     * its "PerDiem Expense" line from the server on save, so its per-diem amount is counted here already.
     */
    legTotal(leg: TravelLegRow): number {
        const costs = leg.costs.reduce((sum, cost) => sum + (Number(cost.amount) || 0), 0);
        const perDiemLineStillToCome = !leg.id && !leg.costs.some((cost) => !!cost.id);

        return this.round3(costs + (perDiemLineStillToCome ? Number(leg.perDiemAmount) || 0 : 0));
    }

    // ------------------------------------------------------------------ cost lines

    addCost(legKey: number): void {
        const cost: TravelCostRow = { key: this._nextKey++, amount: 0 };
        this.legs.update((legs) =>
            legs.map((leg) => (leg.key === legKey ? { ...leg, costs: [...leg.costs, cost] } : leg))
        );
    }

    updateCost(legKey: number, costKey: number, changes: Partial<TravelCostRow>): void {
        this.legs.update((legs) =>
            legs.map((leg) =>
                leg.key === legKey
                    ? {
                          ...leg,
                          costs: leg.costs.map((cost) => (cost.key === costKey ? { ...cost, ...changes } : cost)),
                      }
                    : leg
            )
        );
    }

    removeCost(legKey: number, costKey: number): void {
        this.legs.update((legs) =>
            legs.map((leg) =>
                leg.key === legKey ? { ...leg, costs: leg.costs.filter((cost) => cost.key !== costKey) } : leg
            )
        );
    }

    // ------------------------------------------------------------------ save / close

    save(): void {
        if (this.saving() || !this.canSave()) {
            return;
        }

        const input = new CreateOrEditTravelDto();
        Object.assign(input, this.record());

        // The posted list is the trip's complete set of legs, and each leg's list its complete set of cost lines.
        input.travelDetails = this.legs().map((leg) => this.toLegDto(leg, input.id));

        this.saving.set(true);
        this._service
            .createOrEdit(input)
            .pipe(finalize(() => this.saving.set(false)))
            .subscribe(() => {
                this.notify.info(this.l('SavedSuccessfully'));
                this.close();
                this.modalSave.emit();
            });
    }

    close(): void {
        this.cancelPerDiemCalls();
        this.editingKey.set(null);
        this.active.set(false);
        this.modal().hide();
    }

    // ------------------------------------------------------------------ per diem

    private recalculateAllPerDiems(): void {
        this.legs().forEach((leg) => this.schedulePerDiem(leg.key));
    }

    /** Asked of the server once typing settles; a newer change to the same leg replaces the one waiting. */
    private schedulePerDiem(key: number): void {
        clearTimeout(this._perDiemTimers.get(key));
        this._perDiemTimers.set(
            key,
            setTimeout(() => this.calculatePerDiem(key), 300)
        );
    }

    private calculatePerDiem(key: number): void {
        this._perDiemTimers.delete(key);

        // An answer still on its way was for the leg as it used to be; dropping it keeps it from overwriting
        // the one asked for now.
        this._perDiemSubscriptions.get(key)?.unsubscribe();
        this._perDiemSubscriptions.delete(key);

        const leg = this.legs().find((item) => item.key === key);
        if (!leg) {
            return;
        }

        if (!leg.departureId || !leg.arrivalId || !leg.departureDate?.isValid) {
            this.updateLeg(key, { perDiemRate: 0, perDiemAmount: 0 });
            return;
        }

        const input = new CalculateTravelPerDiemInput();
        input.employeeId = this.partyType() === 'employee' ? this.record().employeeId : undefined;
        input.departureId = leg.departureId;
        input.arrivalId = leg.arrivalId;
        input.departureDate = leg.departureDate;
        input.totalNights = this.wholeNights(leg.totalNights);
        input.perDiemPayPercentage = this.isNumber(leg.perDiemPayPercentage) ? Number(leg.perDiemPayPercentage) : 100;

        this.pendingPerDiemCalls.update((count) => count + 1);
        const subscription = this._service
            .calculatePerDiem(input)
            .pipe(finalize(() => this.pendingPerDiemCalls.update((count) => Math.max(0, count - 1))))
            .subscribe((result) => {
                this.updateLeg(key, {
                    perDiemRate: result.perDiemRate ?? 0,
                    perDiemAmount: result.perDiemAmount ?? 0,
                });
            });
        this._perDiemSubscriptions.set(key, subscription);
    }

    private cancelPerDiemCall(key: number): void {
        clearTimeout(this._perDiemTimers.get(key));
        this._perDiemTimers.delete(key);
        this._perDiemSubscriptions.get(key)?.unsubscribe();
        this._perDiemSubscriptions.delete(key);
    }

    private cancelPerDiemCalls(): void {
        this._perDiemTimers.forEach((timer) => clearTimeout(timer));
        this._perDiemTimers.clear();
        this._perDiemSubscriptions.forEach((subscription) => subscription.unsubscribe());
        this._perDiemSubscriptions.clear();
    }

    // ------------------------------------------------------------------ mapping

    private toLegRow(detail: CreateOrEditTravelDetailDto): TravelLegRow {
        return {
            key: this._nextKey++,
            id: detail.id,
            departureId: detail.departureId,
            arrivalId: detail.arrivalId,
            departureDate: detail.departureDate,
            departureTime: detail.departureTime?.isValid ? detail.departureTime.toFormat('HH:mm') : '',
            arrivalDate: detail.arrivalDate,
            arrivalTime: detail.arrivalTime?.isValid ? detail.arrivalTime.toFormat('HH:mm') : '',
            hotelId: detail.hotelId,
            travelAirlineId: detail.travelAirlineId,
            nightStay: !!detail.nightStay,
            totalNights: detail.totalNights ?? 0,
            perDiemPayPercentage: detail.perDiemPayPercentage ?? 100,
            isVisaRequired: !!detail.isVisaRequired,
            visaComments: detail.visaComments,
            isHotelRequired: !!detail.isHotelRequired,
            hotelComments: detail.hotelComments,
            anyOtherExpense: !!detail.anyOtherExpense,
            otherComments: detail.otherComments,
            comments: detail.comments,
            perDiemRate: detail.perDiemRate ?? 0,
            perDiemAmount: detail.perDiemAmount ?? 0,
            costs: (detail.travelDetailCosts ?? []).map((cost) => ({
                key: this._nextKey++,
                id: cost.id,
                expenseTypeId: cost.expenseTypeId,
                currencyId: cost.currencyId,
                amount: cost.amount,
                comments: cost.comments,
            })),
        };
    }

    /**
     * Real DTO instances, so toJSON() serialises the nested lists. The parent ids are placeholders for a new
     * row (the server takes them from the graph, never from the client), and the read-only Per Diem Rate /
     * Per Diem Amount / Total Amount are not posted: the server works them out itself.
     */
    private toLegDto(leg: TravelLegRow, travelId?: number): CreateOrEditTravelDetailDto {
        const dto = new CreateOrEditTravelDetailDto();
        dto.id = leg.id;
        dto.travelId = travelId ?? 0;
        dto.departureId = leg.departureId;
        dto.arrivalId = leg.arrivalId;
        dto.departureDate = leg.departureDate;
        dto.departureTime = this.timeOn(leg.departureDate, leg.departureTime);
        dto.arrivalDate = leg.arrivalDate;
        dto.arrivalTime = this.timeOn(leg.arrivalDate, leg.arrivalTime);
        dto.hotelId = leg.hotelId;
        dto.travelAirlineId = leg.travelAirlineId;
        dto.nightStay = leg.nightStay;
        dto.totalNights = this.wholeNights(leg.totalNights);
        dto.perDiemPayPercentage = Number(leg.perDiemPayPercentage);
        dto.isVisaRequired = leg.isVisaRequired;
        dto.visaComments = leg.visaComments;
        dto.isHotelRequired = leg.isHotelRequired;
        dto.hotelComments = leg.hotelComments;
        dto.anyOtherExpense = leg.anyOtherExpense;
        dto.otherComments = leg.otherComments;
        dto.comments = leg.comments;
        dto.travelDetailCosts = leg.costs.map((cost) => {
            const costDto = new CreateOrEditTravelDetailCostDto();
            costDto.id = cost.id;
            costDto.travelDetailId = leg.id ?? 0;
            costDto.expenseTypeId = cost.expenseTypeId;
            costDto.currencyId = cost.currencyId;
            costDto.amount = this.round3(Number(cost.amount) || 0);
            costDto.comments = cost.comments;
            return costDto;
        });

        return dto;
    }

    /**
     * The time fields are their own columns on the server but travel as full timestamps, so each is anchored
     * to the date it belongs to. A leg with no time typed is posted as midnight of that date.
     */
    private timeOn(date: DateTime | undefined, time: string): DateTime {
        if (!date?.isValid) {
            return undefined as any;
        }

        return DateTime.fromFormat(`${date.toFormat('yyyy-MM-dd')} ${time || '00:00'}`, 'yyyy-MM-dd HH:mm');
    }

    private allLookups(): GetAllSimpleLookupsInput {
        return new GetAllSimpleLookupsInput({
            maxResultCount: 1000,
            skipCount: 0,
            sorting: undefined,
            filter: undefined,
        });
    }

    private wholeNights(value: number | null | undefined): number {
        return Math.max(0, Math.trunc(Number(value) || 0));
    }

    private isNumber(value: number | null | undefined): boolean {
        return value !== null && value !== undefined && (value as any) !== '' && !Number.isNaN(Number(value));
    }

    private round3(value: number): number {
        return Math.round((value + Number.EPSILON) * 1000) / 1000;
    }
}
