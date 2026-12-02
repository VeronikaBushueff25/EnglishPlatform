import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, ElementRef, HostListener, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideDownload, lucideFileSpreadsheet, lucideFileText } from '@ng-icons/lucide';
import { toast } from '@spartan-ng/brain/sonner';
import { HlmButtonImports } from '@spartan-ng/helm/button';
import { HlmSpinnerImports } from '@spartan-ng/helm/spinner';
import { Api } from '../../core/api/api';
import { problemMessage } from '../../core/http/problem';

type Format = 'xlsx' | 'csv';

/** Имя файла из Content-Disposition (filename* в UTF-8 или обычный filename). */
export function fileNameFrom(header: string | null, fallback: string): string {
  if (!header) return fallback;
  const star = /filename\*=UTF-8''([^;]+)/i.exec(header);
  if (star) return decodeURIComponent(star[1]);
  const plain = /filename="?([^";]+)"?/i.exec(header);
  return plain?.[1] ?? fallback;
}

/**
 * «Экспорт» своих слов: таблица Excel для просмотра (по-русски, с этапом и датой) или CSV в формате импорта —
 * чтобы перенести слова в Owlish на другой аккаунт или поправить и загрузить обратно.
 */
@Component({
  selector: 'app-export-words',
  imports: [NgIcon, HlmButtonImports, HlmSpinnerImports],
  providers: [provideIcons({ lucideDownload, lucideFileSpreadsheet, lucideFileText })],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'relative' },
  template: `
    <button hlmBtn variant="outline" size="sm" type="button" aria-label="Экспорт слов" aria-haspopup="menu" [attr.aria-expanded]="open()"
            [disabled]="busy()" (click)="open.set(!open())">
      @if (busy()) {
        <hlm-spinner aria-label="Готовим файл" />
      } @else {
        <ng-icon name="lucideDownload" />
      }
      <span class="hidden sm:inline">Экспорт</span>
    </button>
    @if (open()) {
      <div role="menu" class="bg-popover text-popover-foreground absolute end-0 top-full z-20 mt-2 flex w-72 flex-col gap-1 rounded-2xl border p-2 shadow-lg">
        <button type="button" role="menuitem" class="hover:bg-muted flex items-start gap-3 rounded-xl p-2 text-start" (click)="download('xlsx')">
          <ng-icon name="lucideFileSpreadsheet" class="text-success mt-0.5 shrink-0 text-lg" />
          <span>
            <span class="block text-sm font-medium">Таблица Excel</span>
            <span class="text-muted-foreground block text-xs">Чтобы посмотреть или распечатать: слова, переводы, примеры, этап и дата.</span>
          </span>
        </button>
        <button type="button" role="menuitem" class="hover:bg-muted flex items-start gap-3 rounded-xl p-2 text-start" (click)="download('csv')">
          <ng-icon name="lucideFileText" class="text-primary mt-0.5 shrink-0 text-lg" />
          <span>
            <span class="block text-sm font-medium">CSV для импорта в Owlish</span>
            <span class="text-muted-foreground block text-xs">Тот же формат, что принимает «Импорт»: перенести слова на другой аккаунт или поправить и загрузить обратно.</span>
          </span>
        </button>
      </div>
    }
  `,
})
export class ExportWords {
  private readonly http = inject(HttpClient);
  private readonly api = inject(Api);
  private readonly host = inject(ElementRef<HTMLElement>);

  protected readonly open = signal(false);
  protected readonly busy = signal(false);

  /** Клик мимо меню или Esc — закрыть. */
  @HostListener('document:click', ['$event'])
  protected onDocumentClick(event: MouseEvent): void {
    if (this.open() && !this.host.nativeElement.contains(event.target as Node)) this.open.set(false);
  }

  @HostListener('document:keydown.escape')
  protected onEscape(): void {
    this.open.set(false);
  }

  protected async download(format: Format): Promise<void> {
    this.open.set(false);
    this.busy.set(true);
    try {
      const response = await firstValueFrom(
        this.http.get(`${this.api.rootUrl}/api/v1/my-words/export`, { params: { format }, responseType: 'blob', observe: 'response' }),
      );
      const name = fileNameFrom(response.headers.get('Content-Disposition'), `owlish-words.${format}`);
      const url = URL.createObjectURL(response.body!);
      const link = document.createElement('a');
      link.href = url;
      link.download = name;
      document.body.appendChild(link);
      link.click();
      link.remove();
      setTimeout(() => URL.revokeObjectURL(url), 10_000);
    } catch (e) {
      toast.error(problemMessage(e, 'Не удалось скачать файл.'));
    } finally {
      this.busy.set(false);
    }
  }
}
