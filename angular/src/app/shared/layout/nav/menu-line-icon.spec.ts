import { MENU_LINE_ICON_KEYS, menuLineIcon } from './menu-line-icon';
import { MenuLineIconPipe } from './menu-line-icon.pipe';

describe('menuLineIcon', () => {
    it('gives the line icon that stands for a menu icon', () => {
        expect(menuLineIcon('flaticon-home')).toBe('pi pi-home');
        expect(menuLineIcon('flaticon-list-3')).toBe('pi pi-list');
        expect(menuLineIcon('flaticon-coins')).toBe('pi pi-wallet');
        expect(menuLineIcon('flaticon2-world')).toBe('pi pi-globe');
    });

    it('takes no notice of spaces around the class', () => {
        expect(menuLineIcon(' flaticon-user ')).toBe('pi pi-user');
    });

    it('leaves an icon it has no line icon for as it is', () => {
        expect(menuLineIcon('fa fa-star')).toBe('fa fa-star');
        expect(menuLineIcon('pi pi-home')).toBe('pi pi-home');
        expect(menuLineIcon('flaticon-something-new')).toBe('flaticon-something-new');
    });

    it('gives nothing for no icon', () => {
        expect(menuLineIcon('')).toBe('');
        expect(menuLineIcon(null)).toBe('');
        expect(menuLineIcon(undefined)).toBe('');
    });

    it('draws every icon in the one line style', () => {
        for (const key of MENU_LINE_ICON_KEYS) {
            expect(menuLineIcon(key)).toMatch(/^pi pi-[a-z-]+$/);
        }
    });
});

describe('MenuLineIconPipe', () => {
    it('is the same translation, for a template', () => {
        const pipe = new MenuLineIconPipe();

        expect(pipe.transform('flaticon-suitcase')).toBe('pi pi-briefcase');
        expect(pipe.transform('fa fa-star')).toBe('fa fa-star');
    });
});
