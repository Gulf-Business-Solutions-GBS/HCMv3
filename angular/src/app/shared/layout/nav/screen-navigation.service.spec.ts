import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import {
    MyScreenShortcutsServiceProxy,
    ScreenDto,
    ScreensServiceProxy,
    ScreenUsageDto,
} from '@shared/service-proxies/service-proxies';
import { ScreenNavigationService } from './screen-navigation.service';

function screen(screenKey: string): ScreenDto {
    const dto = new ScreenDto();
    dto.screenKey = screenKey;
    dto.route = '/app/admin/' + screenKey.toLowerCase();
    return dto;
}

function usage(screenKey: string, isFavorite: boolean): ScreenUsageDto {
    const dto = new ScreenUsageDto();
    dto.screenKey = screenKey;
    dto.isFavorite = isFavorite;
    dto.visitCount = 3;
    return dto;
}

describe('ScreenNavigationService favourites', () => {
    let service: ScreenNavigationService;
    let shortcuts: jasmine.SpyObj<MyScreenShortcutsServiceProxy>;

    beforeEach(() => {
        shortcuts = jasmine.createSpyObj<MyScreenShortcutsServiceProxy>('MyScreenShortcutsServiceProxy', ['setFavorite', 'recordVisit']);
        shortcuts.setFavorite.and.returnValue(of(undefined));

        TestBed.configureTestingModule({
            providers: [
                { provide: ScreensServiceProxy, useValue: {} },
                { provide: MyScreenShortcutsServiceProxy, useValue: shortcuts },
            ],
        });

        service = TestBed.inject(ScreenNavigationService);
        service.screens.set([screen('Employees'), screen('Users')]);
        // What the server sends to somebody who has starred Users only: Employees is there as most visited.
        service.favorites.set([usage('Employees', false), usage('Users', true)]);
    });

    it('should show a starred screen as a favourite', () => {
        expect(service.isFavorite('Users')).toBeTrue();
    });

    it('should not show a most-visited screen as a favourite', () => {
        expect(service.isFavorite('Employees')).toBeFalse();
    });

    it('should star a most-visited screen on the first click', () => {
        service.toggleFavorite(screen('Employees'));

        expect(service.isFavorite('Employees')).toBeTrue();
        expect(shortcuts.setFavorite.calls.mostRecent().args[0].isFavorite).toBeTrue();
    });

    it('should list a most-visited screen once after it is starred', () => {
        service.toggleFavorite(screen('Employees'));

        expect(service.pinnedScreens().map((s) => s.screenKey)).toEqual(['Users', 'Employees']);
        expect(service.favorites().filter((f) => f.screenKey === 'Employees').length).toBe(1);
    });

    it('should remove the star from a starred screen', () => {
        service.toggleFavorite(screen('Users'));

        expect(service.isFavorite('Users')).toBeFalse();
        expect(shortcuts.setFavorite.calls.mostRecent().args[0].isFavorite).toBeFalse();
    });
});
