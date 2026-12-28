import { TestBed } from '@angular/core/testing';
import { MenuItem } from 'primeng/api';
import { RowActionsComponent } from './row-actions.component';
import { hasMoreRowActions, pickDirectRowActions } from './row-actions';

describe('pickDirectRowActions', () => {
    const edit: MenuItem = { label: 'Edit', icon: 'pi pi-pencil' };
    const history: MenuItem = { label: 'Workflow History', icon: 'pi pi-history' };
    const view: MenuItem = { label: 'View', icon: 'pi pi-eye' };
    const remove: MenuItem = { label: 'Delete', icon: 'pi pi-trash' };

    const labels = (items: MenuItem[]): string[] => pickDirectRowActions(items).map((item) => item.label);

    it('offers Edit as the only icon, wherever the screen lists it', () => {
        expect(labels([history, edit, remove])).toEqual(['Edit']);
        expect(labels([view, history, edit])).toEqual(['Edit']);
    });

    it('offers no icon for a row that cannot be edited', () => {
        expect(labels([history, view, remove])).toEqual([]);
        expect(labels([remove])).toEqual([]);
    });

    it('leaves out a hidden Edit, a separator and an Edit that is a sub-menu', () => {
        const items: MenuItem[] = [
            { label: 'Hidden', icon: 'pi pi-pencil', visible: false },
            { separator: true },
            { label: 'Group', icon: 'pi pi-pencil', items: [view] },
            { label: 'No icon' },
            history,
        ];

        expect(labels(items)).toEqual([]);
    });

    it('keeps a disabled Edit, so the row looks the same whether or not it applies', () => {
        expect(labels([{ ...edit, disabled: true }])).toEqual(['Edit']);
    });

    it('copes with no menu at all', () => {
        expect(pickDirectRowActions(undefined)).toEqual([]);
        expect(pickDirectRowActions(null)).toEqual([]);
        expect(pickDirectRowActions([])).toEqual([]);
    });
});

describe('hasMoreRowActions', () => {
    const edit: MenuItem = { label: 'Edit', icon: 'pi pi-pencil' };
    const remove: MenuItem = { label: 'Delete', icon: 'pi pi-trash' };

    it('is false when Edit is all the row can do', () => {
        expect(hasMoreRowActions([edit])).toBeFalse();
    });

    it('is true when the row has anything besides Edit', () => {
        expect(hasMoreRowActions([edit, remove])).toBeTrue();
        expect(hasMoreRowActions([edit, { label: 'View', icon: 'pi pi-eye' }])).toBeTrue();
        expect(hasMoreRowActions([remove])).toBeTrue();
    });

    it('is false for a row with nothing to do', () => {
        expect(hasMoreRowActions([])).toBeFalse();
        expect(hasMoreRowActions([{ label: 'Hidden', icon: 'pi pi-eye', visible: false }])).toBeFalse();
    });
});

describe('RowActionsComponent', () => {
    function build(items: MenuItem[]): RowActionsComponent {
        TestBed.configureTestingModule({});
        TestBed.overrideComponent(RowActionsComponent, { set: { template: '', imports: [] } });

        const fixture = TestBed.createComponent(RowActionsComponent);
        fixture.componentRef.setInput('items', items);

        return fixture.componentInstance;
    }

    it('runs the command of the action that was clicked, with the click', () => {
        const command = jasmine.createSpy('command');
        const item: MenuItem = { label: 'Edit', icon: 'pi pi-pencil', command };
        const click = new Event('click');

        build([item]).run(item, click);

        expect(command).toHaveBeenCalledOnceWith({ originalEvent: click, item });
    });

    it('does not run a disabled action', () => {
        const command = jasmine.createSpy('command');
        const item: MenuItem = { label: 'Edit', icon: 'pi pi-pencil', disabled: true, command };

        build([item]).run(item, new Event('click'));

        expect(command).not.toHaveBeenCalled();
    });

    it('offers the icons and More that the menu calls for', () => {
        const rowActions = build([
            { label: 'Delete', icon: 'pi pi-trash' },
            { label: 'Edit', icon: 'pi pi-pencil' },
        ]);

        expect(rowActions.direct().map((item) => item.label)).toEqual(['Edit']);
        expect(rowActions.hasMore()).toBeTrue();
    });
});
