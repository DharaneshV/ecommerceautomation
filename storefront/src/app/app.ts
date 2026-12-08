import { Component } from '@angular/core';
import { RouterLink, RouterOutlet } from '@angular/router';

@Component({ selector: 'app-root', imports: [RouterLink, RouterOutlet], template: '<nav aria-label="Main"><a routerLink="/">Overview</a> <a routerLink="/categories">Categories</a> <a routerLink="/products">Products</a></nav><router-outlet />' })
export class App {}
