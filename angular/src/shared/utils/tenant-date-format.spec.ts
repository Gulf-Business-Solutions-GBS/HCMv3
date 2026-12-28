import { DateTime } from 'luxon';
import {
    autoSeparateDate,
    dotNetFormatToLuxon,
    formatEditDate,
    formatTenantDate,
    luxonFormatToPrimeNg,
    parseEditDate,
    resolveTenantDateFormat,
    setTenantDateFormats,
    tenantDateFormats,
    toDateTime,
} from './tenant-date-format';

describe('dotNetFormatToLuxon', () => {
    it('takes the format out of a display format written as {0:...}', () => {
        expect(dotNetFormatToLuxon('{0:dd/MM/yyyy}', 'x')).toBe('dd/MM/yyyy');
        expect(dotNetFormatToLuxon(' {0:dd-MMM-yyyy} ', 'x')).toBe('dd-MMM-yyyy');
    });

    it('keeps an edit mask as it is', () => {
        expect(dotNetFormatToLuxon('dd/MM/yyyy', 'x')).toBe('dd/MM/yyyy');
        expect(dotNetFormatToLuxon('MM/dd/yyyy', 'x')).toBe('MM/dd/yyyy');
        expect(dotNetFormatToLuxon('yyyy-MM-dd', 'x')).toBe('yyyy-MM-dd');
    });

    it('drops the backslash legacy puts before the colon of a time', () => {
        expect(dotNetFormatToLuxon('{0:HH\\:mm}', 'x')).toBe('HH:mm');
    });

    it('translates the letters that differ between .NET and Luxon', () => {
        expect(dotNetFormatToLuxon('hh:mm tt', 'x')).toBe('hh:mm a');
        expect(dotNetFormatToLuxon('dddd, dd MMMM yyyy', 'x')).toBe('cccc, dd MMMM yyyy');
        expect(dotNetFormatToLuxon('ddd dd/MM/yy', 'x')).toBe('ccc dd/MM/yy');
    });

    it('falls back when the setting is blank or not a usable format', () => {
        expect(dotNetFormatToLuxon('', 'dd/MM/yyyy')).toBe('dd/MM/yyyy');
        expect(dotNetFormatToLuxon(null, 'dd/MM/yyyy')).toBe('dd/MM/yyyy');
        expect(dotNetFormatToLuxon(undefined, 'dd/MM/yyyy')).toBe('dd/MM/yyyy');
        expect(dotNetFormatToLuxon('d', 'dd/MM/yyyy')).toBe('dd/MM/yyyy');
        expect(dotNetFormatToLuxon('{0:}', 'dd/MM/yyyy')).toBe('dd/MM/yyyy');
        expect(dotNetFormatToLuxon('--/--', 'dd/MM/yyyy')).toBe('dd/MM/yyyy');
        expect(dotNetFormatToLuxon('dd/QQ/yyyy', 'dd/MM/yyyy')).toBe('dd/MM/yyyy');
    });
});

describe('luxonFormatToPrimeNg', () => {
    it('spells a date format the way the calendar component does', () => {
        expect(luxonFormatToPrimeNg('dd/MM/yyyy')).toBe('dd/mm/yy');
        expect(luxonFormatToPrimeNg('MM/dd/yyyy')).toBe('mm/dd/yy');
        expect(luxonFormatToPrimeNg('yyyy-MM-dd')).toBe('yy-mm-dd');
        expect(luxonFormatToPrimeNg('dd-MMM-yyyy')).toBe('dd-M-yy');
        expect(luxonFormatToPrimeNg('d MMMM yy')).toBe('d MM y');
    });
});

describe('tenant date formats', () => {
    const day = DateTime.fromObject({ year: 2026, month: 3, day: 5, hour: 14, minute: 7, second: 9 });

    afterEach(() => setTenantDateFormats(null));

    it('uses the legacy defaults until a tenant is known', () => {
        setTenantDateFormats(undefined);

        expect(tenantDateFormats()).toEqual({
            dateEdit: 'dd/MM/yyyy',
            dateDisplay: 'dd/MM/yyyy',
            timeEdit: 'HH:mm',
            timeDisplay: 'HH:mm',
        });
    });

    it('shows a date in the Date Display Format of General Settings', () => {
        setTenantDateFormats({ dateDisplayFormat: '{0:yyyy-MM-dd}', dateEditMask: 'MM/dd/yyyy' });

        expect(formatTenantDate(day)).toBe('2026-03-05');
        expect(tenantDateFormats().dateEdit).toBe('MM/dd/yyyy');
    });

    it('builds date and time from the two display formats', () => {
        setTenantDateFormats({ dateDisplayFormat: '{0:dd-MM-yyyy}', timeDisplayFormat: '{0:HH\\:mm}' });

        expect(formatTenantDate(day, 'dateTime')).toBe('05-03-2026 14:07');
        expect(formatTenantDate(day, 'time')).toBe('14:07');
    });

    it('adds the seconds a time format leaves out, and keeps AM/PM last', () => {
        setTenantDateFormats({ timeDisplayFormat: '{0:HH\\:mm}' });
        expect(resolveTenantDateFormat('dateTimeSeconds')).toBe('dd/MM/yyyy HH:mm:ss');

        setTenantDateFormats({ timeDisplayFormat: '{0:hh\\:mm tt}' });
        expect(resolveTenantDateFormat('dateTimeSeconds')).toBe('dd/MM/yyyy hh:mm:ss a');

        setTenantDateFormats({ timeDisplayFormat: '{0:HH\\:mm\\:ss}' });
        expect(resolveTenantDateFormat('dateTimeSeconds')).toBe('dd/MM/yyyy HH:mm:ss');
    });

    it('shows nothing for no date', () => {
        expect(formatTenantDate(null)).toBe('');
        expect(formatTenantDate(undefined)).toBe('');
        expect(formatTenantDate('')).toBe('');
        expect(formatTenantDate('not a date')).toBe('');
    });
});

describe('toDateTime', () => {
    it('takes a Luxon date, a JS date and an ISO text', () => {
        const luxon = DateTime.fromObject({ year: 2026, month: 3, day: 5 });

        expect(toDateTime(luxon)).toBe(luxon);
        expect(toDateTime(new Date(2026, 2, 5)).toISODate()).toBe('2026-03-05');
        expect(toDateTime('2026-03-05').toISODate()).toBe('2026-03-05');
    });

    it('gives null for anything that is not a date', () => {
        expect(toDateTime(null)).toBeNull();
        expect(toDateTime('')).toBeNull();
        expect(toDateTime('05/03/2026')).toBeNull();
        expect(toDateTime({})).toBeNull();
        expect(toDateTime(DateTime.invalid('test'))).toBeNull();
    });
});

describe('typing a date', () => {
    it('shows a stored date in the mask', () => {
        expect(formatEditDate('2026-03-05', 'dd/MM/yyyy')).toBe('05/03/2026');
        expect(formatEditDate('2026-03-05', 'MM/dd/yyyy')).toBe('03/05/2026');
        expect(formatEditDate('2026-03-05', 'dd-MMM-yyyy')).toBe('05-Mar-2026');
        expect(formatEditDate('2026-03-05T00:00:00', 'dd/MM/yyyy')).toBe('05/03/2026');
    });

    it('shows nothing for no date', () => {
        expect(formatEditDate('', 'dd/MM/yyyy')).toBe('');
        expect(formatEditDate(null, 'dd/MM/yyyy')).toBe('');
        expect(formatEditDate('garbage', 'dd/MM/yyyy')).toBe('');
    });

    it('reads what was typed in the mask back as yyyy-MM-dd', () => {
        expect(parseEditDate('05/03/2026', 'dd/MM/yyyy')).toBe('2026-03-05');
        expect(parseEditDate('03/05/2026', 'MM/dd/yyyy')).toBe('2026-03-05');
        expect(parseEditDate('2026-03-05', 'yyyy-MM-dd')).toBe('2026-03-05');
        expect(parseEditDate('05-Mar-2026', 'dd-MMM-yyyy')).toBe('2026-03-05');
        expect(parseEditDate(' 05/03/2026 ', 'dd/MM/yyyy')).toBe('2026-03-05');
    });

    it('accepts a day or month typed without its leading zero', () => {
        expect(parseEditDate('5/3/2026', 'dd/MM/yyyy')).toBe('2026-03-05');
    });

    it('gives nothing while the text is not a date', () => {
        expect(parseEditDate('', 'dd/MM/yyyy')).toBe('');
        expect(parseEditDate(null, 'dd/MM/yyyy')).toBe('');
        expect(parseEditDate('05/03', 'dd/MM/yyyy')).toBe('');
        expect(parseEditDate('05/03/20', 'dd/MM/yyyy')).toBe('');
        expect(parseEditDate('31/02/2026', 'dd/MM/yyyy')).toBe('');
        expect(parseEditDate('05/13/2026', 'dd/MM/yyyy')).toBe('');
        expect(parseEditDate('abc', 'dd/MM/yyyy')).toBe('');
    });

    it('puts the separators in while digits are typed', () => {
        expect(autoSeparateDate('0', 'dd/MM/yyyy')).toBe('0');
        expect(autoSeparateDate('05', 'dd/MM/yyyy')).toBe('05/');
        expect(autoSeparateDate('05/0', 'dd/MM/yyyy')).toBe('05/0');
        expect(autoSeparateDate('05/03', 'dd/MM/yyyy')).toBe('05/03/');
        expect(autoSeparateDate('05032026', 'dd/MM/yyyy')).toBe('05/03/2026');
        expect(autoSeparateDate('20260305', 'yyyy-MM-dd')).toBe('2026-03-05');
        expect(autoSeparateDate('05032026', 'dd.MM.yyyy')).toBe('05.03.2026');
    });

    it('leaves a complete date as it is, and drops digits past the end', () => {
        expect(autoSeparateDate('05/03/2026', 'dd/MM/yyyy')).toBe('05/03/2026');
        expect(autoSeparateDate('05/03/20261', 'dd/MM/yyyy')).toBe('05/03/2026');
    });

    it('lets a separator typed by hand end a short day or month', () => {
        expect(autoSeparateDate('5/', 'dd/MM/yyyy')).toBe('5/');
        expect(autoSeparateDate('5/3/2026', 'dd/MM/yyyy')).toBe('5/3/2026');
        expect(autoSeparateDate('5-3-2026', 'dd/MM/yyyy')).toBe('5/3/2026');
    });

    it('does not touch a mask with a month name', () => {
        expect(autoSeparateDate('05-Ma', 'dd-MMM-yyyy')).toBe('05-Ma');
    });
});
