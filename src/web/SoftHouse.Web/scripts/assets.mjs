// Copies what the pages need out of node_modules into wwwroot, which is kept in git: `dotnet run` needs no Node.
//  - fonts/: Latin and Latin Extended of each font, and fonts.css
//  - icons.svg: the Lucide icons listed here, for Components/Ui/Icon.razor
import { copyFileSync, mkdirSync, readFileSync, writeFileSync } from "node:fs";

const icons = [
  "arrow-down", "arrow-right", "arrow-up", "building-2", "calendar", "calendar-check", "calendar-clock", "chart-column", "check", "chevron-down", "chevron-left", "chevron-right", "chevrons-up-down", "circle", "circle-dot", "clock",
  "folder-kanban", "funnel", "handshake", "house", "key-round", "lock", "lock-open", "log-out", "mail", "menu", "phone", "plus", "search", "send", "table", "trash-2", "triangle-alert", "undo-2", "users", "x",
];
const fonts = ["bricolage-grotesque", "geist", "geist-mono"];

mkdirSync("wwwroot/fonts", { recursive: true });
let css = "/* Written by scripts/assets.mjs. */\n";
for (const font of fonts) {
  const root = `node_modules/@fontsource-variable/${font}`;
  for (const [face, file] of readFileSync(`${root}/index.css`, "utf8").matchAll(/@font-face\s*{[^}]*?url\(\.\/files\/([^)]+)\)[^}]*}/g)) {
    if (!/-latin(-ext)?-wght-normal/.test(file)) continue;
    copyFileSync(`${root}/files/${file}`, `wwwroot/fonts/${file}`);
    css += `${face.replace("./files/", "./")}\n`;
  }
}
writeFileSync("wwwroot/fonts/fonts.css", css);

const symbols = icons.map((name) => {
  const svg = readFileSync(`node_modules/lucide-static/icons/${name}.svg`, "utf8");
  const shapes = svg.slice(svg.indexOf(">", svg.indexOf("<svg")) + 1, svg.lastIndexOf("</svg>"));
  return `<symbol id="${name}" viewBox="0 0 24 24">${shapes.replace(/\s*\n\s*/g, "")}</symbol>`;
});
writeFileSync("wwwroot/icons.svg", `<svg xmlns="http://www.w3.org/2000/svg">\n${symbols.join("\n")}\n</svg>\n`);
