import { Component } from '@angular/core';

/**
 * An empty page. A list is refreshed after an Excel import by stepping here and straight back, which makes
 * the router build the list component again -- the button sits in <sub-header> and has no other way to ask
 * an arbitrary list to reload. The address bar never shows this route (skipLocationChange).
 */
@Component({ template: '' })
export class ReloadComponent {}
