import { Pipe, PipeTransform, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { ScreenDto } from '@shared/service-proxies/service-proxies';
import { ScreenNavigationService } from '../nav/screen-navigation.service';
import { HeaderFavoritesComponent } from './header-favorites.component';

@Pipe({ name: 'localize' })
class FakeLocalizePipe implements PipeTransform {
    transform(key: string): string {
        return key;
    }
}

function screen(screenKey: string, code: string): ScreenDto {
    const dto = new ScreenDto();
    dto.screenKey = screenKey;
    dto.nameKey = screenKey;
    dto.code = code;
    dto.route = '/app/admin/' + screenKey.toLowerCase();
    return dto;
}

describe('HeaderFavoritesComponent', () => {
    let fixture: ComponentFixture<HeaderFavoritesComponent>;
    const pinnedScreens = signal<ScreenDto[]>([]);
    const showScreenCodes = signal(true);

    const element = () => fixture.nativeElement as HTMLElement;
    const button = () => element().querySelector('button') as HTMLButtonElement;
    const items = () => Array.from(element().querySelectorAll<HTMLAnchorElement>('.header-favorites__item'));

    beforeEach(async () => {
        pinnedScreens.set([screen('Employees', 'SPA007'), screen('Users', 'SAD020')]);
        showScreenCodes.set(true);

        await TestBed.configureTestingModule({
            imports: [HeaderFavoritesComponent],
            providers: [provideRouter([{ path: '**', children: [] }]), { provide: ScreenNavigationService, useValue: { pinnedScreens, showScreenCodes } }],
        })
            .overrideComponent(HeaderFavoritesComponent, {
                remove: { imports: [LocalizePipe] },
                add: { imports: [FakeLocalizePipe] },
            })
            .compileComponents();

        fixture = TestBed.createComponent(HeaderFavoritesComponent);
        fixture.detectChanges();
    });

    it('should keep the list closed until the star is clicked', () => {
        expect(element().querySelector('.header-favorites')).toBeNull();
    });

    it('should list the starred screens when the star is clicked', () => {
        button().click();
        fixture.detectChanges();

        expect(items().map((a) => a.querySelector('.header-favorites__name')!.textContent)).toEqual(['Employees', 'Users']);
    });

    it('should link each screen to its route', () => {
        button().click();
        fixture.detectChanges();

        expect(items()[0].getAttribute('href')).toBe('/app/admin/employees');
    });

    it('should show the screen codes when they are switched on', () => {
        button().click();
        fixture.detectChanges();

        expect(items()[0].querySelector('.header-favorites__code')!.textContent).toBe('SPA007');
    });

    it('should leave the screen codes out when they are switched off', () => {
        showScreenCodes.set(false);
        button().click();
        fixture.detectChanges();

        expect(items()[0].querySelector('.header-favorites__code')).toBeNull();
    });

    it('should say how to add a favourite when nothing is starred', () => {
        pinnedScreens.set([]);
        button().click();
        fixture.detectChanges();

        expect(element().querySelector('.header-favorites__empty')!.textContent).toContain('QuickLinksManageHint');
    });

    it('should close when the star is clicked again', () => {
        button().click();
        button().click();
        fixture.detectChanges();

        expect(element().querySelector('.header-favorites')).toBeNull();
    });

    it('should close when a screen is chosen', () => {
        button().click();
        fixture.detectChanges();

        items()[0].click();
        fixture.detectChanges();

        expect(element().querySelector('.header-favorites')).toBeNull();
    });

    it('should close on a click elsewhere on the page', () => {
        button().click();
        fixture.detectChanges();

        document.body.click();
        fixture.detectChanges();

        expect(element().querySelector('.header-favorites')).toBeNull();
    });

    it('should close on Escape', () => {
        button().click();
        fixture.detectChanges();

        document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }));
        fixture.detectChanges();

        expect(element().querySelector('.header-favorites')).toBeNull();
    });
});
