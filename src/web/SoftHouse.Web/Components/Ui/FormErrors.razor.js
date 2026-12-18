// Takes the person to what is wrong: the first wrong field, or the message about the whole form.
export function show(errors) {
  const wrong = errors.closest("form")?.querySelector('[aria-invalid="true"]');
  if (wrong) wrong.focus();
  else errors.scrollIntoView({ block: "nearest" });
}
