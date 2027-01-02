/**
 * Tour - the light around a step's target and the card beside it.
 *
 * The surface covers the screen: a layer that keeps presses off the page, the light (a hole whose
 * shadow darkens everything else) and the card. Both follow the target on every frame, so they
 * stay on it while the page scrolls or shifts. On the way from one target to the next the surface
 * carries data-moving, which is when the styles may animate the position; at any other time an
 * animated position would trail behind the page.
 */

import { arrow, autoUpdate, computePosition, flip, offset, shift, type Placement } from '@floating-ui/dom';
import { invokeDotNet, isEditableTarget } from './core';
import type { DotNetObjectReference } from './core';

interface StepOptions {
  step: number;
  target: string | null;
  side: 'top' | 'right' | 'bottom' | 'left';
  align: 'start' | 'center' | 'end';
  sideOffset: number;
  padding: number;
  interactive: boolean;
  keyboard: boolean;
}

const WAIT = 500;
const TRAVEL = 320;
const EDGE = 12;
const opposite = { top: 'bottom', right: 'left', bottom: 'top', left: 'right' } as const;

const find = (selector: string): Element | null => {
  try {
    for (const element of document.querySelectorAll(selector)) {
      const { width, height } = element.getBoundingClientRect();
      if (width > 0 && height > 0) return element;
    }
  } catch {
    console.warn(`Blaizio Tour: "${selector}" is not a CSS selector. The step was passed over.`);
  }
  return null;
};

const waitFor = async (selector: string): Promise<Element | null> => {
  const until = performance.now() + WAIT;
  let element = find(selector);
  while (!element && performance.now() < until) {
    await new Promise((resolve) => setTimeout(resolve, 50));
    element = find(selector);
  }
  return element;
};

/** Whether something visible matches, now or within half a second (a panel may still be opening). */
export const waitForTarget = async (selector: string): Promise<boolean> => (await waitFor(selector)) !== null;

class Tour {
  private readonly card: HTMLElement;
  private readonly light: HTMLElement;
  private readonly blocker: HTMLElement;
  private readonly arrowEl: HTMLElement | null;
  private options: StepOptions | null = null;
  private stopFollowing: (() => void) | null = null;
  private travel = 0;
  private request = 0;

  constructor(
    private readonly root: HTMLElement,
    private readonly ref: DotNetObjectReference,
  ) {
    this.card = root.querySelector<HTMLElement>('[data-bz-tour-card]')!;
    this.light = root.querySelector<HTMLElement>('[data-bz-tour-light]')!;
    this.blocker = root.querySelector<HTMLElement>('[data-bz-tour-blocker]')!;
    this.arrowEl = this.card.querySelector<HTMLElement>('[data-bz-arrow]');
    this.card.addEventListener('keydown', this.onKeyDown);
  }

  show = async (options: StepOptions): Promise<void> => {
    const request = ++this.request;
    const target = options.target ? await waitFor(options.target) : null;
    // Another step was asked for meanwhile, or the tour is over.
    if (request !== this.request) return;
    if (options.target && !target) {
      void invokeDotNet(this.ref, 'OnTargetMissing', options.step);
      return;
    }

    const first = this.options === null;
    this.options = options;
    this.stopFollowing?.();
    const scrolls = target !== null && this.bringIntoView(target);
    // A page that scrolls carries the light along: animating it on top would chase the target.
    if (!first && !scrolls) this.startTravel();

    if (target) {
      this.stopFollowing = autoUpdate(target, this.card, () => void this.place(target), { animationFrame: true });
    } else {
      const center = (): void => void this.place(null);
      window.addEventListener('resize', center);
      this.stopFollowing = () => window.removeEventListener('resize', center);
      center();
    }
    this.keepFocus();
  };

  private bringIntoView(target: Element): boolean {
    const box = target.getBoundingClientRect();
    const inside =
      box.top >= EDGE &&
      box.left >= 0 &&
      box.bottom <= window.innerHeight - EDGE &&
      box.right <= window.innerWidth;
    if (inside) return false;
    const calm = matchMedia('(prefers-reduced-motion: reduce)').matches;
    // A target taller than the screen is read from its top.
    const block = box.height > window.innerHeight * 0.6 ? 'start' : 'center';
    target.scrollIntoView({ block, inline: 'nearest', behavior: calm ? 'auto' : 'smooth' });
    return true;
  }

  private startTravel(): void {
    this.root.setAttribute('data-moving', '');
    clearTimeout(this.travel);
    this.travel = window.setTimeout(() => this.root.removeAttribute('data-moving'), TRAVEL);
  }

  private async place(target: Element | null): Promise<void> {
    const options = this.options!;
    const request = this.request;
    let lit: DOMRect;
    if (target) {
      const box = target.getBoundingClientRect();
      lit = new DOMRect(
        box.x - options.padding,
        box.y - options.padding,
        box.width + options.padding * 2,
        box.height + options.padding * 2,
      );
    } else {
      lit = new DOMRect(window.innerWidth / 2, window.innerHeight / 2, 0, 0);
    }
    this.light.toggleAttribute('data-empty', !target);
    this.light.style.left = `${lit.x}px`;
    this.light.style.top = `${lit.y}px`;
    this.light.style.width = `${lit.width}px`;
    this.light.style.height = `${lit.height}px`;
    this.light.style.visibility = 'visible';
    // A clipped-out part of an element takes no presses: they reach the target underneath.
    this.blocker.style.clipPath =
      target && options.interactive
        ? `path(evenodd, "M0 0H${window.innerWidth}V${window.innerHeight}H0ZM${lit.left} ${lit.top}H${lit.right}V${lit.bottom}H${lit.left}Z")`
        : '';

    let x: number;
    let y: number;
    if (target) {
      const middleware = [
        offset(options.sideOffset + (this.arrowEl ? this.arrowEl.offsetHeight / 2 : 0)),
        flip({ padding: EDGE, fallbackAxisSideDirection: 'start' }),
        shift({ padding: EDGE, crossAxis: true }),
      ];
      if (this.arrowEl) middleware.push(arrow({ element: this.arrowEl, padding: 10 }));
      const placement = (options.align === 'center' ? options.side : `${options.side}-${options.align}`) as Placement;
      const result = await computePosition({ getBoundingClientRect: () => lit, contextElement: target }, this.card, {
        strategy: 'fixed',
        placement,
        middleware,
      });
      if (request !== this.request) return;
      ({ x, y } = result);
      const side = result.placement.split('-')[0] as keyof typeof opposite;
      this.card.setAttribute('data-side', side);
      if (this.arrowEl) {
        const at = result.middlewareData.arrow;
        this.arrowEl.style.left = at?.x != null ? `${at.x}px` : '';
        this.arrowEl.style.top = at?.y != null ? `${at.y}px` : '';
        this.arrowEl.style.right = '';
        this.arrowEl.style.bottom = '';
        this.arrowEl.style.setProperty(opposite[side], `${1 - this.arrowEl.offsetWidth}px`);
        // Pushed back over a target that fills the screen, the card has nothing to point at.
        this.arrowEl.style.visibility = this.overlaps(lit, x, y) ? 'hidden' : '';
      }
    } else {
      x = (window.innerWidth - this.card.offsetWidth) / 2;
      y = (window.innerHeight - this.card.offsetHeight) / 2;
      this.card.setAttribute('data-side', 'center');
      if (this.arrowEl) this.arrowEl.style.visibility = 'hidden';
    }
    this.card.style.left = `${Math.round(x)}px`;
    this.card.style.top = `${Math.round(y)}px`;
    this.card.style.visibility = 'visible';
  }

  private overlaps(lit: DOMRect, x: number, y: number): boolean {
    return (
      x < lit.right && x + this.card.offsetWidth > lit.left && y < lit.bottom && y + this.card.offsetHeight > lit.top
    );
  }

  /** A button that went away with the last step (Back, on the first one) leaves the focus nowhere. */
  private keepFocus(): void {
    requestAnimationFrame(() => {
      const active = document.activeElement;
      const lost = !active || active === document.body || (active instanceof HTMLButtonElement && active.disabled);
      if (lost && this.card.isConnected) this.card.focus({ preventScroll: true });
    });
  }

  private onKeyDown = (event: KeyboardEvent): void => {
    if (!this.options?.keyboard || event.altKey || event.ctrlKey || event.metaKey || event.shiftKey) return;
    if (event.key !== 'ArrowLeft' && event.key !== 'ArrowRight') return;
    if (event.defaultPrevented || isEditableTarget(event.target)) return;
    event.preventDefault();
    const rtl = getComputedStyle(this.card).direction === 'rtl';
    void invokeDotNet(this.ref, 'OnArrowKey', (event.key === 'ArrowRight') !== rtl);
  };

  dispose = (): void => {
    this.request++;
    this.stopFollowing?.();
    clearTimeout(this.travel);
    this.card.removeEventListener('keydown', this.onKeyDown);
  };
}

const noop = { show: async () => {}, dispose: () => {} };

/** Attaches the tour's surface; inert when the element is already gone. */
export const createTour = (root: HTMLElement | null, ref: DotNetObjectReference): Tour | typeof noop =>
  root instanceof HTMLElement ? new Tour(root, ref) : noop;
