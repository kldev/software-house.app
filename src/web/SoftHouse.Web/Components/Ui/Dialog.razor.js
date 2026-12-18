export function show(dialog, component) {
  const closed = () => component.invokeMethodAsync("Closed");
  // Selecting text in a field and letting go outside is not a click beside the window.
  let pressedBeside = false;
  dialog.addEventListener("pointerdown", (e) => (pressedBeside = e.target === dialog));
  dialog.addEventListener("click", (e) => {
    if (pressedBeside && e.target === dialog) dialog.close();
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
