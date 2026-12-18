export function show(dialog, component) {
  const closed = () => component.invokeMethodAsync("Closed");
  // A click beside a form must not throw away what was typed; only a window without a form closes that way.
  // Selecting text and letting go outside is not a click beside the window either.
  let pressedBeside = false;
  dialog.addEventListener("pointerdown", (e) => (pressedBeside = e.target === dialog));
  dialog.addEventListener("click", (e) => {
    if (pressedBeside && e.target === dialog && !dialog.querySelector("form")) dialog.close();
  });
  dialog.addEventListener("close", closed);
  dialog.showModal();
  return {
    // Called just before the page removes the window. Closing it gives focus back to the button that opened it.
    leave() {
      dialog.removeEventListener("close", closed);
      dialog.close();
    },
  };
}
