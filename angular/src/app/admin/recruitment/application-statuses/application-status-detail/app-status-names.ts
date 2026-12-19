import { AppStatus } from '@shared/service-proxies/service-proxies';

/**
 * The application statuses in the order legacy lists them (ApplicantStatusHistoryController): the hiring
 * pipeline, not the numeric values. Mirrors AppStatusOrder.Display on the server.
 */
export const APP_STATUS_ORDER: AppStatus[] = [
    AppStatus.Applied,
    AppStatus.Shortlisted,
    AppStatus.Interviewed,
    AppStatus.Interview2,
    AppStatus.Interview3,
    AppStatus.JobOffer,
    AppStatus.OfferAccepted,
    AppStatus.OfferAcceptedNoShow,
    AppStatus.Hired,
    AppStatus.Joined,
    AppStatus.Rejected,
    AppStatus.RejectOffer,
    AppStatus.OnHold,
    AppStatus.InternalHire,
];

/** Enum member name per value, as ABP entity history may store it. */
const APP_STATUS_NAMES: Record<number, string> = {
    [AppStatus.Applied]: 'Applied',
    [AppStatus.Shortlisted]: 'Shortlisted',
    [AppStatus.Interviewed]: 'Interviewed',
    [AppStatus.Interview2]: 'Interview2',
    [AppStatus.Interview3]: 'Interview3',
    [AppStatus.JobOffer]: 'JobOffer',
    [AppStatus.OfferAccepted]: 'OfferAccepted',
    [AppStatus.OfferAcceptedNoShow]: 'OfferAcceptedNoShow',
    [AppStatus.Hired]: 'Hired',
    [AppStatus.Joined]: 'Joined',
    [AppStatus.Rejected]: 'Rejected',
    [AppStatus.RejectOffer]: 'RejectOffer',
    [AppStatus.OnHold]: 'OnHold',
    [AppStatus.InternalHire]: 'InternalHire',
};

/** Localization keys of the application statuses (legacy captions: "Interview 1", "Offer Sent", ...). */
export const APP_STATUS_KEYS: Record<number, string> = Object.fromEntries(
    Object.entries(APP_STATUS_NAMES).map(([value, name]) => [value, 'AppStatus_' + name]),
);

/** The statuses as dropdown options, in legacy order. */
export const APP_STATUS_OPTIONS: { value: AppStatus; key: string }[] = APP_STATUS_ORDER.map((value) => ({
    value,
    key: APP_STATUS_KEYS[value],
}));

/** The localization key of a status value; an unknown value is returned as text. */
export function appStatusKey(value: AppStatus | number | undefined | null): string {
    if (value === undefined || value === null) {
        return '';
    }
    return APP_STATUS_KEYS[value] ?? String(value);
}

/**
 * The status key for a value as ABP entity history stores it: the JSON of the property, so an enum arrives
 * as "3" (or "\"3\"" / a name, depending on the serializer). Unknown values are returned as they are.
 */
export function appStatusKeyFromHistoryValue(raw: string | undefined): string {
    if (raw === undefined || raw === null) {
        return '';
    }
    const value = raw.replace(/^"+|"+$/g, '').trim();
    if (value === '' || value === 'null') {
        return '';
    }
    const asNumber = Number(value);
    if (!Number.isNaN(asNumber) && APP_STATUS_KEYS[asNumber]) {
        return APP_STATUS_KEYS[asNumber];
    }
    const byName = Object.entries(APP_STATUS_NAMES).find(([, name]) => name.toLowerCase() === value.toLowerCase());
    return byName ? APP_STATUS_KEYS[Number(byName[0])] : value;
}
