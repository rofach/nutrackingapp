import { Component, inject } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { ActivatedRoute, RouterLink } from '@angular/router';

@Component({
  selector: 'app-section-placeholder',
  imports: [MatIconModule, RouterLink],
  template: `
    <section
      class="mx-auto max-w-[680px] rounded-2xl border border-[var(--nf-border)] bg-[var(--nf-surface)] p-8 text-center"
      aria-labelledby="placeholder-heading"
    >
      <div
        class="mx-auto mb-4 flex h-14 w-14 items-center justify-center rounded-2xl bg-emerald-50 text-[var(--nf-primary)]"
      >
        <mat-icon fontSet="material-symbols-outlined" aria-hidden="true">{{ icon }}</mat-icon>
      </div>
      <h1 id="placeholder-heading" class="m-0 text-[22px] font-bold text-[var(--nf-text)]">
        {{ title }}
      </h1>
      <p class="mt-2 mb-6 text-[14px] leading-relaxed text-[var(--nf-text-secondary)]">
        {{ description }}
      </p>
      <a
        routerLink="/products"
        class="inline-flex h-10 items-center justify-center rounded-[10px] bg-[var(--nf-primary)] px-5 text-[14px] font-medium text-white no-underline transition-colors hover:bg-[var(--nf-primary-hover)]"
      >
        Перейти до каталогу продуктів
      </a>
    </section>
  `,
})
export class SectionPlaceholder {
  private readonly route = inject(ActivatedRoute);

  protected readonly title = String(this.route.snapshot.data['title'] ?? 'Розділ у розробці');
  protected readonly icon = String(this.route.snapshot.data['icon'] ?? 'construction');
  protected readonly description = String(
    this.route.snapshot.data['description'] ??
      'Цей розділ буде наповнено у наступних задачах спринту.',
  );
}
