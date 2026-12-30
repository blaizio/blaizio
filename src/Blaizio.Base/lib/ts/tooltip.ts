/**
 * Tooltip helpers.
 *
 * hasVisibleFocus: whether the tooltip's anchor currently matches :focus-visible. The trigger
 * opens on focusin, but focus also lands on it programmatically - e.g. a dropdown sharing the
 * trigger restores focus there when it closes - and a tooltip popping up under a mouse that is
 * nowhere near the trigger reads as a glitch. :focus-visible tracks the user's input modality:
 * keyboard focus (Tab, or Escape-closing an overlay) matches and should show the tooltip
 * immediately; pointer-driven or programmatic focus does not, and the tooltip stays closed
 * until a genuine hover.
 *
 * One case slips past :focus-visible alone: returning to the tab. The browser restores focus to
 * the last-focused element and re-evaluates the heuristic as if the focus were keyboard-driven,
 * so a button the user merely CLICKED before switching away suddenly matches - and its tooltip
 * pops with the pointer nowhere near it. A focusin that lands in the same breath as the window
 * regaining focus is the restore, not the user, so it never opens. The stamp is taken on the
 * focusin event itself (synchronously, at module scope), because the interop call asking about
 * it arrives a round-trip later.
 *
 * createEscapeDismiss: closes an open tooltip on Escape wherever the focus is. A tooltip opened by
 * the pointer has the focus somewhere else on the page, so the trigger's own key handler never
 * hears the key.
 *
 * isTruncated: whether the tooltip's anchor shows text cut off by an ellipsis, for a tooltip that is
 * there only to show such a text in full.
 *
 * createLabelTooltip: the same for the rows of a tree, with one tooltip for all of them.
 */

import { invokeDotNet } from './core';

let windowFocusedAt = -Infinity;
let focusinWasTabReturn = false;

window.addEventListener('focus', () => {
  windowFocusedAt = performance.now();
});
document.addEventListener(
  'focusin',
  () => {
    focusinWasTabReturn = performance.now() - windowFocusedAt < 100;
  },
  true,
);

const visiblyFocused = (el: Element | null): boolean =>
  !focusinWasTabReturn && el instanceof HTMLElement && el.matches(':focus-visible');

const anchorOf = (anchorId: string): Element | null =>
  document.querySelector(`[data-bz-tooltip-anchor='${anchorId}']`);

export const hasVisibleFocus = (anchorId: string): boolean => visiblyFocused(anchorOf(anchorId));

/**
 * Whether the element itself ends its text in an ellipsis: on one line, or after the last of a
 * number of lines. Asked of the style and not of the overflow alone: a visually hidden text and a
 * decoration that sticks out of its button overflow as well.
 */
function endsInEllipsis(el: Element): boolean {
  if (el.scrollWidth <= el.clientWidth && el.scrollHeight <= el.clientHeight) return false;
  const style = getComputedStyle(el);
  if (style.overflowX === 'visible') return false;
  if (style.textOverflow === 'ellipsis' && el.scrollWidth > el.clientWidth) return true;
  // A tight line height lets letters stick out of the last line: less than half a line is not a line.
  return style.webkitLineClamp !== 'none' && el.scrollHeight - el.clientHeight > parseFloat(style.fontSize) / 2;
}

const truncatedIn = (el: Element): Element | undefined => [el, ...el.querySelectorAll('*')].find(endsInEllipsis);

export const isTruncated = (anchorId: string): boolean => {
  const el = anchorOf(anchorId);
  return !!el && !!truncatedIn(el);
};

/**
 * Reports Escape for as long as the tooltip is there. Not a dismissable layer: the topmost layer is
 * the only one that answers, so a tooltip on that stack would keep a press outside from closing the
 * popover beneath it. The key is not consumed either, a dialog around the trigger closes on it as
 * it does with no tooltip showing.
 */
export function createEscapeDismiss(dotNetRef: DotNetReference): { dispose(): void } {
  const onKeyDown = (event: KeyboardEvent): void => {
    // An Escape that ends a text composition belongs to the input method.
    if (event.key === 'Escape' && !event.isComposing) void invokeDotNet(dotNetRef, 'OnDismissRequested');
  };
  // Capture phase: a control that stops the key on its way up does not keep the tooltip open.
  document.addEventListener('keydown', onKeyDown, true);
  return { dispose: () => document.removeEventListener('keydown', onKeyDown, true) };
}

/**
 * Watches the rows of a tree and reports the one whose cut-off label is under the pointer or has the
 * keyboard focus, by its data-value. The label carries the tooltip's anchor hook while it is the one.
 */
export function createLabelTooltip(
  root: HTMLElement,
  dotNetRef: DotNetReference,
  anchorId: string,
  rowSelector: string,
): { dispose(): void } {
  let hoveredRow: Element | null = null;
  let label: Element | null = null;

  const release = (): void => {
    label?.removeAttribute('data-bz-tooltip-anchor');
    label = null;
    removals.disconnect();
  };

  const hide = (): void => {
    if (!label) return;
    release();
    void invokeDotNet(dotNetRef, 'OnLabelChanged', null, false);
  };

  // A row that goes away under a resting pointer (its branch closed, the data changed) sends no
  // event, and its tooltip would be left without a place.
  const removals = new MutationObserver(() => {
    if (!label?.isConnected) hide();
  });

  const show = (row: HTMLElement, focused: boolean): void => {
    const next = truncatedIn(row);
    // A marquee label shows its end to the pointer by itself. The keyboard has only the tooltip.
    if (!next || (!focused && next.hasAttribute('data-bz-marquee'))) {
      hide();
      return;
    }
    if (next === label) return;
    release();
    label = next;
    label.setAttribute('data-bz-tooltip-anchor', anchorId);
    removals.observe(root, { childList: true, subtree: true });
    void invokeDotNet(dotNetRef, 'OnLabelChanged', row.dataset.value, focused);
  };

  const onPointerOver = (event: PointerEvent): void => {
    const row = (event.target as Element).closest<HTMLElement>(rowSelector);
    // Also after a press: the row says no more until the pointer has been somewhere else.
    if (row === hoveredRow) return;
    hoveredRow = row;
    if (row) show(row, false);
    else hide();
  };

  const onPointerLeave = (): void => {
    hoveredRow = null;
    hide();
  };

  // Focus sits on a tree item: the row itself, or for a branch the element around its row and its
  // children, whose first row is its own. A field in a row (renaming) has a text of its own.
  const onFocusIn = (event: FocusEvent): void => {
    const target = event.target as HTMLElement;
    const row = target.matches(rowSelector) ? target
      : target.role === 'treeitem' ? target.querySelector<HTMLElement>(rowSelector) : null;
    if (row && visiblyFocused(target)) show(row, true);
    else hide();
  };

  const onFocusOut = (event: FocusEvent): void => {
    if (!root.contains(event.relatedTarget as Node | null)) hide();
  };

  root.addEventListener('pointerover', onPointerOver);
  root.addEventListener('pointerleave', onPointerLeave);
  root.addEventListener('pointerdown', hide);
  root.addEventListener('focusin', onFocusIn);
  root.addEventListener('focusout', onFocusOut);

  return {
    dispose: () => {
      root.removeEventListener('pointerover', onPointerOver);
      root.removeEventListener('pointerleave', onPointerLeave);
      root.removeEventListener('pointerdown', hide);
      root.removeEventListener('focusin', onFocusIn);
      root.removeEventListener('focusout', onFocusOut);
      release();
    },
  };
}
