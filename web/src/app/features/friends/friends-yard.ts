import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideMoon } from '@ng-icons/lucide';
import { PetMood, PetSpecies, PetStage } from '../pet/pet-art';
import { PetView } from '../pet/pet-view';

export interface YardPet {
  key: string;
  nickname: string;
  petName: string;
  species: PetSpecies;
  palette: string;
  accessory: string | null;
  stage: PetStage;
  mood: PetMood;
  /** Занимался сегодня — гуляет и радуется; нет — сидит грустный у забора. */
  active: boolean;
  link: unknown[] | null;
}

const MAX_PETS = 12;

/**
 * Двор друзей: питомцы всех друзей вместе. Те, кто сегодня занимался, гуляют по траве, остальные сидят и грустят —
 * сразу видно, кого позвать заниматься.
 */
@Component({
  selector: 'app-friends-yard',
  imports: [RouterLink, NgIcon, PetView],
  providers: [provideIcons({ lucideMoon })],
  changeDetection: ChangeDetectionStrategy.OnPush,
  styles: `
    .yard {
      background:
        radial-gradient(circle at 85% 18%, #fff6c9 0 22px, transparent 23px),
        linear-gradient(#bfe6ff 0%, #e3f5ff 58%, #9fd977 58%, #7cc35a 100%);
    }
    :host-context(.dark) .yard {
      background:
        radial-gradient(circle at 85% 18%, #f4f1dc 0 18px, transparent 19px),
        linear-gradient(#1c2a4a 0%, #2a3d63 58%, #3f6b3a 58%, #2f5a2c 100%);
    }
    .fence {
      background: repeating-linear-gradient(90deg, #e9d3ad 0 10px, transparent 10px 26px);
      border-top: 4px solid #e9d3ad;
    }
    :host-context(.dark) .fence { background: repeating-linear-gradient(90deg, #6b5a40 0 10px, transparent 10px 26px); border-top-color: #6b5a40; }
    .walker { animation: walk var(--dur) ease-in-out var(--delay) infinite alternate; }
    .walker .flip { animation: face var(--dur) steps(1) var(--delay) infinite alternate; }
    @keyframes walk { from { transform: translateX(0); } to { transform: translateX(var(--dist)); } }
    @keyframes face { from { transform: scaleX(1); } to { transform: scaleX(-1); } }
    @media (prefers-reduced-motion: reduce) {
      .walker, .walker .flip { animation: none; }
    }
  `,
  template: `
    <div class="yard relative h-56 overflow-hidden rounded-3xl border sm:h-64" role="img" [attr.aria-label]="'Двор друзей: ' + summary()">
      <div class="fence absolute inset-x-0 top-[49%] h-8 opacity-80"></div>
      @for (p of placed(); track p.key) {
        <a class="absolute flex w-[86px] flex-col items-center sm:w-[104px]" [class.walker]="p.active"
           [style.left]="'calc((100% - 6.5rem) * ' + p.left / 100 + ')'" [style.bottom.px]="p.bottom" [style.z-index]="100 - p.bottom"
           [style.--dur]="p.duration + 's'" [style.--delay]="p.delay + 's'" [style.--dist]="p.distance + 'px'"
           [routerLink]="p.link" [attr.aria-label]="p.nickname + ': ' + p.petName + (p.active ? ', сегодня занимался' : ', сегодня ещё не занимался')">
          @if (!p.active) {
            <span class="absolute -top-2 right-2 z-10 flex size-6 items-center justify-center rounded-full bg-indigo-100 text-indigo-600 shadow-sm dark:bg-indigo-400/20 dark:text-indigo-200" aria-hidden="true">
              <ng-icon name="lucideMoon" size="13" />
            </span>
          }
          <div class="flip w-full">
            <app-pet-view plain [interactive]="false" [species]="p.species" [palette]="p.palette" [accessory]="p.accessory"
                          [stage]="p.stage" [mood]="p.active ? 'walking' : p.mood" class="block w-full" />
          </div>
          <span class="bg-background/85 -mt-1 max-w-full truncate rounded-full px-2 text-[11px] font-medium shadow-sm">{{ p.nickname }}</span>
        </a>
      }
      @if (pets().length > maxPets) {
        <span class="bg-background/85 absolute top-2 left-2 rounded-full px-2 py-0.5 text-xs">и ещё {{ pets().length - maxPets }}</span>
      }
    </div>
  `,
})
export class FriendsYard {
  readonly pets = input.required<YardPet[]>();
  protected readonly maxPets = MAX_PETS;

  protected readonly summary = computed(() => {
    const list = this.pets();
    const active = list.filter((p) => p.active).length;
    return `сегодня занимались ${active} из ${list.length}`;
  });

  /** Раскладываем по траве: активные — на переднем плане и гуляют, остальные — у забора. */
  protected readonly placed = computed(() => {
    const list = [...this.pets()].sort((a, b) => Number(b.active) - Number(a.active)).slice(0, MAX_PETS);
    const n = list.length;
    return list.map((p, i) => {
      const seed = hash(p.key);
      const row = p.active ? 0 : 1;
      const left = n <= 1 ? 50 : 2 + (i * 96) / Math.max(1, n - 1);
      return {
        ...p,
        left,
        bottom: row === 0 ? 6 + (seed % 3) * 8 : 58 + (seed % 2) * 6,
        duration: 5 + (seed % 5),
        delay: -(seed % 7),
        // Гуляют к середине двора и обратно — так не заходят за рамку.
        distance: (left < 50 ? 1 : -1) * (20 + (seed % 25)),
      };
    });
  });
}

function hash(s: string): number {
  let h = 0;
  for (const c of s) h = (h * 31 + c.charCodeAt(0)) >>> 0;
  return h;
}
