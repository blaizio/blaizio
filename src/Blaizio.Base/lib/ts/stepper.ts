/**
 * Keyboard focus across a stepper's steps. A Next button that lives inside a step's content is
 * removed together with it, and the browser then leaves the focus on the page itself: the next Tab
 * starts from the top, and a screen reader says nothing. The content that took over is focused
 * instead. Focus that is still somewhere real (a Next button outside the content) stays there.
 */
export const recoverFocus = (content: HTMLElement | null): void => {
  if (!(content instanceof HTMLElement)) return;
  const active = document.activeElement;
  const lost = !active || active === document.body || (active instanceof HTMLButtonElement && active.disabled);
  if (lost) content.focus({ preventScroll: false });
};
