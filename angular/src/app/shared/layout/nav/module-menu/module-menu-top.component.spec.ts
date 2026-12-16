import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { AppModule, ModuleNavigationService } from '../module-navigation.service';
import { ModuleMenuTopComponent } from './module-menu-top.component';

describe('ModuleMenuTopComponent', () => {
    const modules = (count: number): AppModule[] =>
        Array.from({ length: count }, (_, index) => ({ name: 'M' + (index + 1), icon: '', items: [] }));

    function build(count: number, active = 'M1'): ModuleMenuTopComponent {
        const all = modules(count);

        TestBed.configureTestingModule({
            providers: [
                {
                    provide: ModuleNavigationService,
                    useValue: { modules: signal(all), activeModule: signal(all.find((m) => m.name === active)) },
                },
            ],
        });
        TestBed.overrideComponent(ModuleMenuTopComponent, { set: { template: '', imports: [] } });

        return TestBed.createComponent(ModuleMenuTopComponent).componentInstance;
    }

    it('gives every module a tab while they fit in ten', () => {
        const menu = build(10);

        expect(menu.tabs().length).toBe(10);
        expect(menu.moreModules().length).toBe(0);
    });

    it('keeps the tenth tab for a dropdown with the rest when there are more', () => {
        const menu = build(30);

        expect(menu.tabs().length).toBe(9);
        expect(menu.moreModules().map((m) => m.name)[0]).toBe('M10');
        expect(menu.moreModules().length).toBe(21);
    });

    it('names the open module on the dropdown tab when it is in there', () => {
        expect(build(30, 'M25').activeMoreModule().name).toBe('M25');
    });

    it('leaves the dropdown tab alone when the open module has its own tab', () => {
        expect(build(30, 'M3').activeMoreModule()).toBeUndefined();
    });

    it('shows fewer tabs in a narrow window, and never more than ten', () => {
        const menu = build(30);

        menu.fitTo(650);
        expect(menu.tabs().length).toBe(5);

        menu.fitTo(3000);
        expect(menu.tabs().length).toBe(9);
    });
});
