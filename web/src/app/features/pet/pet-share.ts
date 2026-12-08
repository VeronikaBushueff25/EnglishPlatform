import { PetMood, PetSpecies, PetStage, petSvg } from './pet-art';

export interface PetCardData {
  species: PetSpecies;
  palette: string;
  accessory: string | null;
  stage: PetStage;
  mood: PetMood;
  name: string;
  level: number;
  streak: number;
  /** SVG комнаты со страницы питомца (если есть) — рисуем фоном. */
  room: SVGSVGElement | null;
}

const W = 1080;
const H = 1350;
const ROOM_VARS = ['--wall-a', '--wall-b', '--dots', '--floor-a', '--floor-b', '--plank', '--board', '--shade'];

/**
 * Картинка «мой питомец» для сторис и мессенджеров: комната, питомец, имя, уровень и серия, адрес сайта.
 * Рисуем на canvas из SVG: питомец собирается заново из pet-art со стилями pet-view (чтобы нужные глаза,
 * рот и аксессуар были видны), комната — копия SVG со страницы с подставленными цветами темы.
 */
export async function renderPetCard(data: PetCardData): Promise<Blob> {
  const canvas = document.createElement('canvas');
  canvas.width = W;
  canvas.height = H;
  const ctx = canvas.getContext('2d')!;

  const bg = ctx.createLinearGradient(0, 0, W, H);
  bg.addColorStop(0, '#7C6CF2');
  bg.addColorStop(1, '#F2789F');
  ctx.fillStyle = bg;
  ctx.fillRect(0, 0, W, H);

  ctx.fillStyle = '#fff';
  ctx.textAlign = 'center';
  ctx.font = '700 56px system-ui, -apple-system, "Segoe UI", sans-serif';
  ctx.fillText('Учу английский в Owlish', W / 2, 120);

  // Карточка с комнатой.
  const cardX = 60;
  const cardY = 170;
  const cardW = W - 120;
  const cardH = Math.round(cardW * (260 / 400));
  ctx.save();
  roundRect(ctx, cardX, cardY, cardW, cardH, 48);
  ctx.clip();
  ctx.fillStyle = '#f3edff';
  ctx.fillRect(cardX, cardY, cardW, cardH);
  if (data.room) {
    const room = await svgImage(roomSvg(data.room));
    ctx.drawImage(room, cardX, cardY, cardW, cardH);
  }
  const petW = cardW * 0.42;
  const petH = petW * (214 / 220);
  const pet = await svgImage(petSvgStyled(data));
  ctx.drawImage(pet, cardX + (cardW - petW) / 2, cardY + cardH - petH - cardH * 0.03, petW, petH);
  ctx.restore();

  // Подписи.
  ctx.fillStyle = '#fff';
  ctx.font = '700 72px system-ui, -apple-system, "Segoe UI", sans-serif';
  ctx.fillText(data.name, W / 2, cardY + cardH + 120);
  ctx.font = '500 44px system-ui, -apple-system, "Segoe UI", sans-serif';
  ctx.fillText(`уровень ${data.level}`, W / 2, cardY + cardH + 190);
  if (data.streak > 0) {
    ctx.font = '700 52px system-ui, -apple-system, "Segoe UI", sans-serif';
    ctx.fillText(`🔥 ${data.streak} ${daysWord(data.streak)} подряд`, W / 2, cardY + cardH + 280);
  }
  ctx.font = '600 40px system-ui, -apple-system, "Segoe UI", sans-serif';
  ctx.globalAlpha = 0.9;
  ctx.fillText('owlish.ru', W / 2, H - 70);
  ctx.globalAlpha = 1;

  return await new Promise<Blob>((resolve, reject) => canvas.toBlob((b) => (b ? resolve(b) : reject(new Error('canvas'))), 'image/png'));
}

/** Поделиться картинкой (телефон) или скачать её (компьютер). */
export async function sharePetCard(blob: Blob, name: string): Promise<'shared' | 'downloaded' | 'cancelled'> {
  const file = new File([blob], `owlish-${name || 'pet'}.png`, { type: 'image/png' });
  if (navigator.canShare?.({ files: [file] })) {
    try {
      await navigator.share({ files: [file], title: 'Owlish', text: `${name} и я учим английский в Owlish 🐾 owlish.ru` });
      return 'shared';
    } catch {
      return 'cancelled';
    }
  }
  const url = URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = url;
  a.download = file.name;
  a.click();
  setTimeout(() => URL.revokeObjectURL(url), 5000);
  return 'downloaded';
}

function petSvgStyled(data: PetCardData): string {
  const css = petCss();
  const classes = [`is-${data.mood === 'away' ? 'idle' : data.mood}`, `stage-${data.stage}`, data.accessory ? `wear-${data.accessory}` : ''].join(' ');
  return `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 220 214" width="660" height="642"><style>${css}</style><g class="${classes}">${petSvg(data.species, data.palette)}</g></svg>`;
}

/** Правила pet-view.css (селекторы с .pet, .wear-, .stage-, .is-) — анимации в картинке замрут на первом кадре. */
function petCss(): string {
  const rules: string[] = [];
  for (const sheet of Array.from(document.styleSheets)) {
    let list: CSSRuleList;
    try {
      list = sheet.cssRules;
    } catch {
      continue;
    }
    for (const rule of Array.from(list)) {
      if (rule instanceof CSSStyleRule && /\.pet\b|\.wear-|\.stage-|\.is-/.test(rule.selectorText)) rules.push(rule.cssText);
    }
  }
  return rules.join('\n') + '\n.pet{color:#000}';
}

function roomSvg(room: SVGSVGElement): string {
  const clone = room.cloneNode(true) as SVGSVGElement;
  const host = room.parentElement ?? room;
  const style = getComputedStyle(host);
  const vars = ROOM_VARS.map((v) => `${v}:${style.getPropertyValue(v).trim() || 'transparent'}`).join(';');
  clone.setAttribute('xmlns', 'http://www.w3.org/2000/svg');
  clone.setAttribute('width', '800');
  clone.setAttribute('height', '520');
  clone.setAttribute('style', vars);
  const extra = document.createElementNS('http://www.w3.org/2000/svg', 'style');
  extra.textContent = '.night-veil{fill:#0b1030;opacity:.28}';
  clone.insertBefore(extra, clone.firstChild);
  return new XMLSerializer().serializeToString(clone);
}

function svgImage(svg: string): Promise<HTMLImageElement> {
  return new Promise((resolve, reject) => {
    const img = new Image();
    img.onload = () => resolve(img);
    img.onerror = () => reject(new Error('svg'));
    img.src = 'data:image/svg+xml;charset=utf-8,' + encodeURIComponent(svg);
  });
}

function roundRect(ctx: CanvasRenderingContext2D, x: number, y: number, w: number, h: number, r: number): void {
  ctx.beginPath();
  ctx.moveTo(x + r, y);
  ctx.arcTo(x + w, y, x + w, y + h, r);
  ctx.arcTo(x + w, y + h, x, y + h, r);
  ctx.arcTo(x, y + h, x, y, r);
  ctx.arcTo(x, y, x + w, y, r);
  ctx.closePath();
}

function daysWord(n: number): string {
  const mod10 = n % 10;
  const mod100 = n % 100;
  if (mod10 === 1 && mod100 !== 11) return 'день';
  if (mod10 >= 2 && mod10 <= 4 && (mod100 < 12 || mod100 > 14)) return 'дня';
  return 'дней';
}
