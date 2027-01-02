/**
 * SignaturePad - turns pointer movement into ink on an SVG, measures a typed name, and makes
 * picture files out of both.
 *
 * A stroke is one filled outline, not a stroked line: its width changes along the way, with the
 * speed of the hand or the pressure of a pen. The script draws it while the pointer is down and
 * sends the finished path data to C#, which owns the signature from then on; its own copy goes
 * away once C# has rendered the stroke. Points are in the units of the viewBox, never in pixels.
 */

import { invokeDotNet } from './core';
import type { DotNetObjectReference } from './core';

const SVG = 'http://www.w3.org/2000/svg';
// Under the 32 KB a server circuit accepts in one message.
const PART = 12_000;
// Points closer than this say nothing new and only make the path longer.
const MIN_STEP = 1.2;
// Units per millisecond at which a stroke counts as quick, and is at its thinnest.
const QUICK = 1.5;
const MARGIN = 8;

interface Pen {
  thin: number;
  thick: number;
  smoothing: number;
  opacity: number;
  taper: boolean;
}

interface Point {
  x: number;
  y: number;
  width: number;
}

interface Stroke {
  pointerId: number;
  pen: Pen;
  thickness: number;
  color: string;
  points: Point[];
  last: { x: number; y: number; time: number };
  path: SVGPathElement;
}

interface Box {
  x: number;
  y: number;
  width: number;
  height: number;
}

const n = (value: number): string => String(Math.round(value * 10) / 10);

const dot = (point: Point, radius: number): string => {
  const r = n(radius);
  return `M${n(point.x - radius)} ${n(point.y)}a${r} ${r} 0 1 0 ${n(radius * 2)} 0a${r} ${r} 0 1 0 ${n(-radius * 2)} 0Z`;
};

/** The outline of a stroke: out along one side, around the end, back along the other. */
export function outline(points: Point[], taper: boolean): string {
  if (points.length === 0) return '';
  const count = points.length;
  if (count < 3) return dot(points[count - 1], Math.max(...points.map((p) => p.width)) / 2);

  const left: [number, number][] = [];
  const right: [number, number][] = [];
  let first = 0;
  let last = 0;
  for (let i = 0; i < count; i++) {
    const before = points[Math.max(0, i - 1)];
    const after = points[Math.min(count - 1, i + 1)];
    const dx = after.x - before.x;
    const dy = after.y - before.y;
    const length = Math.hypot(dx, dy) || 1;
    const share = taper ? Math.min(1, (i + 1) / 5, (count - i) / 5) : 1;
    const half = (points[i].width * share) / 2;
    if (i === 0) first = half;
    last = half;
    left.push([points[i].x - (dy / length) * half, points[i].y + (dx / length) * half]);
    right.push([points[i].x + (dy / length) * half, points[i].y - (dx / length) * half]);
  }
  right.reverse();

  const along = (side: [number, number][]): string => {
    let d = '';
    for (let i = 1; i < side.length - 1; i++) {
      const [x, y] = side[i];
      const [nextX, nextY] = side[i + 1];
      d += `Q${n(x)} ${n(y)} ${n((x + nextX) / 2)} ${n((y + nextY) / 2)}`;
    }
    const [endX, endY] = side[side.length - 1];
    return `${d}L${n(endX)} ${n(endY)}`;
  };
  const cap = (radius: number, [x, y]: [number, number]): string => `A${n(radius)} ${n(radius)} 0 0 0 ${n(x)} ${n(y)}`;

  return `M${n(left[0][0])} ${n(left[0][1])}${along(left)}${cap(last, right[0])}${along(right)}${cap(first, left[0])}Z`;
}

/** The name FontFace wants: the first family of the list, without its quotes. */
const firstFamily = (family: string): string => family.split(',')[0].trim().replace(/^['"]|['"]$/g, '');

// One load per file, shared by every pad on the page.
const fonts = new Map<string, Promise<void>>();

const loadFont = (family: string, weight: string, source: string | null): Promise<unknown> => {
  if (!source) return document.fonts.load(`${weight} 100px ${family}`).catch(() => undefined);
  const key = `${family}|${weight}|${source}`;
  let loading = fonts.get(key);
  if (!loading) {
    const face = new FontFace(firstFamily(family), `url(${JSON.stringify(source)})`, { weight });
    loading = face.load().then(
      (loaded) => void document.fonts.add(loaded),
      () => {
        // The fallbacks in the family list stand in. Tried again the next time it is asked for.
        fonts.delete(key);
      },
    );
    fonts.set(key, loading);
  }
  return loading;
};

const readAsDataUrl = (blob: Blob): Promise<string> =>
  new Promise((resolve, reject) => {
    const reader = new FileReader();
    reader.onload = () => resolve(reader.result as string);
    reader.onerror = () => reject(reader.error);
    reader.readAsDataURL(blob);
  });

const loadImage = async (source: string): Promise<HTMLImageElement> => {
  const image = new Image();
  image.src = source;
  await image.decode();
  return image;
};

class SignaturePad {
  private stroke: Stroke | null = null;
  private frame = 0;
  private nextId = 0;

  constructor(
    private readonly svg: SVGSVGElement,
    private readonly ref: DotNetObjectReference,
  ) {
    svg.addEventListener('pointerdown', this.onPointerDown);
    svg.addEventListener('pointermove', this.onPointerMove);
    svg.addEventListener('pointerup', this.onPointerUp);
    svg.addEventListener('pointercancel', this.onPointerUp);
  }

  private at(event: PointerEvent): { x: number; y: number } | null {
    const matrix = this.svg.getScreenCTM();
    if (!matrix) return null;
    const { x, y } = new DOMPoint(event.clientX, event.clientY).matrixTransform(matrix.inverse());
    return { x, y };
  }

  private onPointerDown = (event: PointerEvent): void => {
    // One line at a time: a palm that lands while the pen is writing draws nothing.
    if (this.stroke || event.button !== 0 || !this.svg.hasAttribute('data-drawable')) return;
    const at = this.at(event);
    const live = this.svg.querySelector('[data-bz-signature-live]');
    if (!at || !live) return;

    event.preventDefault();
    // So that Ctrl+Z right after a stroke reaches the component the stroke was drawn in.
    this.svg.focus({ preventScroll: true });
    try {
      this.svg.setPointerCapture(event.pointerId);
    } catch {
      /* no active pointer to capture - the line then ends at the edge */
    }

    const [thin, thick, smoothing, opacity, taper] = (this.svg.dataset.pen ?? '0.5 1.4 0.5 1 1').split(' ').map(Number);
    const thickness = parseFloat(this.svg.dataset.thickness ?? '3') || 3;
    const color = this.svg.dataset.color ?? '#000';
    const path = document.createElementNS(SVG, 'path');
    path.setAttribute('class', this.svg.dataset.inkClass ?? '');
    path.setAttribute('fill-opacity', String(opacity));
    path.style.setProperty('--bz-signature-ink', color);
    live.append(path);

    const pen = { thin, thick, smoothing, opacity, taper: taper === 1 };
    this.stroke = {
      pointerId: event.pointerId,
      pen,
      thickness,
      color,
      points: [{ ...at, width: ((thin + thick) / 2) * thickness }],
      last: { ...at, time: event.timeStamp },
      path,
    };
    this.draw();
  };

  private onPointerMove = (event: PointerEvent): void => {
    const stroke = this.stroke;
    if (!stroke || event.pointerId !== stroke.pointerId) return;
    // A pen reports faster than the screen draws; the points in between keep a quick curve round.
    const events = event.getCoalescedEvents?.() ?? [];
    for (const each of events.length > 0 ? events : [event]) this.add(stroke, each);
    if (!this.frame) {
      this.frame = requestAnimationFrame(() => {
        this.frame = 0;
        this.draw();
      });
    }
  };

  private add(stroke: Stroke, event: PointerEvent, ending = false): void {
    const at = this.at(event);
    if (!at) return;
    const previous = stroke.points[stroke.points.length - 1];
    const distance = Math.hypot(at.x - stroke.last.x, at.y - stroke.last.y);
    if (distance < MIN_STEP) return;

    const { thin, thick, smoothing } = stroke.pen;
    const elapsed = Math.max(1, event.timeStamp - stroke.last.time);
    const slowness =
      event.pointerType === 'pen' && event.pressure > 0
        ? event.pressure
        : 1 - Math.min(1, distance / elapsed / QUICK);
    const wanted = (thin + (thick - thin) * slowness) * stroke.thickness;
    const follow = ending ? 1 : 1 - Math.min(1, Math.max(0, smoothing)) * 0.6;
    stroke.points.push({
      x: previous.x + (at.x - previous.x) * follow,
      y: previous.y + (at.y - previous.y) * follow,
      width: previous.width + (wanted - previous.width) * 0.25,
    });
    stroke.last = { ...at, time: event.timeStamp };
  }

  private draw(): void {
    if (this.stroke) this.stroke.path.setAttribute('d', outline(this.stroke.points, this.stroke.pen.taper));
  }

  private onPointerUp = (event: PointerEvent): void => {
    const stroke = this.stroke;
    if (!stroke || event.pointerId !== stroke.pointerId) return;
    // The smoothed line trails the pointer: its last point is where the pointer really stopped.
    if (event.type === 'pointerup') this.add(stroke, event, true);
    this.draw();
    if (this.frame) cancelAnimationFrame(this.frame);
    this.frame = 0;
    this.stroke = null;
    void this.send(stroke);
  };

  private async send(stroke: Stroke): Promise<void> {
    const id = this.nextId++;
    const path = stroke.path.getAttribute('d') ?? '';
    for (let start = 0; start < path.length; start += PART) {
      void invokeDotNet(this.ref, 'OnStrokePart', id, path.slice(start, start + PART));
    }
    try {
      await invokeDotNet(this.ref, 'OnStrokeEnd', id, stroke.color, stroke.pen.opacity);
    } finally {
      stroke.path.remove();
    }
  }

  /** The font size at which a name fits the pad, standing on the line. Loads the font first. */
  fitText = async (
    text: string,
    family: string,
    weight: string,
    source: string | null,
    width: number,
    height: number,
    baseline: number,
  ): Promise<number> => {
    await loadFont(family, weight, source);
    const context = document.createElement('canvas').getContext('2d');
    if (!context) return 0;
    context.font = `${weight} 100px ${family}`;
    const box = context.measureText(text);
    const wide = Math.max(1, box.actualBoundingBoxLeft + box.actualBoundingBoxRight, box.width);
    const size = Math.min(
      height * 0.45,
      ((width * 0.88) / wide) * 100,
      ((baseline - MARGIN) / Math.max(1, box.actualBoundingBoxAscent)) * 100,
      ((height - baseline - MARGIN / 2) / Math.max(1, box.actualBoundingBoxDescent)) * 100,
    );
    return Math.round(size * 10) / 10;
  };

  // --- picture files ---

  private get ink(): SVGGElement | null {
    return this.svg.querySelector<SVGGElement>('[data-bz-signature-ink]');
  }

  /** What the picture shows: the whole pad, or the ink with a small margin around it. */
  private frameOf(ink: SVGGElement, trim: boolean): Box {
    const view = this.svg.viewBox.baseVal;
    const pad = { x: 0, y: 0, width: view.width, height: view.height };
    // A picture is placed by its own proportions inside the pad: there is no ink to measure.
    if (!trim || ink.querySelector('image')) return pad;
    const box = ink.getBBox();
    if (box.width <= 0 || box.height <= 0) return pad;
    return {
      x: box.x - MARGIN,
      y: box.y - MARGIN,
      width: box.width + MARGIN * 2,
      height: box.height + MARGIN * 2,
    };
  }

  private async toSvg(ink: SVGGElement, frame: Box, background: string | null): Promise<Blob> {
    const svg = document.createElementNS(SVG, 'svg');
    svg.setAttribute('viewBox', [frame.x, frame.y, frame.width, frame.height].map(n).join(' '));
    svg.setAttribute('width', n(frame.width));
    svg.setAttribute('height', n(frame.height));

    if (background) {
      const fill = document.createElementNS(SVG, 'rect');
      for (const side of ['x', 'y', 'width', 'height'] as const) fill.setAttribute(side, n(frame[side]));
      fill.setAttribute('fill', background);
      svg.append(fill);
    }

    for (const shape of ink.children) {
      const copy = shape.cloneNode(true) as SVGElement;
      const source = copy.getAttribute('data-font-source');
      const color = copy.getAttribute('data-color');
      if (color) copy.setAttribute('fill', color);
      for (const name of ['class', 'style', 'data-color', 'data-font-source']) copy.removeAttribute(name);
      if (source) {
        try {
          const file = await fetch(source);
          if (file.ok) {
            const style = document.createElementNS(SVG, 'style');
            const family = JSON.stringify(firstFamily(copy.getAttribute('font-family') ?? ''));
            style.textContent = `@font-face{font-family:${family};font-weight:${copy.getAttribute('font-weight')};src:url(${await readAsDataUrl(await file.blob())})}`;
            svg.prepend(style);
          }
        } catch {
          /* the font cannot be read from here: the file names it and falls back */
        }
      }
      svg.append(copy);
    }
    return new Blob([new XMLSerializer().serializeToString(svg)], { type: 'image/svg+xml' });
  }

  private async toBlob(type: string, scale: number, trim: boolean, background: string | null): Promise<Blob | null> {
    const ink = this.ink;
    if (!ink || ink.childElementCount === 0) return null;
    const frame = this.frameOf(ink, trim);
    if (type === 'image/svg+xml') return this.toSvg(ink, frame, background);

    const canvas = document.createElement('canvas');
    canvas.width = Math.max(1, Math.round(frame.width * scale));
    canvas.height = Math.max(1, Math.round(frame.height * scale));
    const context = canvas.getContext('2d');
    if (!context) return null;
    // JPEG has no transparency, and what is left out of it comes out black.
    const fill = background ?? (type === 'image/jpeg' ? '#fff' : null);
    if (fill) {
      context.fillStyle = fill;
      context.fillRect(0, 0, canvas.width, canvas.height);
    }
    context.scale(scale, scale);
    context.translate(-frame.x, -frame.y);

    for (const shape of ink.children) {
      context.fillStyle = shape.getAttribute('data-color') ?? '#000';
      if (shape instanceof SVGPathElement) {
        context.globalAlpha = parseFloat(shape.getAttribute('fill-opacity') ?? '1');
        context.fill(new Path2D(shape.getAttribute('d') ?? ''));
        context.globalAlpha = 1;
      } else if (shape instanceof SVGTextElement) {
        const family = shape.getAttribute('font-family') ?? 'cursive';
        const weight = shape.getAttribute('font-weight') ?? '400';
        await loadFont(family, weight, shape.getAttribute('data-font-source'));
        context.font = `${weight} ${shape.getAttribute('font-size')}px ${family}`;
        context.textAlign = 'center';
        context.fillText(shape.textContent ?? '', Number(shape.getAttribute('x')), Number(shape.getAttribute('y')));
      } else if (shape instanceof SVGImageElement) {
        const image = await loadImage(shape.href.baseVal);
        const fit = Math.min(frame.width / image.naturalWidth, frame.height / image.naturalHeight);
        const width = image.naturalWidth * fit;
        const height = image.naturalHeight * fit;
        context.drawImage(image, (frame.width - width) / 2, (frame.height - height) / 2, width, height);
      }
    }
    return new Promise((resolve) => canvas.toBlob(resolve, type, 0.92));
  }

  toImage = async (type: string, scale: number, trim: boolean, background: string | null): Promise<Uint8Array> => {
    const blob = await this.toBlob(type, scale, trim, background);
    return blob ? new Uint8Array(await blob.arrayBuffer()) : new Uint8Array();
  };

  download = async (
    name: string,
    type: string,
    scale: number,
    trim: boolean,
    background: string | null,
  ): Promise<void> => {
    const blob = await this.toBlob(type, scale, trim, background);
    if (!blob) return;
    // Named after what the browser really wrote: one without a WebP writer answers with a PNG.
    const extension = { 'image/jpeg': 'jpg', 'image/webp': 'webp', 'image/svg+xml': 'svg' }[blob.type] ?? 'png';
    const link = document.createElement('a');
    link.href = URL.createObjectURL(blob);
    link.download = `${name}.${extension}`;
    link.click();
    setTimeout(() => URL.revokeObjectURL(link.href), 10_000);
  };

  dispose = (): void => {
    if (this.frame) cancelAnimationFrame(this.frame);
    this.stroke = null;
    this.svg.removeEventListener('pointerdown', this.onPointerDown);
    this.svg.removeEventListener('pointermove', this.onPointerMove);
    this.svg.removeEventListener('pointerup', this.onPointerUp);
    this.svg.removeEventListener('pointercancel', this.onPointerUp);
  };
}

/** Attaches drawing to a signature surface; null when the element is already gone. */
export const createSignaturePad = (svg: SVGSVGElement | null, ref: DotNetObjectReference): SignaturePad | null =>
  svg instanceof SVGSVGElement ? new SignaturePad(svg, ref) : null;
