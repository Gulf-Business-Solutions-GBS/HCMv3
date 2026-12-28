import { Component, ElementRef, HostListener, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { ScreenDto } from '@shared/service-proxies/service-proxies';
import { ScreenNavigationService } from '../nav/screen-navigation.service';

/**
 * The star in the header: the screens the user starred in the menu, one click away from anywhere.
 *
 * The same list as Favorites under Shortcuts on Home, read from the same service, so the two never disagree.
 * It only lists; starring and un-starring stay on the menu, where the screens are.
 */
@Component({
    selector: 'header-favorites',
    templateUrl: './header-favorites.component.html',
    styleUrl: './header-favorites.component.css',
    imports: [RouterLink, LocalizePipe],
})
export class HeaderFavoritesComponent {
    private readonly _screenNavigation = inject(ScreenNavigationService);
    private readonly _element = inject<ElementRef<HTMLElement>>(ElementRef);

    readonly isOpen = signal(false);

    readonly favorites = computed<ScreenDto[]>(() => this._screenNavigation.pinnedScreens());
    readonly showScreenCodes = computed<boolean>(() => this._screenNavigation.showScreenCodes());

    toggle(): void {
        this.isOpen.update((open) => !open);
    }

    @HostListener('document:keydown.escape')
    close(): void {
        this.isOpen.set(false);
    }

    @HostListener('document:click', ['$event'])
    closeOnOutsideClick(event: Event): void {
        if (this.isOpen() && !this._element.nativeElement.contains(event.target as Node)) {
            this.isOpen.set(false);
        }
    }
}
