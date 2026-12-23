import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { appModuleAnimation } from '@shared/animations/routerTransition';
import { AppComponentBase } from '@shared/common/app-component-base';
import { AbsenceViolationRulesServiceProxy, CreateOrEditSimpleLookupDto } from '@shared/service-proxies/service-proxies';
import { finalize } from 'rxjs/operators';
import { SubHeaderComponent } from '@app/shared/common/sub-header/sub-header.component';
import { BusyIfDirective } from '@shared/utils/busy-if.directive';
import { ButtonBusyDirective } from '@shared/utils/button-busy.directive';
import { ValidationMessagesComponent } from '@shared/utils/validation-messages.component';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { AbsenceViolationRuleDetailsTabComponent } from './absence-violation-rule-details-tab.component';
import { AbsenceViolationRuleExceptionsTabComponent } from './absence-violation-rule-exceptions-tab.component';
import { NameArFromNameEnDirective } from '@shared/utils/name-ar-from-name-en.directive';

interface AbsenceViolationRuleTab {
    /** Goes in the URL fragment (`/absence-violation-rules/12#exceptions`), so a refresh keeps the tab. */
    id: string;
    labelKey: string;
    permission: string;
}

/** The two child lists of a rule, in LHRMS order: Detail, then Exception. */
const ABSENCE_VIOLATION_RULE_TABS: AbsenceViolationRuleTab[] = [
    { id: 'details', labelKey: 'Detail', permission: 'Pages.PayrollManagement.AbsenceViolationRuleDetails' },
    { id: 'exceptions', labelKey: 'Exception', permission: 'Pages.PayrollManagement.AbsenceViolationRuleExceptions' },
];

/**
 * One absence violation rule, laid out as in LHRMS: Code, Name En and Name Ar, with its escalation steps (Detail)
 * and per-employee exclusions (Exception) as tabs below. Only the active tab's grid is built.
 */
@Component({
    templateUrl: './absence-violation-rule-detail.component.html',
    styleUrl: '../absence-deduction-rules/absence-deduction-rule-detail/absence-deduction-rule-detail.component.css',
    animations: [appModuleAnimation()],
    imports: [
        NameArFromNameEnDirective,
        SubHeaderComponent,
        BusyIfDirective,
        ButtonBusyDirective,
        FormsModule,
        ValidationMessagesComponent,
        AbsenceViolationRuleDetailsTabComponent,
        AbsenceViolationRuleExceptionsTabComponent,
        LocalizePipe,
    ],
})
export class AbsenceViolationRuleDetailComponent extends AppComponentBase implements OnInit {
    private _route = inject(ActivatedRoute);
    private _router = inject(Router);
    private _absenceViolationRulesService = inject(AbsenceViolationRulesServiceProxy);

    readonly ruleId = signal<number | undefined>(undefined);
    readonly rule = signal<CreateOrEditSimpleLookupDto>(new CreateOrEditSimpleLookupDto());
    readonly loaded = signal<boolean>(false);
    readonly loading = signal<boolean>(false);
    readonly saving = signal<boolean>(false);

    /** The page opens read-only; only a user with the Edit permission is offered the Edit button. */
    readonly editing = signal<boolean>(false);

    /** The rule as last loaded or saved, so Cancel can put back whatever was typed since. */
    private _saved: CreateOrEditSimpleLookupDto | undefined;

    /** Code and name as last loaded or saved, so the title does not change while the name is being typed. */
    readonly savedCode = signal<string>('');
    readonly savedName = signal<string>('');

    readonly title = computed(() =>
        this.savedCode()
            ? `${this.savedCode()} - ${this.savedName()}`
            : this.savedName() || this.l('AbsenceViolationRules')
    );

    readonly canEdit = this.permission.isGranted('Pages.PayrollManagement.AbsenceViolationRules.Edit');

    readonly tabs = ABSENCE_VIOLATION_RULE_TABS.filter((tab) => this.permission.isGranted(tab.permission));
    readonly activeTabId = signal<string | undefined>(this.tabs[0]?.id);

    ngOnInit(): void {
        this._route.paramMap.subscribe((params) => {
            const id = Number(params.get('id'));
            if (id) {
                this.ruleId.set(id);
                this.loadRule(id);
            }
        });

        // Browser back/forward and a refresh both land on the tab named in the fragment.
        this._route.fragment.subscribe((fragment) => {
            const requested = this.tabs.find((tab) => tab.id === fragment);
            this.activeTabId.set((requested ?? this.tabs[0])?.id);
        });
    }

    loadRule(id: number): void {
        this.loading.set(true);
        this._absenceViolationRulesService
            .getForEdit(id)
            .pipe(finalize(() => this.loading.set(false)))
            .subscribe((result) => {
                this.rule.set(result);
                this._saved = this.copy(result);
                this.editing.set(this.canEdit && this._route.snapshot.queryParamMap.get('edit') === 'true');
                this.dropEditParam();
                this.setSavedTitle(result);
                this.loaded.set(true);
            });
    }

    selectTab(tab: AbsenceViolationRuleTab): void {
        if (this.activeTabId() === tab.id) {
            return;
        }

        this.activeTabId.set(tab.id);
        // replaceUrl: switching tabs on one record is not a separate place for the back button to visit.
        this._router.navigate([], { relativeTo: this._route, fragment: tab.id, replaceUrl: true });
    }

    updateField(field: keyof CreateOrEditSimpleLookupDto, value: any): void {
        const next = this.copy(this.rule());
        (next as any)[field] = value;
        this.rule.set(next);
    }

    save(): void {
        if (!this.canEdit) {
            return;
        }

        this.saving.set(true);
        this._absenceViolationRulesService
            .createOrEdit(this.rule())
            .pipe(finalize(() => this.saving.set(false)))
            .subscribe(() => {
                this.setSavedTitle(this.rule());
                this._saved = this.copy(this.rule());
                this.editing.set(false);
                this.notify.info(this.l('SavedSuccessfully'));
            });
    }

    goBack(): void {
        this._router.navigate(['/app/admin/absence-violation-rules']);
    }

    startEditing(): void {
        if (this.canEdit) {
            this.editing.set(true);
        }
    }

    /** Throws away unsaved changes and goes back to viewing. */
    cancelEditing(): void {
        if (this._saved) {
            this.rule.set(this.copy(this._saved));
        }
        this.editing.set(false);
    }

    /**
     * The list's Edit action opens this page with ?edit=true. Taken off once read, so a refresh or a shared link
     * opens the record for viewing again rather than straight into editing.
     */
    private dropEditParam(): void {
        if (this._route.snapshot.queryParamMap.has('edit')) {
            this._router.navigate([], {
                relativeTo: this._route,
                queryParams: { edit: null },
                queryParamsHandling: 'merge',
                preserveFragment: true,
                replaceUrl: true,
            });
        }
    }

    /** A detached copy: the form writes into the object it is given, and the saved version must not follow it. */
    private copy(value: CreateOrEditSimpleLookupDto): CreateOrEditSimpleLookupDto {
        return CreateOrEditSimpleLookupDto.fromJS(value.toJSON());
    }

    private setSavedTitle(rule: CreateOrEditSimpleLookupDto): void {
        this.savedCode.set(rule?.code ?? '');
        this.savedName.set(rule?.nameEn ?? '');
    }
}
