// Scrolls the month sideways, and only the month, so that today is in the middle between the project and the sum.
export function showToday() {
  const today = document.querySelector(".hours thead .hours__today");
  const frame = today?.closest(".table-frame");
  if (!frame) return;
  const project = frame.querySelector("thead .hours__row").offsetWidth;
  const sum = frame.querySelector("thead .hours__sum").offsetWidth;
  const free = frame.clientWidth - project - sum;
  frame.scrollLeft = today.offsetLeft - project - (free - today.offsetWidth) / 2;
}
