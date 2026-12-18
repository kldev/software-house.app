// The keyboard and the opening of the list, in the browser: a key must not wait for the server, and only here can it be
// kept from sending the form (Enter) or closing the dialog around it (Esc).
export function init(root) {
  const input = root.querySelector('[role="combobox"]');
  const popover = root.querySelector("[popover]");
  const list = popover.querySelector('[role="listbox"]');
  const options = () => [...list.querySelectorAll('[role="option"]')];
  const isOpen = () => popover.matches(":popover-open");
  let active = null;

  const activate = (option) => {
    active = option ?? null;
    for (const other of options()) other.setAttribute("aria-selected", String(other === active));
    if (active) {
      input.setAttribute("aria-activedescendant", active.id);
      // Not scrollIntoView: that would scroll the page too.
      const top = active.offsetTop - list.offsetTop;
      if (top < list.scrollTop) list.scrollTop = top;
      else if (top + active.offsetHeight > list.scrollTop + list.clientHeight) list.scrollTop = top + active.offsetHeight - list.clientHeight;
    } else input.removeAttribute("aria-activedescendant");
  };
  const open = () => {
    if (isOpen()) return;
    popover.showPopover();
    input.setAttribute("aria-expanded", "true");
  };
  const close = () => {
    activate(null);
    if (!isOpen()) return;
    popover.hidePopover();
    input.setAttribute("aria-expanded", "false");
  };
  // Enter takes the first row only when the rows answer what is in the field now.
  const offerFirst = () => activate(input.value.trim() && list.dataset.foundWith === input.value ? options()[0] : null);

  new MutationObserver(() => {
    if (isOpen()) offerFirst();
  }).observe(list, { childList: true, attributes: true, attributeFilter: ["data-found-with"] });

  input.addEventListener("click", open);
  input.addEventListener("input", () => {
    open();
    activate(null);
  });
  input.addEventListener("keydown", (e) => {
    if (e.isComposing) return;
    if (e.key === "ArrowDown" || e.key === "ArrowUp") {
      e.preventDefault();
      const all = options();
      const step = e.key === "ArrowDown" ? 1 : -1;
      const from = active ? all.indexOf(active) : step > 0 ? -1 : 0;
      open();
      if (all.length) activate(all[(from + step + all.length) % all.length]);
    } else if (e.key === "Enter" && isOpen()) {
      e.preventDefault();
      active?.click();
    } else if (e.key === "Escape" && isOpen()) {
      e.preventDefault();
      e.stopPropagation();
      close();
    }
  });
  // Pressing the mouse on the list must not take focus from the field.
  popover.addEventListener("mousedown", (e) => e.preventDefault());
  list.addEventListener("click", (e) => {
    if (e.target.closest('[role="option"]')) close();
  });
  root.addEventListener("click", (e) => {
    if (e.target.closest("[data-clear]")) input.focus();
  });
  root.addEventListener("focusout", (e) => {
    if (!root.contains(e.relatedTarget)) close();
  });
}
