const moves = new Set(["ArrowLeft", "ArrowRight", "ArrowUp", "ArrowDown", "Home", "End", "PageUp", "PageDown"]);

export function init(popover) {
  // These move the day or the hour; the page behind must not scroll with them.
  popover.addEventListener("keydown", (e) => {
    if (moves.has(e.key)) e.preventDefault();
  });
}

export function rendered(popover, focus) {
  if (focus) document.getElementById(focus)?.focus();
  for (const option of popover.querySelectorAll('[role="option"][aria-selected="true"]')) {
    // Not scrollIntoView: that would scroll the page too.
    const column = option.parentElement;
    column.scrollTop = option.offsetTop - (column.clientHeight - option.clientHeight) / 2;
  }
}
