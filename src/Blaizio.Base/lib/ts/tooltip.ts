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

export const hasVisibleFocus = (anchorId: string): boolean => {
  if (focusinWasTabReturn) return false;
  const el = document.querySelector(`[data-bz-tooltip-anchor='${anchorId}']`);
  return el instanceof HTMLElement && el.matches(':focus-visible');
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
