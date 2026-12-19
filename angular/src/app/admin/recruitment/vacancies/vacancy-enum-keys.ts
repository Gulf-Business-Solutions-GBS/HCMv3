import { VacancyEmploymentType, VacancyStatus } from '@shared/service-proxies/service-proxies';

/** Vacancy statuses with their localization keys, in legacy order (legacy value 2, NotFilled, was retired). */
export const VACANCY_STATUS_OPTIONS: { value: VacancyStatus; key: string }[] = [
    { value: VacancyStatus.Open, key: 'VacancyStatus_Open' },
    { value: VacancyStatus.Filled, key: 'VacancyStatus_Filled' },
    { value: VacancyStatus.OnHold, key: 'VacancyStatus_OnHold' },
    { value: VacancyStatus.Dropped, key: 'VacancyStatus_Dropped' },
];

export const VACANCY_EMPLOYMENT_TYPE_OPTIONS: { value: VacancyEmploymentType; key: string }[] = [
    { value: VacancyEmploymentType.FullTime, key: 'VacancyEmploymentType_FullTime' },
    { value: VacancyEmploymentType.PartTime, key: 'VacancyEmploymentType_PartTime' },
];

/** Localization key of a vacancy status; empty for a value that is not a status. */
export function vacancyStatusKey(value: VacancyStatus | undefined | null): string {
    return VACANCY_STATUS_OPTIONS.find((o) => o.value === value)?.key ?? '';
}

/** Localization key of a vacancy employment type; empty for a value that is not one. */
export function vacancyEmploymentTypeKey(value: VacancyEmploymentType | undefined | null): string {
    return VACANCY_EMPLOYMENT_TYPE_OPTIONS.find((o) => o.value === value)?.key ?? '';
}
