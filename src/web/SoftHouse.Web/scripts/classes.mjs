// Tailwind classes in their canonical form: what VS Code's Tailwind extension marks with "can be written as"
// (suggestCanonicalClasses), checked over every .razor and .cs file of the project.
//   npm run classes        lists them; exit code 1 when there is something to fix
//   npm run classes:fix    rewrites them in place
// Only a class whose canonical form compiles to the same CSS is rewritten. A canonical form that reads another variable
// is listed and left alone.
import { readFileSync, writeFileSync } from "node:fs";
import { createRequire } from "node:module";
import path from "node:path";

const require = createRequire(import.meta.url);
const { __unstable__loadDesignSystem } = require("@tailwindcss/node");
const { Scanner } = require("@tailwindcss/oxide");

const fix = process.argv.includes("--fix");
const root = path.resolve(import.meta.dirname, "..");
const styles = path.join(root, "Styles");

// The same theme the build uses (Styles/app.css with its imports); 16 px root.
const design = await __unstable__loadDesignSystem(readFileSync(path.join(styles, "app.css"), "utf8"), { base: styles });
const rem = 16;

// The CSS of a class without its own selector, so two names of the same rule compare equal.
const escape = (name) => name.replace(/[^a-zA-Z0-9_-]/g, (c) => `\\${c}`);
const cssOf = (name) => {
  const [css] = design.candidatesToCss([name]);
  return css === null ? null : css.replaceAll(`.${escape(name)}`, ".class").replace(/\s+/g, " ");
};

const verdicts = new Map(); // candidate -> { to, same } | null
function verdict(candidate) {
  if (!verdicts.has(candidate)) {
    const css = cssOf(candidate);
    const [to] = css === null ? [candidate] : design.canonicalizeCandidates([candidate], { rem });
    verdicts.set(candidate, to === candidate ? null : { to, same: cssOf(to) === css });
  }
  return verdicts.get(candidate);
}

const scanner = new Scanner({ sources: [{ base: root, pattern: "**/*", negated: false }] });
scanner.scan();
const files = scanner.files.filter((f) => /\.(razor|cs)$/.test(f)).sort();

let fixable = 0;
let kept = 0;
for (const file of files) {
  const content = readFileSync(file, "utf8");
  const found = scanner.getCandidatesWithPositions({ content, extension: path.extname(file).slice(1) });
  const changes = [];
  for (const { candidate, position } of found) {
    const v = verdict(candidate);
    // The scanner's position counts characters; check it, as a candidate can also come from inside a longer word.
    if (v === null || content.slice(position, position + candidate.length) !== candidate) continue;
    const line = content.slice(0, position).split("\n").length;
    const where = `${path.relative(root, file)}:${line}`;
    if (v.same) {
      fixable++;
      changes.push({ position, candidate, to: v.to });
      console.log(`${where}  ${candidate} → ${v.to}`);
    } else {
      kept++;
      console.log(`${where}  ${candidate} → ${v.to}  (kept: other CSS)`);
    }
  }
  if (fix && changes.length > 0) {
    let text = content;
    for (const { position, candidate, to } of changes.sort((a, b) => b.position - a.position))
      text = text.slice(0, position) + to + text.slice(position + candidate.length);
    writeFileSync(file, text);
  }
}

console.log(
  fixable === 0
    ? `All classes are canonical (${files.length} files).`
    : fix
      ? `Rewrote ${fixable} classes.`
      : `${fixable} classes can be written shorter: npm run classes:fix`,
);
if (kept > 0) console.log(`${kept} kept, because the canonical form gives other CSS.`);
process.exit(!fix && fixable > 0 ? 1 : 0);
