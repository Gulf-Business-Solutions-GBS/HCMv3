import { DateTime } from 'luxon';
import { LuxonFormatPipe } from './luxon-format.pipe';
import { setTenantDateFormats } from './tenant-date-format';

describe('LuxonFormatPipe', () => {
    const pipe = new LuxonFormatPipe();
    const day = DateTime.fromObject({ year: 2026, month: 3, day: 5, hour: 14, minute: 7, second: 9 });

    afterEach(() => setTenantDateFormats(null));

    it('shows a named format the way General Settings says', () => {
        setTenantDateFormats({ dateDisplayFormat: '{0:yyyy.MM.dd}', timeDisplayFormat: '{0:hh\\:mm tt}' });

        expect(pipe.transform(day, 'date')).toBe('2026.03.05');
        expect(pipe.transform(day, 'time')).toBe('02:07 PM');
        expect(pipe.transform(day, 'dateTime')).toBe('2026.03.05 02:07 PM');
        expect(pipe.transform(day, 'dateTimeSeconds')).toBe('2026.03.05 02:07:09 PM');
    });

    it('uses dd/MM/yyyy and HH:mm when nothing is set', () => {
        expect(pipe.transform(day, 'date')).toBe('05/03/2026');
        expect(pipe.transform(day, 'dateTime')).toBe('05/03/2026 14:07');
    });

    it('still takes a fixed Luxon format, whatever the settings', () => {
        setTenantDateFormats({ dateDisplayFormat: '{0:yyyy.MM.dd}' });

        expect(pipe.transform(day, 'yyyy-MM')).toBe('2026-03');
        expect(pipe.transform(day, 'yyyy')).toBe('2026');
    });

    it('takes a JS date and an ISO text as well as a Luxon date', () => {
        expect(pipe.transform(new Date(2026, 2, 5), 'date')).toBe('05/03/2026');
        expect(pipe.transform('2026-03-05', 'date')).toBe('05/03/2026');
    });

    it('shows nothing for no date', () => {
        expect(pipe.transform(null, 'date')).toBe('');
        expect(pipe.transform(undefined, 'date')).toBe('');
        expect(pipe.transform(DateTime.invalid('test'), 'date')).toBe('');
    });
});
