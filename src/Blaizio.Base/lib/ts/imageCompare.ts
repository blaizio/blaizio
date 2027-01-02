/**
 * ImageCompare - moves the divider between two stacked images by pointer and keyboard.
 *
 * The divider is one custom property on the root (--bz-image-compare-position, a percentage from the
 * start edge). It is written here, in the same frame as the pointer, and reported to C# afterwards:
 * on a server circuit a divider that waited for the round trip would trail the finger. C# answers
 * every report with the position it settled on, so a page that clamps or refuses a value still
 * wins; while a drag is going on, that answer is applied when the drag ends.
 *
 * At rest the root's property is all there is. While the line moves, its place is written on the two
 * parts that draw it instead: on the handle, and on the second image as a finished clip
 * (--bz-image-compare-clip, which nothing inside it inherits). Everything in the images inherits
 * from the root, and restyling a whole dashboard on every frame is what makes a divider stutter.
 *
 * With data-glide the line travels to its position instead of jumping there, and bends on the way
 * like a pulled string: the knob leads and both ends trail, further the faster it goes. The bent
 * clip is a polygon then, and so is --bz-image-compare-line on the handle, for the line; data-curved
 * on the root announces them. Only what the screen shows lags behind; the position that is reported
 * is the one asked for.
 */

import { focusByPointer, invokeDotNet, invokeDotNetResult } from './core';
import type { DotNetObjectReference } from './core';

const ROOT_SELECTOR = '[data-bz-image-compare]';
const HANDLE_SELECTOR = '[data-bz-image-compare-handle]';
const AFTER_SELECTOR = '[data-bz-image-compare-item][data-side="after"]';
const POSITION = '--bz-image-compare-position';
const CLIP = '--bz-image-compare-clip';
const LINE = '--bz-image-compare-line';
const BIG_STEP = 10;

// Seconds in which the line covers about two thirds of the way that is left: on its way to a new
// position, and while it keeps up with a pointer that holds it.
const GLIDE = 0.1;
const HOLD = 0.03;
// How far the ends trail at most, as a share of the line's length and in pixels, and the speed, in
// pixels per second, that bends the line most of the way there.
const BEND_SHARE = 0.03;
const BEND_MAX = 24;
const BEND_SPEED = 200;
const BEND_EASE = 0.03;
// The bend is a parabola drawn with this many straight pieces.
const PIECES = 24;

try {
  CSS.registerProperty({ name: CLIP, syntax: '*', inherits: false });
} catch {
  /* registered already, or a browser without it: the clip is inherited, and only costs more */
}

const reducedMotion = (): boolean => window.matchMedia?.('(prefers-reduced-motion: reduce)').matches ?? false;

const clamp = (value: number): number => Math.min(100, Math.max(0, value));

const round = (value: number): number => Math.round(value * 1000) / 1000;

class ImageCompare {
  private pointerId: number | null = null;
  // A finger that has touched down and not moved yet: it may be the start of a page scroll.
  private undecided = false;
  private following = false;
  private reports = 0;
  private frame = 0;
  private answer: number | null = null;

  // What the screen shows while the line glides to `value`, and how far its ends trail, in pixels.
  private shown: number;
  private bend = 0;
  private glideFrame = 0;
  private glideTime = 0;
  // The line has reached the pointer that holds it, and keeps up from here on.
  private caught = false;

  constructor(
    private readonly root: HTMLElement,
    private readonly ref: DotNetObjectReference,
    private value: number,
  ) {
    this.shown = value;
    if (this.glides) this.rest();
    root.addEventListener('pointerdown', this.onPointerDown);
    root.addEventListener('mousedown', this.onMouseDown);
    root.addEventListener('pointermove', this.onPointerMove);
    root.addEventListener('pointerup', this.onPointerUp);
    root.addEventListener('pointercancel', this.onPointerCancel);
    root.addEventListener('pointerleave', this.onPointerLeave);
    root.addEventListener('keydown', this.onKeyDown);
    root.addEventListener('dragstart', this.onDragStart);
  }

  private get disabled(): boolean {
    return this.root.hasAttribute('data-disabled');
  }

  private get vertical(): boolean {
    return this.root.dataset.orientation === 'vertical';
  }

  private get rtl(): boolean {
    return !this.vertical && getComputedStyle(this.root).direction === 'rtl';
  }

  private fromPointer(event: PointerEvent): number {
    const rect = this.root.getBoundingClientRect();
    if (this.vertical) return rect.height > 0 ? clamp(((event.clientY - rect.top) / rect.height) * 100) : 0;
    if (rect.width <= 0) return 0;
    const share = clamp(((event.clientX - rect.left) / rect.width) * 100);
    return this.rtl ? 100 - share : share;
  }

  private get glides(): boolean {
    return this.root.hasAttribute('data-glide') && !reducedMotion();
  }

  private show(value: number): void {
    this.value = value;
    if (!this.glides) {
      this.stop();
      this.shown = value;
      this.bend = 0;
      this.settle();
      return;
    }
    // Once now: a style attribute that was written anew has lost the position it had.
    this.paint();
    if (this.glideFrame) return;
    this.glideTime = performance.now();
    this.glideFrame = requestAnimationFrame(this.glide);
  }

  private stop(): void {
    if (this.glideFrame) cancelAnimationFrame(this.glideFrame);
    this.glideFrame = 0;
  }

  private glide = (now: number): void => {
    const rect = this.root.getBoundingClientRect();
    const [along, across] = this.vertical ? [rect.height, rect.width] : [rect.width, rect.height];
    // A page that was busy, or in the background, goes on from where it was instead of leaping.
    const seconds = Math.min(Math.max(now - this.glideTime, 1) / 1000, 0.05);
    this.glideTime = now;

    const left = this.value - this.shown;
    if (this.pointerId !== null && Math.abs(left) < 1) this.caught = true;
    const pace = this.pointerId !== null && this.caught ? HOLD : GLIDE;
    const travelled = left * (1 - Math.exp(-seconds / pace));
    this.shown += travelled;

    const speed = ((travelled / 100) * along) / seconds;
    const pull = Math.min(across * BEND_SHARE, BEND_MAX) * Math.tanh(speed / BEND_SPEED);
    this.bend += (pull - this.bend) * (1 - Math.exp(-seconds / BEND_EASE));

    const arrived = (Math.abs(this.value - this.shown) / 100) * along < 0.1 && Math.abs(this.bend) < 0.1;
    if (arrived) {
      this.shown = this.value;
      this.bend = 0;
    }
    this.glideFrame = arrived ? 0 : requestAnimationFrame(this.glide);
    if (arrived) this.settle();
    else this.paint();
  };

  /** This component's own part, and not the one of a comparison inside an image. */
  private part(selector: string): HTMLElement | null {
    return (
      [...this.root.querySelectorAll<HTMLElement>(selector)].find((el) => el.parentElement?.closest(ROOT_SELECTOR) === this.root) ?? null
    );
  }

  /** The line stands where it should: for good, or until the pointer that has it moves on. */
  private settle(): void {
    if (this.pointerId !== null || this.following) this.paint();
    else this.rest();
  }

  /** One property on the root again, and the stylesheet does the rest, in either direction. */
  private rest(): void {
    this.root.toggleAttribute('data-curved', this.glides);
    this.root.style.setProperty(POSITION, `${round(this.shown)}%`);
    this.part(AFTER_SELECTOR)?.style.removeProperty(CLIP);
    const handle = this.part(HANDLE_SELECTOR);
    handle?.style.removeProperty(POSITION);
    handle?.style.removeProperty(LINE);
  }

  private paint(): void {
    // Read first, write after: a read in between would have the browser restyle twice.
    const { glides, rtl, vertical } = this;
    const after = this.part(AFTER_SELECTOR)?.style;
    const handle = this.part(HANDLE_SELECTOR)?.style;
    handle?.setProperty(POSITION, `${round(this.shown)}%`);
    this.root.toggleAttribute('data-curved', glides);
    if (!glides) {
      const cut = `${round(this.shown)}%`;
      after?.setProperty(CLIP, vertical ? `inset(${cut} 0 0 0)` : rtl ? `inset(0 ${cut} 0 0)` : `inset(0 0 0 ${cut})`);
      handle?.removeProperty(LINE);
      return;
    }

    // Percentages and pixels, so the shape stays right when the images change size between frames.
    const [position, bend] = rtl ? [100 - this.shown, -this.bend] : [this.shown, this.bend];
    const end = rtl ? '0%' : '100%';
    const point = (main: string, cross: string): string => (vertical ? `${cross} ${main}` : `${main} ${cross}`);
    const line = (shift: number): string[] =>
      Array.from({ length: PIECES + 1 }, (_, i) => {
        const fromMiddle = (i / PIECES) * 2 - 1;
        const offset = shift - bend * fromMiddle * fromMiddle;
        return point(`calc(${round(position)}% + ${round(offset)}px)`, `${round((i / PIECES) * 100)}%`);
      });
    after?.setProperty(CLIP, `polygon(${[...line(0), point(end, '100%'), point(end, '0%')].join(',')})`);
    handle?.setProperty(LINE, `polygon(${[...line(-1), ...line(1).reverse()].join(',')})`);
  }

  /** Shows the position now and reports it once per frame, however fast the pointer moves. */
  private move(value: number): void {
    const next = Math.round(value * 10) / 10;
    if (next === this.value) return;
    this.show(next);
    this.answer = null;
    if (this.frame) return;
    this.frame = requestAnimationFrame(() => {
      this.frame = 0;
      void this.report();
    });
  }

  private async report(): Promise<void> {
    const sent = this.value;
    const report = ++this.reports;
    const settled = await invokeDotNetResult(this.ref, sent, 'OnInput', sent);
    // Only the answer to the newest report counts, and only when it is not what was asked for.
    if (report !== this.reports || settled === sent) return;
    if (this.pointerId !== null) this.answer = settled;
    else this.show(settled);
  }

  private async commit(): Promise<void> {
    if (this.frame) {
      cancelAnimationFrame(this.frame);
      this.frame = 0;
      await this.report();
    }
    void invokeDotNet(this.ref, 'OnCommit');
  }

  // --- pointer ---

  private onPointerDown = (event: PointerEvent): void => {
    if (this.disabled || event.button !== 0 || this.pointerId !== null) return;
    if (!this.takes(event)) return;

    this.pointerId = event.pointerId;
    this.caught = false;
    this.undecided = event.pointerType === 'touch';
    try {
      this.root.setPointerCapture(event.pointerId);
    } catch {
      /* no active pointer to capture - the root's own listeners still follow it */
    }
    this.root.setAttribute('data-dragging', '');
    focusByPointer(this.part(HANDLE_SELECTOR), { preventScroll: true });
    if (!this.undecided) this.move(this.fromPointer(event));
  };

  /** Whether a press is the divider's: a link or a button over the images keeps its own, and with
   *  data-handle-only so does everything that is not the divider. */
  private takes(event: Event): boolean {
    const target = event.target as Element | null;
    if (target?.closest?.('a, button, input, select, textarea')) return false;
    return !this.root.hasAttribute('data-handle-only') || !!target?.closest?.(HANDLE_SELECTOR);
  }

  // The browser's own answer to a press on an image is to focus nothing, which would take the focus
  // off the handle again.
  private onMouseDown = (event: MouseEvent): void => {
    if (!this.disabled && event.button === 0 && this.takes(event)) event.preventDefault();
  };

  private onPointerMove = (event: PointerEvent): void => {
    if (this.disabled) return;
    if (event.pointerId === this.pointerId) {
      this.undecided = false;
      this.move(this.fromPointer(event));
    } else if (this.pointerId === null && event.pointerType !== 'touch' && this.root.hasAttribute('data-follow-pointer')) {
      this.following = true;
      this.move(this.fromPointer(event));
    }
  };

  private onPointerUp = (event: PointerEvent): void => {
    if (event.pointerId !== this.pointerId) return;
    // A tap that never moved: the divider goes where it landed.
    if (this.undecided) this.move(this.fromPointer(event));
    this.release();
  };

  // The browser took the finger for a page scroll. Nothing moved, so there is nothing to undo.
  private onPointerCancel = (event: PointerEvent): void => {
    if (event.pointerId === this.pointerId) this.release();
  };

  private onPointerLeave = (): void => {
    if (!this.following || this.pointerId !== null) return;
    this.following = false;
    if (!this.glideFrame) this.settle();
    void this.commit();
  };

  private release(): void {
    this.pointerId = null;
    this.undecided = false;
    this.root.removeAttribute('data-dragging');
    if (this.answer !== null) this.show(this.answer);
    else if (!this.glideFrame) this.settle();
    this.answer = null;
    void this.commit();
  }

  // The browser's own image drag would end the gesture on the first move.
  private onDragStart = (event: DragEvent): void => {
    if (this.takes(event)) event.preventDefault();
  };

  // --- keyboard (on the handle) ---

  private onKeyDown = (event: KeyboardEvent): void => {
    if (this.disabled || event.metaKey || event.ctrlKey || event.altKey) return;
    if (!(event.target as Element | null)?.closest?.(HANDLE_SELECTOR)) return;

    const step = event.shiftKey ? BIG_STEP : parseFloat(this.root.dataset.step ?? '1') || 1;
    // The arrows point where the line goes; the ones across it do nothing.
    const forward = this.vertical ? 'ArrowDown' : this.rtl ? 'ArrowLeft' : 'ArrowRight';
    const back = this.vertical ? 'ArrowUp' : this.rtl ? 'ArrowRight' : 'ArrowLeft';
    let next: number;
    switch (event.key) {
      case forward:
        next = this.value + step;
        break;
      case back:
        next = this.value - step;
        break;
      case 'PageDown':
        next = this.value + BIG_STEP;
        break;
      case 'PageUp':
        next = this.value - BIG_STEP;
        break;
      case 'Home':
        next = 0;
        break;
      case 'End':
        next = 100;
        break;
      default:
        return;
    }
    event.preventDefault();
    this.move(clamp(next));
    void this.commit();
  };

  /** The page set a position of its own. A drag in progress keeps the line and takes it at the end. */
  sync = (value: number): void => {
    this.reports++;
    if (this.pointerId !== null) this.answer = value;
    else this.show(value);
  };

  dispose = (): void => {
    if (this.frame) cancelAnimationFrame(this.frame);
    this.stop();
    this.root.removeEventListener('pointerdown', this.onPointerDown);
    this.root.removeEventListener('mousedown', this.onMouseDown);
    this.root.removeEventListener('pointermove', this.onPointerMove);
    this.root.removeEventListener('pointerup', this.onPointerUp);
    this.root.removeEventListener('pointercancel', this.onPointerCancel);
    this.root.removeEventListener('pointerleave', this.onPointerLeave);
    this.root.removeEventListener('keydown', this.onKeyDown);
    this.root.removeEventListener('dragstart', this.onDragStart);
  };
}

/** Attaches the divider's pointer and keyboard behaviour; null when the element is already gone. */
export const createImageCompare = (
  root: HTMLElement | null,
  ref: DotNetObjectReference,
  value: number,
): ImageCompare | null => (root instanceof HTMLElement ? new ImageCompare(root, ref, value) : null);
