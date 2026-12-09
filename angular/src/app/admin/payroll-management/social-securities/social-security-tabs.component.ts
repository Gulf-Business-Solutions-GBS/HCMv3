import { Component, computed, effect, inject, input, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    GetAllSocialSecurityDetailsInput,
    GetAllSocialSecurityEducationAllowancesInput,
    GetAllSocialSecurityMaritalAllowancesInput,
    SocialSecurityDetailDto,
    SocialSecurityDetailsServiceProxy,
    SocialSecurityEducationAllowanceDto,
    SocialSecurityEducationAllowancesServiceProxy,
    SocialSecurityMaritalAllowanceDto,
    SocialSecurityMaritalAllowancesServiceProxy,
} from '@shared/service-proxies/service-proxies';
import { TableModule } from 'primeng/table';
import { Observable } from 'rxjs';
import { finalize } from 'rxjs/operators';
import { BusyIfDirective } from '@shared/utils/busy-if.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { PermissionPipe } from '@shared/common/pipes/permission.pipe';
import { CreateOrEditSocialSecurityDetailModalComponent } from '../social-security-details/create-or-edit-social-security-detail-modal.component';
import { CreateOrEditSocialSecurityMaritalAllowanceModalComponent } from '../social-security-marital-allowances/create-or-edit-social-security-marital-allowance-modal.component';
import { CreateOrEditSocialSecurityEducationAllowanceModalComponent } from '../social-security-education-allowances/create-or-edit-social-security-education-allowance-modal.component';

type SocialSecurityTab = 'detail' | 'marital' | 'education';

interface SocialSecurityTabInfo {
    id: SocialSecurityTab;
    labelKey: string;
    permission: string;
}

/**
 * The three tabs under a Social Security record, as on the legacy (LHRMS) Social Security form: Social Security
 * Detail, Marital Allowance and Education Allowance. Legacy showed these aggregated collections on the record's own
 * form, not as menu screens. (Legacy's fourth collection, Social Security Rule, was removed from that form's layout.)
 *
 * Must not be placed inside another form: the dialogs it opens carry forms of their own.
 */
@Component({
    selector: 'socialSecurityTabs',
    templateUrl: './social-security-tabs.component.html',
    imports: [
        BusyIfDirective,
        TableModule,
        LocalizePipe,
        PermissionPipe,
        CreateOrEditSocialSecurityDetailModalComponent,
        CreateOrEditSocialSecurityMaritalAllowanceModalComponent,
        CreateOrEditSocialSecurityEducationAllowanceModalComponent,
    ],
})
export class SocialSecurityTabsComponent extends AppComponentBase {
    private _detailsService = inject(SocialSecurityDetailsServiceProxy);
    private _maritalAllowancesService = inject(SocialSecurityMaritalAllowancesServiceProxy);
    private _educationAllowancesService = inject(SocialSecurityEducationAllowancesServiceProxy);

    readonly socialSecurityId = input<number>();

    /**
     * For a record not saved yet: saves it and gives its id, or undefined if it could not be saved. Called when
     * "Create new" is pressed in a tab of a new record, as legacy let rows be added before the record was saved.
     */
    readonly ensureSocialSecurity = input<() => Promise<number | undefined>>();

    readonly detailModal = viewChild<CreateOrEditSocialSecurityDetailModalComponent>('detailModal');
    readonly maritalModal = viewChild<CreateOrEditSocialSecurityMaritalAllowanceModalComponent>('maritalModal');
    readonly educationModal = viewChild<CreateOrEditSocialSecurityEducationAllowanceModalComponent>('educationModal');

    /** Only the tabs the user may see; each keeps the permission of the screen it used to be. */
    readonly tabs = computed<SocialSecurityTabInfo[]>(() =>
        (
            [
                {
                    id: 'detail',
                    labelKey: 'SocialSecurityDetail',
                    permission: 'Pages.PayrollManagement.SocialSecurityDetails',
                },
                {
                    id: 'marital',
                    labelKey: 'MaritalAllowance',
                    permission: 'Pages.PayrollManagement.SocialSecurityMaritalAllowances',
                },
                {
                    id: 'education',
                    labelKey: 'EducationAllowance',
                    permission: 'Pages.PayrollManagement.SocialSecurityEducationAllowances',
                },
            ] as SocialSecurityTabInfo[]
        ).filter((tab) => this.permission.isGranted(tab.permission))
    );

    readonly activeTab = signal<SocialSecurityTab | undefined>(undefined);
    readonly loading = signal<boolean>(false);

    readonly details = signal<SocialSecurityDetailDto[]>([]);
    readonly maritalAllowances = signal<SocialSecurityMaritalAllowanceDto[]>([]);
    readonly educationAllowances = signal<SocialSecurityEducationAllowanceDto[]>([]);

    constructor() {
        super();
        this.activeTab.set(this.tabs()[0]?.id);

        effect(() => {
            if (this.socialSecurityId()) {
                this.loadAll();
            } else {
                this.details.set([]);
                this.maritalAllowances.set([]);
                this.educationAllowances.set([]);
            }
        });
    }

    selectTab(tab: SocialSecurityTab): void {
        this.activeTab.set(tab);
    }

    private canSee(tab: SocialSecurityTab): boolean {
        return this.tabs().some((t) => t.id === tab);
    }

    private loadAll(): void {
        this.loadDetails();
        this.loadMaritalAllowances();
        this.loadEducationAllowances();
    }

    loadDetails(): void {
        const socialSecurityId = this.socialSecurityId();
        if (!socialSecurityId || !this.canSee('detail')) {
            return;
        }

        this.loading.set(true);
        this._detailsService
            .getAll(
                new GetAllSocialSecurityDetailsInput({
                    socialSecurityId,
                    sorting: 'MinEarnings ASC',
                    maxResultCount: 1000,
                    skipCount: 0,
                })
            )
            .pipe(finalize(() => this.loading.set(false)))
            .subscribe((result) => this.details.set(result.items));
    }

    loadMaritalAllowances(): void {
        const socialSecurityId = this.socialSecurityId();
        if (!socialSecurityId || !this.canSee('marital')) {
            return;
        }

        this._maritalAllowancesService
            .getAll(
                new GetAllSocialSecurityMaritalAllowancesInput({
                    socialSecurityId,
                    sorting: undefined,
                    maxResultCount: 1000,
                    skipCount: 0,
                })
            )
            .subscribe((result) => this.maritalAllowances.set(result.items));
    }

    loadEducationAllowances(): void {
        const socialSecurityId = this.socialSecurityId();
        if (!socialSecurityId || !this.canSee('education')) {
            return;
        }

        this._educationAllowancesService
            .getAll(
                new GetAllSocialSecurityEducationAllowancesInput({
                    socialSecurityId,
                    sorting: undefined,
                    maxResultCount: 1000,
                    skipCount: 0,
                })
            )
            .subscribe((result) => this.educationAllowances.set(result.items));
    }

    /** Adds a row in the open tab, saving a new Social Security record first so the row has a record to sit under. */
    async create(): Promise<void> {
        const socialSecurityId = this.socialSecurityId() ?? (await this.ensureSocialSecurity()?.());
        if (!socialSecurityId) {
            return;
        }

        switch (this.activeTab()) {
            case 'detail':
                this.detailModal()?.show(undefined, socialSecurityId);
                break;
            case 'marital':
                this.maritalModal()?.show(undefined, socialSecurityId);
                break;
            case 'education':
                this.educationModal()?.show(undefined, socialSecurityId);
                break;
        }
    }

    editDetail(record: SocialSecurityDetailDto): void {
        this.detailModal()?.show(record.id, this.socialSecurityId());
    }

    editMaritalAllowance(record: SocialSecurityMaritalAllowanceDto): void {
        this.maritalModal()?.show(record.id, this.socialSecurityId());
    }

    editEducationAllowance(record: SocialSecurityEducationAllowanceDto): void {
        this.educationModal()?.show(record.id, this.socialSecurityId());
    }

    deleteDetail(record: SocialSecurityDetailDto): void {
        this.confirmDelete(`${record.minEarnings} - ${record.maxEarnings}`, this._detailsService.delete(record.id), () =>
            this.loadDetails()
        );
    }

    deleteMaritalAllowance(record: SocialSecurityMaritalAllowanceDto): void {
        this.confirmDelete(
            `${record.educationBranchName} / ${record.maritalStatusName}`,
            this._maritalAllowancesService.delete(record.id),
            () => this.loadMaritalAllowances()
        );
    }

    deleteEducationAllowance(record: SocialSecurityEducationAllowanceDto): void {
        this.confirmDelete(
            `${record.educationBranchName} / ${record.educationName}`,
            this._educationAllowancesService.delete(record.id),
            () => this.loadEducationAllowances()
        );
    }

    private confirmDelete(what: string, deletion: Observable<void>, reload: () => void): void {
        this.message.confirm(this.l('SimpleLookupDeleteWarningMessage', what), this.l('AreYouSure'), (isConfirmed) => {
            if (isConfirmed) {
                deletion.subscribe(() => {
                    this.notify.success(this.l('SuccessfullyDeleted'));
                    reload();
                });
            }
        });
    }

    /** The "Create" permission of the open tab, for the Create new button. */
    readonly createPermission = computed<string | undefined>(() => {
        const tab = this.tabs().find((t) => t.id === this.activeTab());
        return tab ? `${tab.permission}.Create` : undefined;
    });
}
