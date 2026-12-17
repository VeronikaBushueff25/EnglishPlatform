import { ChangeDetectionStrategy, Component, computed, inject, resource, signal } from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideCopy, lucideEye, lucideEyeOff, lucidePlus, lucideRotateCcw, lucideSave, lucideShirt, lucideTrash2 } from '@ng-icons/lucide';
import { toast } from '@spartan-ng/brain/sonner';
import { HlmButtonImports } from '@spartan-ng/helm/button';
import { HlmCardImports } from '@spartan-ng/helm/card';
import { HlmCheckboxImports } from '@spartan-ng/helm/checkbox';
import { HlmInputImports } from '@spartan-ng/helm/input';
import { HlmNativeSelectImports } from '@spartan-ng/helm/native-select';
import { HlmSpinnerImports } from '@spartan-ng/helm/spinner';
import { Api } from '../../../core/api/api';
import { adminGetPetCatalog } from '../../../core/api/fn/admin-pets/admin-get-pet-catalog';
import { adminGetPetStats } from '../../../core/api/fn/admin-pets/admin-get-pet-stats';
import { adminResetPetCatalog } from '../../../core/api/fn/admin-pets/admin-reset-pet-catalog';
import { adminSavePetCatalog } from '../../../core/api/fn/admin-pets/admin-save-pet-catalog';
import { DecorCounter } from '../../../core/api/models/decor-counter';
import { PetCatalogDto } from '../../../core/api/models/pet-catalog-dto';
import { PetSpecies as ApiSpecies } from '../../../core/api/models/pet-species';
import { problemMessage } from '../../../core/http/problem';
import { ErrorAlert } from '../../../shared/error-alert';
import { BUILT_IN_PALETTES, PALETTES, PetAccessory, PetMood, PetSpecies, PetStage, SPECIES_LABELS, toSpecies } from '../../pet/pet-art';
import { PetRoom } from '../../pet/pet-room';
import { DECOR_COUNTERS, applyCatalog } from '../../pet/pet-store';
import { PetView } from '../../pet/pet-view';
import { AdminNav } from '../admin-nav';

type Tab = 'overview' | 'palettes' | 'accessories' | 'decor';

interface PaletteDraft {
  key: string;
  label: string;
  colors: Record<string, string>;
  enabled: boolean;
  /** Добавлен сейчас и ещё не сохранён — ключ можно менять. */
  isNew?: boolean;
}

interface Draft {
  palettes: Record<PetSpecies, PaletteDraft[]>;
  accessories: { key: string; label: string; level: number; enabled: boolean }[];
  decor: { key: string; label: string; counter: DecorCounter; target: number; enabled: boolean }[];
}

const SPECIES: PetSpecies[] = ['cat', 'corgi', 'hamster'];
const API_SPECIES: Record<PetSpecies, ApiSpecies> = { cat: 'Cat', corgi: 'Corgi', hamster: 'Hamster' };
const HEX = /^#[0-9a-fA-F]{6}$/;
const KEY = /^[a-z0-9][a-z0-9-]{1,15}$/;

/** Части рисунка, которые красит окрас. */
const COLOR_PARTS: { key: string; label: string; transparent?: boolean }[] = [
  { key: 'fur', label: 'Шерсть' },
  { key: 'shade', label: 'Тень шерсти' },
  { key: 'belly', label: 'Живот и мордочка' },
  { key: 'stripe', label: 'Полоски и пятна', transparent: true },
  { key: 'inner', label: 'Уши внутри и лапки' },
  { key: 'nose', label: 'Нос' },
  { key: 'eye', label: 'Глаза' },
  { key: 'pupil', label: 'Зрачок' },
  { key: 'line', label: 'Контур' },
];

const MOODS: { key: PetMood; label: string }[] = [
  { key: 'idle', label: 'Спокоен' },
  { key: 'happy', label: 'Радуется' },
  { key: 'eating', label: 'Ест' },
  { key: 'sleeping', label: 'Спит' },
  { key: 'sad', label: 'Грустит' },
];

const STAGES: { key: PetStage; label: string }[] = [
  { key: 'baby', label: 'Малыш' },
  { key: 'teen', label: 'Подросток' },
  { key: 'adult', label: 'Взрослый' },
];

function toDraft(c: PetCatalogDto): Draft {
  const palettes = { cat: [], corgi: [], hamster: [] } as Record<PetSpecies, PaletteDraft[]>;
  for (const g of c.species) {
    palettes[toSpecies(g.species)] = g.palettes.map((p) => ({ key: p.key, label: p.label, colors: { ...p.colors }, enabled: p.enabled !== false }));
  }
  return {
    palettes,
    accessories: c.accessories.map((a) => ({ key: a.key, label: a.label, level: +a.level, enabled: a.enabled !== false })),
    decor: c.decor.map((d) => ({ key: d.key, label: d.label, counter: d.counter, target: +d.target, enabled: d.enabled !== false })),
  };
}

function toDto(d: Draft): PetCatalogDto {
  return {
    species: SPECIES.map((s) => ({ species: API_SPECIES[s], palettes: d.palettes[s].map(({ isNew: _, ...p }) => p) })),
    accessories: d.accessories,
    decor: d.decor,
  };
}

/** Что не так с черновиком — проверяем до отправки, сервер проверит ещё раз. */
function problems(d: Draft): string[] {
  const out: string[] = [];
  for (const s of SPECIES) {
    const list = d.palettes[s];
    if (!list.some((p) => p.enabled)) out.push(`${SPECIES_LABELS[s]}: нужен хотя бы один включённый окрас`);
    const keys = new Set<string>();
    for (const p of list) {
      if (!KEY.test(p.key)) out.push(`${SPECIES_LABELS[s]}: ключ «${p.key}» — латиница, цифры и дефис, 2–16 символов`);
      if (keys.has(p.key)) out.push(`${SPECIES_LABELS[s]}: ключ «${p.key}» повторяется`);
      keys.add(p.key);
      if (!p.label.trim()) out.push(`${SPECIES_LABELS[s]}: у окраса «${p.key}» нет названия`);
      for (const part of COLOR_PARTS) {
        const v = p.colors[part.key];
        if (!(HEX.test(v ?? '') || (part.transparent && v === 'transparent'))) out.push(`${SPECIES_LABELS[s]} «${p.label}»: цвет «${part.label}» — в виде #RRGGBB`);
      }
    }
  }
  for (const a of d.accessories) {
    if (!a.label.trim() || !(a.level >= 1 && a.level <= 50)) out.push(`Аксессуар «${a.key}»: название и уровень от 1 до 50`);
  }
  for (const x of d.decor) {
    if (!x.label.trim() || !(x.target >= 0 && x.target <= 100000)) out.push(`Вещь «${x.key}»: название и порог от 0 до 100 000`);
  }
  return out;
}

/**
 * Питомцы (/admin/pets): сводка по питомцам пользователей и конструктор — окрасы (свои цвета с живым предпросмотром,
 * новые окрасы), аксессуары (название, уровень, включён ли), вещи комнаты (за что и сколько нужно).
 * Новые виды зверей, аксессуары и мебель — это новые рисунки: их добавляют в коде.
 */
@Component({
  selector: 'app-admin-pets',
  imports: [FormsModule, NgTemplateOutlet, NgIcon, AdminNav, ErrorAlert, PetView, PetRoom, HlmButtonImports, HlmCardImports, HlmCheckboxImports, HlmInputImports, HlmNativeSelectImports, HlmSpinnerImports],
  providers: [provideIcons({ lucideCopy, lucideEye, lucideEyeOff, lucidePlus, lucideRotateCcw, lucideSave, lucideShirt, lucideTrash2 })],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="flex flex-col gap-4">
      <app-admin-nav />

      <div class="flex flex-wrap items-center justify-between gap-2">
        <h1 class="text-2xl font-semibold tracking-tight">Питомцы</h1>
        @if (tab() !== 'overview' && draft()) {
          <div class="flex flex-wrap items-center gap-2">
            @if (dirty()) { <span class="text-muted-foreground text-sm">Есть несохранённые изменения</span> }
            <button hlmBtn size="sm" variant="ghost" type="button" [disabled]="saving()" (click)="reset()"><ng-icon name="lucideRotateCcw" /> По умолчанию</button>
            <button hlmBtn size="sm" type="button" [disabled]="saving() || !dirty()" (click)="save()">
              @if (saving()) { <hlm-spinner aria-label="Сохраняем" /> } @else { <ng-icon name="lucideSave" /> }
              Сохранить
            </button>
          </div>
        }
      </div>

      <div class="bg-muted grid grid-cols-2 gap-1 rounded-3xl p-1 text-sm font-medium sm:grid-cols-4 sm:rounded-full" role="tablist" aria-label="Разделы">
        @for (t of tabs; track t.key) {
          <button type="button" role="tab" [attr.aria-selected]="tab() === t.key" (click)="tab.set(t.key)"
                  class="flex h-9 items-center justify-center rounded-full transition-colors"
                  [class]="tab() === t.key ? 'bg-background text-foreground shadow-sm' : 'text-muted-foreground hover:text-foreground'">{{ t.label }}</button>
        }
      </div>

      <!-- Примерочная: питомец в комнате — аксессуары и вещи можно надеть и поставить, ничего не сохраняя -->
      <ng-template #fittingRoom>
        <section hlmCard class="gap-3 py-3 lg:sticky lg:top-4 lg:self-start">
          <div class="relative mx-3 overflow-hidden rounded-2xl border">
            <app-pet-room [decor]="shownDecor()" [night]="night()" label="Примерочная" />
            <div class="absolute inset-x-0 bottom-[4%] flex justify-center">
              <app-pet-view class="w-[38%] max-w-60" plain [species]="fitSpecies()" [palette]="fitBase()" [colors]="fitColors()"
                            [mood]="fitMood()" [stage]="fitStage()" [accessory]="fitAccessory() || null" />
            </div>
          </div>
          <div class="grid grid-cols-2 gap-2 px-3 sm:grid-cols-3">
            <hlm-native-select selectClass="h-9 text-sm" class="w-full" aria-label="Зверёк" [ngModel]="fitSpecies()" (ngModelChange)="pickFitSpecies($event)">
              @for (s of species; track s) { <option [value]="s">{{ speciesLabels[s] }}</option> }
            </hlm-native-select>
            <hlm-native-select selectClass="h-9 text-sm" class="w-full" aria-label="Окрас" [ngModel]="fitPalette()" (ngModelChange)="fitPalette.set($event)">
              @for (p of draft()!.palettes[fitSpecies()]; track p.key) { <option [value]="p.key">{{ p.label }}{{ p.enabled ? '' : ' (выкл.)' }}</option> }
            </hlm-native-select>
            <hlm-native-select selectClass="h-9 text-sm" class="w-full" aria-label="Аксессуар" [ngModel]="fitAccessory()" (ngModelChange)="fitAccessory.set($event)">
              <option value="">Без аксессуара</option>
              <option value="heart">Сердечко</option>
              <option value="santa">Новогодняя шапочка</option>
              @for (a of draft()!.accessories; track a.key) { <option [value]="a.key">{{ a.label }}</option> }
            </hlm-native-select>
            <hlm-native-select selectClass="h-9 text-sm" class="w-full" aria-label="Настроение" [ngModel]="fitMood()" (ngModelChange)="fitMood.set($event)">
              @for (m of moods; track m.key) { <option [value]="m.key">{{ m.label }}</option> }
            </hlm-native-select>
            <hlm-native-select selectClass="h-9 text-sm" class="w-full" aria-label="Возраст" [ngModel]="fitStage()" (ngModelChange)="fitStage.set($event)">
              @for (st of stages; track st.key) { <option [value]="st.key">{{ st.label }}</option> }
            </hlm-native-select>
            <label class="flex items-center gap-2 text-sm">
              <hlm-checkbox [checked]="night()" (checkedChange)="night.set($event)" /> Ночь
            </label>
          </div>
          <div class="flex flex-wrap items-center gap-1.5 px-3">
            <span class="text-muted-foreground me-1 text-xs">В комнате:</span>
            @for (m of roomModes; track m.key) {
              <button type="button" class="rounded-full border px-2.5 py-1 text-xs" [class]="roomMode() === m.key && toggled().size === 0 ? 'border-primary text-primary' : ''"
                      (click)="setRoomMode(m.key)">{{ m.label }}</button>
            }
          </div>
          <div class="flex flex-wrap gap-1.5 px-3">
            @for (d of draft()!.decor; track d.key) {
              <button type="button" class="rounded-full border px-2.5 py-1 text-xs transition-colors" [attr.aria-pressed]="isShown(d.key)"
                      [class]="isShown(d.key) ? 'border-primary bg-primary/10 text-primary' : 'text-muted-foreground border-dashed'"
                      (click)="toggleDecor(d.key)">{{ d.label }}</button>
            }
          </div>
        </section>
      </ng-template>

      @if (catalog.error()) {
        <app-error-alert message="Не удалось загрузить каталог питомцев." />
      } @else if (!draft()) {
        <div class="text-muted-foreground flex items-center gap-2"><hlm-spinner aria-label="Загрузка" /> Загружаем…</div>
      } @else {
        @switch (tab()) {
          @case ('overview') {
            @if (stats.value(); as s) {
              <div class="grid grid-cols-2 gap-2 sm:grid-cols-4">
                @for (tile of [
                  { label: 'Питомцев', value: s.total },
                  { label: 'Занимались за неделю', value: s.studiedThisWeek },
                  { label: 'Ушли гулять (5+ дней)', value: s.away },
                  { label: 'Средний / высший уровень', value: s.averageLevel + ' / ' + s.maxLevel },
                ]; track tile.label) {
                  <div class="rounded-2xl border p-3">
                    <p class="text-muted-foreground text-xs">{{ tile.label }}</p>
                    <p class="text-2xl font-semibold tabular-nums">{{ tile.value }}</p>
                  </div>
                }
              </div>

              <div class="grid gap-3 md:grid-cols-3">
                @for (sp of s.species; track sp.species) {
                  <section hlmCard class="gap-2 py-4">
                    <div class="flex items-center gap-3 px-4">
                      <app-pet-view class="w-20" [species]="speciesOf(sp.species)" [palette]="firstPalette(speciesOf(sp.species))" [interactive]="false" plain />
                      <div>
                        <h2 class="font-semibold">{{ speciesLabels[speciesOf(sp.species)] }}</h2>
                        <p class="text-muted-foreground text-sm tabular-nums">{{ sp.count }} {{ share(+sp.count, +s.total) }}</p>
                      </div>
                    </div>
                    <ul class="flex flex-col gap-1.5 px-4">
                      @for (p of sp.palettes; track p.key) {
                        <li class="flex items-center gap-2 text-sm">
                          <span class="size-4 shrink-0 rounded-full border" [style.background]="paletteColor(speciesOf(sp.species), p.key)"></span>
                          <span class="min-w-0 flex-1 truncate">{{ paletteLabel(speciesOf(sp.species), p.key) }}</span>
                          <span class="bg-primary/70 h-1.5 rounded-full" [style.width.px]="bar(+p.count, +sp.count, 80)"></span>
                          <span class="w-8 text-end tabular-nums">{{ p.count }}</span>
                        </li>
                      } @empty {
                        <li class="text-muted-foreground text-sm">Пока никого</li>
                      }
                    </ul>
                  </section>
                }
              </div>

              <div class="grid gap-3 md:grid-cols-3">
                <section hlmCard class="gap-2 py-4">
                  <h2 class="px-4 font-semibold">Уровни</h2>
                  <ul class="flex flex-col gap-1.5 px-4">
                    @for (l of s.levels; track l.key) {
                      <li class="flex items-center gap-2 text-sm">
                        <span class="w-16 shrink-0">{{ l.key }} ур.</span>
                        <span class="flex-1"><span class="bg-primary/70 block h-1.5 rounded-full" [style.width.%]="bar(+l.count, maxCount(s.levels), 100)"></span></span>
                        <span class="w-8 text-end tabular-nums">{{ l.count }}</span>
                      </li>
                    } @empty { <li class="text-muted-foreground text-sm">Пока никого</li> }
                  </ul>
                </section>
                <section hlmCard class="gap-2 py-4">
                  <h2 class="px-4 font-semibold">Аксессуары</h2>
                  <p class="text-muted-foreground px-4 text-xs">Носят сейчас · открыто по уровню</p>
                  <ul class="flex flex-col gap-1.5 px-4">
                    @for (a of draft()!.accessories; track a.key) {
                      <li class="flex items-center justify-between gap-2 text-sm">
                        <span>{{ a.label }}</span>
                        <span class="text-muted-foreground tabular-nums">{{ countOf(s.wearing, a.key) }} · {{ countOf(s.accessoriesUnlocked, a.key) }}</span>
                      </li>
                    }
                    <li class="flex items-center justify-between gap-2 text-sm">
                      <span>Сердечко (поддержка)</span>
                      <span class="text-muted-foreground tabular-nums">{{ countOf(s.wearing, 'heart') }}</span>
                    </li>
                    <li class="flex items-center justify-between gap-2 text-sm">
                      <span>Новогодняя шапочка (подарок)</span>
                      <span class="text-muted-foreground tabular-nums">{{ countOf(s.wearing, 'santa') }}</span>
                    </li>
                  </ul>
                </section>
                <section hlmCard class="gap-2 py-4">
                  <h2 class="px-4 font-semibold">Вещи комнаты</h2>
                  <p class="text-muted-foreground px-4 text-xs">У скольких питомцев открыта</p>
                  <ul class="flex flex-col gap-1.5 px-4">
                    @for (d of draft()!.decor; track d.key) {
                      <li class="flex items-center gap-2 text-sm">
                        <span class="min-w-0 flex-1 truncate" [class.text-muted-foreground]="!d.enabled">{{ d.label }}</span>
                        <span class="bg-primary/70 h-1.5 rounded-full" [style.width.px]="bar(countOf(s.decorUnlocked, d.key), +s.total, 80)"></span>
                        <span class="w-8 text-end tabular-nums">{{ countOf(s.decorUnlocked, d.key) }}</span>
                      </li>
                    }
                  </ul>
                </section>
              </div>
            } @else if (stats.error()) {
              <app-error-alert message="Не удалось посчитать питомцев." />
            } @else {
              <div class="text-muted-foreground flex items-center gap-2"><hlm-spinner aria-label="Загрузка" /> Считаем…</div>
            }
          }

          @case ('palettes') {
            <div class="flex flex-wrap gap-2" role="radiogroup" aria-label="Зверёк">
              @for (s of species; track s) {
                <button type="button" role="radio" [attr.aria-checked]="species$() === s" (click)="pickSpecies(s)"
                        class="rounded-full border px-4 py-1.5 text-sm" [class]="species$() === s ? 'border-primary text-primary bg-primary/5' : ''">
                  {{ speciesLabels[s] }} · {{ draft()!.palettes[s].length }}
                </button>
              }
            </div>

            <div class="grid gap-4 lg:grid-cols-[minmax(0,1fr)_minmax(0,1.3fr)]">
              <!-- Список окрасов -->
              <section hlmCard class="gap-2 py-3">
                <ul class="flex flex-col">
                  @for (p of draft()!.palettes[species$()]; track $index; let i = $index) {
                    <li>
                      <button type="button" (click)="selected.set(i)"
                              class="hover:bg-muted flex w-full items-center gap-3 px-4 py-2 text-start transition-colors"
                              [class.bg-muted]="selected() === i">
                        <app-pet-view class="w-12 shrink-0" [species]="species$()" [palette]="baseKey(p)" [colors]="p.colors" [interactive]="false" plain />
                        <span class="min-w-0 flex-1">
                          <span class="block truncate text-sm font-medium" [class.text-muted-foreground]="!p.enabled">{{ p.label || 'Без названия' }}</span>
                          <span class="text-muted-foreground block text-xs" translate="no">{{ p.key }}{{ isBuiltIn(p.key) ? '' : ' · свой' }}{{ p.enabled ? '' : ' · выключен' }}</span>
                        </span>
                        <span class="flex gap-0.5">
                          @for (part of ['fur', 'belly', 'stripe', 'inner']; track part) {
                            <span class="size-3 rounded-full border" [style.background]="p.colors[part]"></span>
                          }
                        </span>
                      </button>
                    </li>
                  }
                </ul>
                <div class="flex flex-wrap gap-2 px-4 pt-1">
                  <button hlmBtn size="sm" variant="outline" type="button" (click)="addPalette(false)"><ng-icon name="lucidePlus" /> Новый окрас</button>
                  <button hlmBtn size="sm" variant="ghost" type="button" (click)="addPalette(true)"><ng-icon name="lucideCopy" /> Копия выбранного</button>
                </div>
              </section>

              <!-- Конструктор -->
              @if (current(); as p) {
                <section hlmCard class="gap-3 py-4">
                  <div class="grid gap-4 px-4 sm:grid-cols-[180px_minmax(0,1fr)]">
                    <div class="flex flex-col items-center gap-2">
                      <div class="bg-muted/50 w-full rounded-2xl p-2">
                        <app-pet-view class="w-full" [species]="species$()" [palette]="baseKey(p)" [colors]="p.colors" [mood]="mood()" [stage]="stage()" [accessory]="accessory() || null" />
                      </div>
                      <div class="grid w-full gap-1.5">
                        <hlm-native-select selectClass="h-9 text-sm" class="w-full" aria-label="Настроение" [ngModel]="mood()" (ngModelChange)="mood.set($event)">
                          @for (m of moods; track m.key) { <option [value]="m.key">{{ m.label }}</option> }
                        </hlm-native-select>
                        <hlm-native-select selectClass="h-9 text-sm" class="w-full" aria-label="Возраст" [ngModel]="stage()" (ngModelChange)="stage.set($event)">
                          @for (st of stages; track st.key) { <option [value]="st.key">{{ st.label }}</option> }
                        </hlm-native-select>
                        <hlm-native-select selectClass="h-9 text-sm" class="w-full" aria-label="Аксессуар" [ngModel]="accessory()" (ngModelChange)="accessory.set($event)">
                          <option value="">Без аксессуара</option>
                          <option value="heart">Сердечко</option>
                          <option value="santa">Новогодняя шапочка</option>
                          @for (a of draft()!.accessories; track a.key) { <option [value]="a.key">{{ a.label }}</option> }
                        </hlm-native-select>
                      </div>
                    </div>

                    <div class="flex flex-col gap-3">
                      <div class="grid gap-2 sm:grid-cols-2">
                        <label class="flex flex-col gap-1 text-sm">
                          <span class="font-medium">Название</span>
                          <input hlmInput class="h-9" maxlength="32" [ngModel]="p.label" (ngModelChange)="editPalette({ label: $event })" />
                        </label>
                        <label class="flex flex-col gap-1 text-sm">
                          <span class="font-medium">Ключ</span>
                          <input hlmInput class="h-9 font-mono" maxlength="16" translate="no" [disabled]="!p.isNew"
                                 [ngModel]="p.key" (ngModelChange)="editPalette({ key: $event.toLowerCase() })" />
                        </label>
                      </div>

                      <ul class="flex flex-col gap-1.5">
                        @for (part of colorParts; track part.key) {
                          <li class="flex items-center gap-2 text-sm">
                            <input type="color" class="h-8 w-10 shrink-0 cursor-pointer rounded border bg-transparent p-0.5" [attr.aria-label]="part.label"
                                   [value]="p.colors[part.key] === 'transparent' ? '#ffffff' : p.colors[part.key]" [disabled]="p.colors[part.key] === 'transparent'"
                                   (input)="setColor(part.key, $any($event.target).value)" />
                            <span class="min-w-0 flex-1 truncate">{{ part.label }}</span>
                            @if (part.transparent) {
                              <label class="text-muted-foreground flex items-center gap-1 text-xs">
                                <hlm-checkbox [checked]="p.colors[part.key] === 'transparent'" (checkedChange)="setColor(part.key, $event ? 'transparent' : p.colors['fur'])" />
                                нет
                              </label>
                            }
                            <input hlmInput class="h-8 w-24 font-mono text-xs" maxlength="11" translate="no" [attr.aria-label]="part.label + ', код цвета'"
                                   [ngModel]="p.colors[part.key]" (ngModelChange)="setColor(part.key, $event)" />
                          </li>
                        }
                      </ul>

                      <div class="flex flex-wrap items-center gap-x-4 gap-y-2">
                        <label class="flex items-center gap-2 text-sm">
                          <hlm-checkbox [checked]="p.enabled" (checkedChange)="editPalette({ enabled: $event })" />
                          Можно выбрать
                        </label>
                        <button hlmBtn size="sm" variant="ghost" type="button" (click)="shuffleShades()">Подобрать тень и контур по шерсти</button>
                        @if (!isBuiltIn(p.key) || p.isNew) {
                          <button hlmBtn size="sm" variant="ghost" type="button" class="text-destructive" (click)="removePalette()"><ng-icon name="lucideTrash2" /> Удалить</button>
                        }
                      </div>
                      <p class="text-muted-foreground text-xs">
                        Выключенный окрас пропадает из выбора, но у тех, кто его уже выбрал, остаётся. Встроенные окрасы можно выключить, но не удалить;
                        если удалить свой окрас, его владельцы увидят первый окрас вида. Ключ задаётся один раз, при создании.
                      </p>
                    </div>
                  </div>

                  <!-- Все виды этим окрасом — удобно сравнить -->
                  <div class="flex gap-2 overflow-x-auto px-4">
                    @for (m of moods; track m.key) {
                      <div class="bg-muted/40 w-24 shrink-0 rounded-xl p-1 text-center">
                        <app-pet-view class="w-full" [species]="species$()" [palette]="baseKey(p)" [colors]="p.colors" [mood]="m.key" [stage]="stage()" [interactive]="false" plain />
                        <span class="text-muted-foreground text-[11px]">{{ m.label }}</span>
                      </div>
                    }
                  </div>
                </section>
              }
            </div>
          }

          @case ('accessories') {
            <p class="text-muted-foreground -mt-2 text-sm">
              Аксессуары открываются с уровнем питомца. Выключенный пропадает из гардероба (кто его носит — останется в нём).
              Сердечко не настраивается: его получают те, кто поддержал проект.
            </p>
            <div class="grid gap-4 lg:grid-cols-[minmax(0,1.1fr)_minmax(0,1fr)]">
            <ng-container [ngTemplateOutlet]="fittingRoom" />
            <div class="grid content-start gap-3 sm:grid-cols-2 lg:grid-cols-1 xl:grid-cols-2">
              @for (a of draft()!.accessories; track a.key; let i = $index) {
                <section hlmCard class="gap-2 py-3" [class.opacity-60]="!a.enabled" [class.ring-2]="fitAccessory() === a.key" [class.ring-primary]="fitAccessory() === a.key">
                  <div class="flex items-center gap-3 px-4">
                    <div class="flex w-28 shrink-0 gap-0.5">
                      @for (s of species; track s) {
                        <app-pet-view class="w-1/3" [species]="s" [palette]="firstPalette(s)" [accessory]="a.key" [interactive]="false" plain />
                      }
                    </div>
                    <div class="flex min-w-0 flex-1 flex-col gap-1.5">
                      <input hlmInput class="h-9" maxlength="32" aria-label="Название" [ngModel]="a.label" (ngModelChange)="editAccessory(i, { label: $event })" />
                      <label class="flex items-center gap-2 text-sm">
                        <span class="text-muted-foreground">с уровня</span>
                        <input hlmInput type="number" min="1" max="50" class="h-9 w-20" [ngModel]="a.level" (ngModelChange)="editAccessory(i, { level: +$event })" />
                      </label>
                      <div class="flex flex-wrap items-center justify-between gap-2">
                        <label class="flex items-center gap-2 text-sm">
                          <hlm-checkbox [checked]="a.enabled" (checkedChange)="editAccessory(i, { enabled: $event })" /> Включён
                        </label>
                        <button hlmBtn size="sm" variant="ghost" type="button" class="h-8" (click)="fitAccessory.set(fitAccessory() === a.key ? '' : a.key)">
                          <ng-icon name="lucideShirt" /> {{ fitAccessory() === a.key ? 'Снять' : 'Примерить' }}
                        </button>
                      </div>
                    </div>
                  </div>
                </section>
              }
            </div>
            </div>
          }

          @case ('decor') {
            <p class="text-muted-foreground -mt-2 text-sm">
              Вещи в комнате — достижения за учёбу. Порог 0 — вещь есть с первого дня. Выключенная вещь пропадает из комнаты у всех.
            </p>
            <div class="grid gap-4 lg:grid-cols-[minmax(0,1.1fr)_minmax(0,1fr)]">
              <ng-container [ngTemplateOutlet]="fittingRoom" />
              <section hlmCard class="gap-0 py-1">
                <ul class="divide-y">
                  @for (d of draft()!.decor; track d.key; let i = $index) {
                    <li class="flex flex-col gap-2 px-4 py-3" [class.opacity-60]="!d.enabled">
                      <div class="flex min-w-0 flex-1 items-center gap-2">
                        <hlm-checkbox [checked]="d.enabled" [attr.aria-label]="'Включить: ' + d.label" (checkedChange)="editDecor(i, { enabled: $event })" />
                        <input hlmInput class="h-9 min-w-0 flex-1" maxlength="32" aria-label="Название" [ngModel]="d.label" (ngModelChange)="editDecor(i, { label: $event })" />
                      </div>
                      <div class="flex items-center gap-2">
                        <hlm-native-select selectClass="h-9 text-sm" class="w-48" aria-label="За что" [ngModel]="d.counter" (ngModelChange)="editDecor(i, { counter: $event })">
                          @for (c of counters; track c.key) { <option [value]="c.key">{{ c.label }}</option> }
                        </hlm-native-select>
                        <input hlmInput type="number" min="0" class="h-9 w-24" aria-label="Сколько нужно" [ngModel]="d.target" (ngModelChange)="editDecor(i, { target: +$event })" />
                        <button hlmBtn size="sm" variant="ghost" type="button" class="h-9 shrink-0" [class.text-primary]="isShown(d.key)"
                                [attr.aria-label]="'Показать в комнате: ' + d.label" (click)="toggleDecor(d.key)">
                          <ng-icon [name]="isShown(d.key) ? 'lucideEye' : 'lucideEyeOff'" />
                        </button>
                      </div>
                    </li>
                  }
                </ul>
              </section>
            </div>
          }
        }
      }
    </div>
  `,
})
export class AdminPets {
  private readonly api = inject(Api);

  protected readonly tabs: { key: Tab; label: string }[] = [
    { key: 'overview', label: 'Обзор' },
    { key: 'palettes', label: 'Окрасы' },
    { key: 'accessories', label: 'Аксессуары' },
    { key: 'decor', label: 'Комната' },
  ];
  protected readonly species = SPECIES;
  protected readonly speciesLabels = SPECIES_LABELS;
  protected readonly colorParts = COLOR_PARTS;
  protected readonly moods = MOODS;
  protected readonly stages = STAGES;
  protected readonly counters = Object.entries(DECOR_COUNTERS).map(([key, label]) => ({ key, label }));

  protected readonly tab = signal<Tab>('overview');
  protected readonly catalog = resource({ loader: () => this.api.invoke(adminGetPetCatalog) });
  protected readonly stats = resource({ loader: () => this.api.invoke(adminGetPetStats) });

  /** Черновик каталога: правится на месте, уходит на сервер по «Сохранить». */
  private readonly edited = signal<Draft | null>(null);
  protected readonly draft = computed(() => this.edited() ?? (this.catalog.value() ? toDraft(this.catalog.value()!) : null));
  protected readonly dirty = signal(false);
  protected readonly saving = signal(false);

  // Конструктор окрасов
  protected readonly species$ = signal<PetSpecies>('cat');
  protected readonly selected = signal(0);
  protected readonly mood = signal<PetMood>('happy');
  protected readonly stage = signal<PetStage>('adult');
  protected readonly accessory = signal<PetAccessory | ''>('');
  protected readonly current = computed(() => this.draft()?.palettes[this.species$()][this.selected()] ?? null);

  // Примерочная: питомец в комнате
  protected readonly night = signal(false);
  protected readonly fitSpecies = signal<PetSpecies>('cat');
  protected readonly fitPalette = signal('ginger');
  protected readonly fitAccessory = signal<string>('');
  protected readonly fitMood = signal<PetMood>('idle');
  protected readonly fitStage = signal<PetStage>('adult');
  protected readonly roomModes: { key: 'enabled' | 'all' | 'none'; label: string }[] = [
    { key: 'enabled', label: 'Включённые' },
    { key: 'all', label: 'Все' },
    { key: 'none', label: 'Пусто' },
  ];
  protected readonly roomMode = signal<'enabled' | 'all' | 'none'>('enabled');
  /** Вещи, которые поставили или убрали вручную поверх выбранного набора. */
  protected readonly toggled = signal<ReadonlySet<string>>(new Set());
  protected readonly shownDecor = computed(() => {
    const mode = this.roomMode();
    const flip = this.toggled();
    return (this.draft()?.decor ?? [])
      .filter((d) => (mode === 'all' || (mode === 'enabled' && d.enabled)) !== flip.has(d.key))
      .map((d) => d.key);
  });
  private readonly fitDraft = computed(() => this.draft()?.palettes[this.fitSpecies()].find((p) => p.key === this.fitPalette()) ?? null);
  protected readonly fitColors = computed(() => this.fitDraft()?.colors ?? null);
  protected readonly fitBase = computed(() => (PALETTES[this.fitSpecies()][this.fitPalette()] ? this.fitPalette() : BUILT_IN_PALETTES[this.fitSpecies()][0]));

  protected pickFitSpecies(s: PetSpecies): void {
    this.fitSpecies.set(s);
    this.fitPalette.set(this.firstPalette(s));
  }

  protected isShown(key: string): boolean {
    return this.shownDecor().includes(key);
  }

  protected toggleDecor(key: string): void {
    const next = new Set(this.toggled());
    if (!next.delete(key)) next.add(key);
    this.toggled.set(next);
  }

  protected setRoomMode(mode: 'enabled' | 'all' | 'none'): void {
    this.roomMode.set(mode);
    this.toggled.set(new Set());
  }

  protected speciesOf(value: string): PetSpecies {
    return toSpecies(value);
  }

  protected isBuiltIn(key: string): boolean {
    return BUILT_IN_PALETTES[this.species$()].includes(key);
  }

  /** Окрас, поверх которого рисуются цвета черновика (у нового — первый встроенный). */
  protected baseKey(p: PaletteDraft): string {
    return PALETTES[this.species$()][p.key] ? p.key : BUILT_IN_PALETTES[this.species$()][0];
  }

  protected firstPalette(s: PetSpecies): string {
    return this.draft()?.palettes[s].find((p) => p.enabled)?.key ?? BUILT_IN_PALETTES[s][0];
  }

  protected paletteColor(s: PetSpecies, key: string): string {
    return this.draft()?.palettes[s].find((p) => p.key === key)?.colors['fur'] ?? PALETTES[s][key]?.fur ?? 'transparent';
  }

  protected paletteLabel(s: PetSpecies, key: string): string {
    return this.draft()?.palettes[s].find((p) => p.key === key)?.label ?? key;
  }

  protected countOf(list: { key: string; count: number | string }[], key: string): number {
    return +(list.find((c) => c.key === key)?.count ?? 0);
  }

  protected maxCount(list: { count: number | string }[]): number {
    return Math.max(1, ...list.map((c) => +c.count));
  }

  protected bar(value: number, total: number, full: number): number {
    return total > 0 ? Math.max(value > 0 ? 3 : 0, Math.round((value / total) * full)) : 0;
  }

  protected share(value: number, total: number): string {
    return total > 0 ? `(${Math.round((value / total) * 100)}%)` : '';
  }

  protected pickSpecies(s: PetSpecies): void {
    this.species$.set(s);
    this.selected.set(0);
  }

  // ---------- Правка черновика ----------

  private edit(change: (d: Draft) => void): void {
    const d = this.draft();
    if (!d) return;
    const copy = structuredClone(d);
    change(copy);
    this.edited.set(copy);
    this.dirty.set(true);
  }

  protected editPalette(change: Partial<PaletteDraft>): void {
    this.edit((d) => Object.assign(d.palettes[this.species$()][this.selected()], change));
  }

  protected setColor(part: string, value: string): void {
    const v = value.trim();
    this.edit((d) => (d.palettes[this.species$()][this.selected()].colors[part] = v.startsWith('#') || v === 'transparent' ? v : `#${v}`));
  }

  /** Тень — шерсть потемнее, контур — ещё темнее: быстрый старт для нового окраса. */
  protected shuffleShades(): void {
    const fur = this.current()?.colors['fur'];
    if (!fur || !HEX.test(fur)) return;
    this.edit((d) => {
      const c = d.palettes[this.species$()][this.selected()].colors;
      c['shade'] = darken(fur, 0.12);
      c['line'] = darken(fur, 0.45);
    });
  }

  protected addPalette(copy: boolean): void {
    const s = this.species$();
    const list = this.draft()?.palettes[s] ?? [];
    const source = copy ? this.current() : null;
    const base = source?.colors ?? { ...(list[0]?.colors ?? {}) };
    let n = list.length + 1;
    while (list.some((p) => p.key === `custom-${n}`)) n++;
    this.edit((d) =>
      d.palettes[s].push({ key: `custom-${n}`, label: source ? `${source.label} (копия)` : 'Новый окрас', colors: { ...base }, enabled: false, isNew: true }),
    );
    this.selected.set(list.length);
  }

  protected removePalette(): void {
    const s = this.species$();
    const i = this.selected();
    this.edit((d) => d.palettes[s].splice(i, 1));
    this.selected.set(Math.max(0, i - 1));
  }

  protected editAccessory(i: number, change: Partial<Draft['accessories'][number]>): void {
    this.edit((d) => Object.assign(d.accessories[i], change));
  }

  protected editDecor(i: number, change: Partial<Draft['decor'][number]>): void {
    this.edit((d) => Object.assign(d.decor[i], change));
  }

  // ---------- Сохранение ----------

  protected async save(): Promise<void> {
    const d = this.draft();
    if (!d) return;
    const found = problems(d);
    if (found.length > 0) {
      toast.error('Проверьте каталог', { description: found.slice(0, 3).join('\n') });
      return;
    }
    this.saving.set(true);
    try {
      const saved = await this.api.invoke(adminSavePetCatalog, { body: toDto(d) });
      this.catalog.set(saved);
      this.edited.set(null);
      this.dirty.set(false);
      applyCatalog(saved); // питомец админа на страницах сразу в новых цветах
      this.stats.reload();
      toast.success('Каталог сохранён', { description: 'Пользователи увидят изменения при следующем открытии приложения.' });
    } catch (e) {
      toast.error(problemMessage(e));
    } finally {
      this.saving.set(false);
    }
  }

  protected async reset(): Promise<void> {
    if (!confirm('Вернуть окрасы, аксессуары и вещи комнаты как было изначально? Свои окрасы удалятся.')) return;
    this.saving.set(true);
    try {
      const saved = await this.api.invoke(adminResetPetCatalog);
      this.catalog.set(saved);
      this.edited.set(null);
      this.dirty.set(false);
      this.selected.set(0);
      applyCatalog(saved);
      toast.success('Каталог по умолчанию');
    } catch (e) {
      toast.error(problemMessage(e));
    } finally {
      this.saving.set(false);
    }
  }
}

function darken(hex: string, amount: number): string {
  const n = parseInt(hex.slice(1), 16);
  const ch = (shift: number) => Math.round(((n >> shift) & 255) * (1 - amount));
  return '#' + [16, 8, 0].map((s) => ch(s).toString(16).padStart(2, '0')).join('').toUpperCase();
}
