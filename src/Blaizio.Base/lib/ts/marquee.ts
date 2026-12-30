/**
 * Marquee - hover-to-reveal for truncated text. This module finds elements marked
 * `data-bz-marquee` under a root, measures whether their text actually overflows, and stamps
 * `data-truncated` on the ones that do. While the pointer is on such a label, or anywhere on the
 * row around it, the label scrolls to its hidden end; when the pointer leaves it is back at rest at
 * once. Labels that fit are left untouched, so only ellipsised text ever moves.
 *
 * The label is SCROLLED, not indented: Chromium drops most repaints of a changing `text-indent` on
 * an ellipsised line, by transition and by script alike. The value advances while the pixels stand
 * still, then jump, and the label can stay blank after the way back. Every scroll step is painted.
 *
 * Re-measures on resize (the root AND each label), on subtree changes (new nodes - expanded tree
 * branches, virtualized rows), and once webfonts land, coalesced into one rAF pass.
 */

const SELECTOR = '[data-bz-marquee]';

/** A label that is moving or shows its end: the running frame and the position it heads for. */
interface Slide {
  raf: number;
  to: number;
}

const slides = new WeakMap<HTMLElement, Slide>();

const prefersReducedMotion = (): boolean =>
  window.matchMedia?.('(prefers-reduced-motion: reduce)').matches ?? false;

/** The part of the text that does not fit, in px. Scrolling the label does not change it. */
const overflow = (el: HTMLElement): number => el.scrollWidth - el.clientWidth;

/** Instant on purpose: a `scroll-behavior: smooth` from the page would trail behind every step. */
const scrollTo = (el: HTMLElement, left: number): void => el.scrollTo({ left, behavior: 'instant' });

/**
 * Scroll the label from wherever it is to `to` (negative in RTL, where the text is cut off on the
 * left) at `speed` px per second. Reduced motion, and a speed of 0 or less, go there at once.
 */
function slide(el: HTMLElement, to: number, speed: number): void {
  const running = slides.get(el);
  if (running?.to === to) return; // on its way there, or there already
  if (running) cancelAnimationFrame(running.raf);

  const state: Slide = { raf: 0, to };
  slides.set(el, state);
  // The ellipsis would cover the text as it moves by. It returns with the label at rest.
  el.style.textOverflow = 'clip';

  const from = el.scrollLeft;
  const travel = Math.abs(to - from);
  if (travel < 1 || !(speed > 0) || prefersReducedMotion()) {
    scrollTo(el, to);
    return;
  }
  const duration = travel / speed * 1000;
  const start = performance.now();
  const step = (now: number): void => {
    // A frame's time can lie before the call that asked for it.
    const p = Math.min(1, Math.max(0, (now - start) / duration));
    scrollTo(el, from + (to - from) * p);
    if (p < 1) state.raf = requestAnimationFrame(step);
  };
  state.raf = requestAnimationFrame(step);
}

/** Back to rest at once: nothing of the slide is left on the label. */
function reset(el: HTMLElement): void {
  const state = slides.get(el);
  if (!state) return;
  cancelAnimationFrame(state.raf);
  slides.delete(el);
  scrollTo(el, 0);
  el.style.removeProperty('text-overflow');
}

class Marquee {
  private readonly resizeObserver: ResizeObserver;
  private readonly mutationObserver: MutationObserver;
  private pending = false;
  /** The label under the pointer, or the one in the row under it. */
  private hovered: HTMLElement | null = null;

  constructor(private readonly root: HTMLElement, private speed: number, private readonly row?: string) {
    if (!root) {
      this.resizeObserver = undefined!;
      this.mutationObserver = undefined!;
      return;
    }

    this.resizeObserver = new ResizeObserver(() => this.schedule());
    this.mutationObserver = new MutationObserver(() => this.schedule());
    this.mutationObserver.observe(root, { childList: true, subtree: true, characterData: true });
    this.resizeObserver.observe(root);
    root.addEventListener('pointerover', this.onPointerOver);
    root.addEventListener('pointerleave', this.onPointerLeave);

    // Webfonts are the reason a first pass cannot be trusted: with fallback metrics a label often
    // FITS, so nothing is stamped, and the swap to the real face changes text width without
    // touching the DOM or the root's size - no observer would ever fire.
    document.fonts?.ready.then(this.onFontsLoaded);
    document.fonts?.addEventListener('loadingdone', this.onFontsLoaded);

    // The pointer can be parked on a label through a page load: no event is still to come for it.
    this.hovered = this.underPointer();
    this.schedule();
  }

  private onFontsLoaded = (): void => this.schedule();

  private onPointerOver = (event: PointerEvent): void => this.hover(this.labelAt(event.target as Element));

  private onPointerLeave = (): void => this.hover(null);

  /** The label an element is in, or else the label of the row it is in. */
  private labelAt(target: Element | undefined): HTMLElement | null {
    const label = target?.closest<HTMLElement>(SELECTOR)
      ?? (this.row ? target?.closest(this.row)?.querySelector<HTMLElement>(SELECTOR) : null);
    return label && this.root.contains(label) ? label : null;
  }

  private underPointer(): HTMLElement | null {
    return this.labelAt([...this.root.querySelectorAll(':hover')].at(-1));
  }

  private hover(label: HTMLElement | null): void {
    if (label === this.hovered) return;
    if (this.hovered) reset(this.hovered);
    this.hovered = label;
    this.reveal();
  }

  /** Show the end of the hovered label's text. The distance is read now: the layout may have changed. */
  private reveal(): void {
    const el = this.hovered;
    if (!el) return;
    const distance = overflow(el);
    if (distance > 1) slide(el, getComputedStyle(el).direction === 'rtl' ? -distance : distance, this.speed);
  }

  /** A new speed, from the next slide on. */
  update = (speed: number): void => {
    this.speed = speed;
  };

  private schedule(): void {
    if (this.pending) return;
    this.pending = true;
    const run = () => {
      if (!this.pending) return;
      this.pending = false;
      this.measureAll();
    };
    // rAF coalesces measurement with the next paint, but a hidden or background tab never ticks
    // it - the timeout fallback guarantees the pass still lands (whichever fires first wins).
    requestAnimationFrame(run);
    setTimeout(run, 100);
  }

  private measureAll(): void {
    for (const el of this.root.querySelectorAll<HTMLElement>(SELECTOR)) {
      // Per-label observation, not just the root: a label narrows when a sibling column grows or
      // an ancestor reflows without the root itself changing size. Observing an element already
      // observed is a no-op, so this is safe to redo every pass.
      this.resizeObserver.observe(el);

      const truncated = overflow(el) > 1;
      el.toggleAttribute('data-truncated', truncated);
      if (!truncated) reset(el);
    }

    // The label under the pointer may be a new element, or only now too long for its box.
    if (this.hovered && !this.hovered.isConnected) this.hovered = this.underPointer();
    this.reveal();
  }

  dispose = (): void => {
    this.pending = false;
    this.hovered = null;
    this.root?.removeEventListener('pointerover', this.onPointerOver);
    this.root?.removeEventListener('pointerleave', this.onPointerLeave);
    for (const el of this.root?.querySelectorAll<HTMLElement>(SELECTOR) ?? []) reset(el);
    this.resizeObserver?.disconnect();
    this.mutationObserver?.disconnect();
    document.fonts?.removeEventListener('loadingdone', this.onFontsLoaded);
  };
}

/**
 * Watch a root's `[data-bz-marquee]` descendants, stamp the ones that are cut off and slide them
 * under the pointer at `speed` px per second. `row` selects the elements whose whole surface counts
 * as hovering their label.
 */
export const createMarquee = (root: HTMLElement, speed: number, row?: string): Marquee => new Marquee(root, speed, row);
