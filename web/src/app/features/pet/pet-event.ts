import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { HlmButtonImports } from '@spartan-ng/helm/button';
import { PetStore, stageOf } from './pet-store';
import { PetView } from './pet-view';
import { toSpecies } from './pet-art';

/**
 * Поздравление с праздничным событием (например, Новый год): один раз показывает питомца в подарке и предлагает
 * сразу его надеть. Что событие идёт и что поздравление ещё не показано — знает сервер (pet.event); ответ «Надеть»
 * или «Позже» он запоминает, поэтому окно не появится снова ни на этом, ни на другом устройстве.
 */
@Component({
  selector: 'app-pet-event',
  imports: [PetView, HlmButtonImports],
  changeDetection: ChangeDetectionStrategy.OnPush,
  styles: `
    .backdrop { animation: fade .25s ease-out; }
    .card { animation: pop .3s ease-out; }
    .snow { position: absolute; top: -12px; border-radius: 9999px; background: #fff; opacity: .85; animation: fall linear infinite; pointer-events: none; }
    @keyframes fade { from { opacity: 0; } }
    @keyframes pop { from { opacity: 0; transform: translateY(12px) scale(.96); } }
    @keyframes fall { to { transform: translateY(260px) rotate(180deg); } }
    @media (prefers-reduced-motion: reduce) { .backdrop, .card, .snow { animation: none; } .snow { display: none; } }
  `,
  host: { '(document:keydown.escape)': 'later()' },
  template: `
    @if (event(); as e) {
      <div class="backdrop fixed inset-0 z-50 flex items-center justify-center bg-black/40 p-4" (click)="later()">
        <div class="card bg-card text-card-foreground relative w-full max-w-sm overflow-hidden rounded-3xl border shadow-xl"
             role="dialog" aria-modal="true" aria-labelledby="pet-event-title" (click)="$event.stopPropagation()">
          <div class="relative h-56 overflow-hidden bg-gradient-to-b from-sky-900 to-indigo-700">
            @for (f of flakes; track $index) {
              <span class="snow" aria-hidden="true" [style.left.%]="f.left" [style.width.px]="f.size" [style.height.px]="f.size"
                    [style.animation-duration.s]="f.duration" [style.animation-delay.s]="f.delay"></span>
            }
            <div class="absolute inset-x-0 bottom-0 mx-auto w-44">
              <app-pet-view [species]="species()" [palette]="pet()!.palette" mood="happy" [stage]="stage()" [accessory]="e.accessory"
                            [interactive]="false" [label]="pet()!.name + ' в подарке'" />
            </div>
          </div>
          <div class="flex flex-col gap-3 p-5 text-center">
            <h2 id="pet-event-title" class="text-xl font-semibold">{{ e.title }} 🎄</h2>
            <p class="text-sm">{{ pet()!.name }} получает подарок: {{ giftName() }}!</p>
            <p class="text-muted-foreground text-xs">Подарок останется у питомца насовсем — снять и надеть его можно в гардеробе.</p>
            <div class="flex flex-col gap-2 sm:flex-row-reverse">
              <button hlmBtn type="button" class="h-11 sm:flex-1" [disabled]="busy()" (click)="answer(true)">Надеть подарок</button>
              <button hlmBtn variant="ghost" type="button" class="h-11 sm:flex-1" [disabled]="busy()" (click)="later()">Позже</button>
            </div>
          </div>
        </div>
      </div>
    }
  `,
})
export class PetEvent {
  private readonly store = inject(PetStore);
  protected readonly busy = signal(false);
  /** Закрыли окно, пока сервер ещё не ответил, — больше не показываем. */
  private readonly closed = signal(false);

  protected readonly pet = this.store.pet;
  protected readonly event = computed(() => {
    const e = this.store.pet()?.event;
    return e && e.gifted && !this.closed() ? e : null;
  });
  protected readonly species = computed(() => toSpecies(this.store.pet()?.species));
  protected readonly stage = computed(() => (this.store.pet() ? stageOf(this.store.pet()!) : 'baby'));
  protected readonly giftName = computed(() => (this.event()?.accessoryLabel ?? '').toLowerCase());

  protected readonly flakes = Array.from({ length: 14 }, (_, i) => ({
    left: (i * 37 + 5) % 100,
    size: 3 + ((i * 7) % 5),
    duration: 5 + ((i * 3) % 6),
    delay: -((i * 1.3) % 6),
  }));

  constructor() {
    void this.store.load();
  }

  protected later(): void {
    if (this.event()) void this.answer(false);
  }

  protected async answer(wear: boolean): Promise<void> {
    const e = this.event();
    if (!e || this.busy()) return;
    this.busy.set(true);
    try {
      await this.store.seeEvent(e.key, wear);
    } catch {
      // сеть или праздник уже закончился — просто закрываем; при следующем входе сервер решит, показывать ли снова
    } finally {
      this.closed.set(true);
      this.busy.set(false);
    }
  }
}
