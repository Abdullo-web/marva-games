// Общие помощники для всех игр.

/** Создаёт элемент: h("button", { class: "btn", onclick }, "Текст") */
export function h(tag, props = {}, ...children) {
  const el = document.createElement(tag);
  for (const [key, value] of Object.entries(props)) {
    if (key === "class") el.className = value;
    else if (key in el) el[key] = value;
    else el.setAttribute(key, value);
  }
  el.append(...children.filter(c => c != null));
  return el;
}

export function cells(count, className, onclick) {
  return Array.from({ length: count }, (_, i) => h("button", { class: className, onclick: () => onclick(i), ariaLabel: `Клетка ${i + 1}` }));
}

export const css = name => getComputedStyle(document.documentElement).getPropertyValue(name).trim();

export const CARD_ICONS = ["🍎", "🚗", "🐱", "⚽", "🌵", "🎸", "🚀", "🍕"];

export function shuffle(list) {
  for (let i = list.length - 1; i > 0; i--) {
    const j = Math.floor(Math.random() * (i + 1));
    [list[i], list[j]] = [list[j], list[i]];
  }
  return list;
}

export function onKey(signal, handler, type = "keydown") {
  document.addEventListener(type, e => {
    if (e.target instanceof HTMLInputElement || e.ctrlKey || e.metaKey || e.altKey) return;
    if (handler(e) !== false) e.preventDefault();
  }, { signal });
}

const KEY_DIRS = {
  ArrowUp: 0, KeyW: 0, ArrowRight: 1, KeyD: 1, ArrowDown: 2, KeyS: 2, ArrowLeft: 3, KeyA: 3
};

/** Направления 0-3 (вверх, вправо, вниз, влево) с клавиатуры, свайпом и кнопками. */
export function directions(signal, area, onDir) {
  onKey(signal, e => {
    if (!(e.code in KEY_DIRS)) return false;
    onDir(KEY_DIRS[e.code]);
  });

  let start = null;
  area.addEventListener("pointerdown", e => { start = [e.clientX, e.clientY]; }, { signal });
  area.addEventListener("pointermove", e => {
    if (!start) return;
    const dx = e.clientX - start[0], dy = e.clientY - start[1];
    if (Math.max(Math.abs(dx), Math.abs(dy)) < 24) return;
    onDir(Math.abs(dx) > Math.abs(dy) ? (dx > 0 ? 1 : 3) : (dy > 0 ? 2 : 0));
    start = null;
  }, { signal });
  document.addEventListener("pointerup", () => { start = null; }, { signal });

  const key = (cls, text, dir, label) =>
    h("button", { class: cls, ariaLabel: label, onclick: () => onDir(dir) }, text);
  return h("div", { class: "pad" },
    key("up", "↑", 0, "Вверх"), key("left", "←", 3, "Влево"), key("", "↓", 2, "Вниз"), key("", "→", 1, "Вправо"));
}

export const LETTERS = "абвгдежзийклмнопрстуфхцчшщъыьэюя";

/** Буквы для виселицы. Возвращает элемент и функцию обновления. */
export function letterKeys(signal, onLetter) {
  const buttons = [...LETTERS].map(l => h("button", { onclick: () => onLetter(l) }, l));
  onKey(signal, e => {
    const letter = e.key.toLowerCase().replace("ё", "е");
    if (letter.length !== 1 || !LETTERS.includes(letter)) return false;
    onLetter(letter);
  });
  return {
    el: h("div", { class: "keys" }, ...buttons),
    update: (used, enabled) => buttons.forEach((b, i) => { b.disabled = !enabled || used.includes(LETTERS[i]); })
  };
}

const GALLOWS = [
  "M10 190H110", "M40 190V10H120V35", "M120 35a16 16 0 1 0 .1 0",
  "M120 67V125", "M120 80L95 105", "M120 80L145 105", "M120 125L98 160M120 125L142 160"
];

export function gallows() {
  const svg = document.createElementNS("http://www.w3.org/2000/svg", "svg");
  svg.setAttribute("viewBox", "0 0 160 200");
  svg.setAttribute("class", "gallows");
  svg.setAttribute("role", "img");
  return {
    el: svg,
    update(mistakes) {
      svg.setAttribute("aria-label", `Ошибок: ${mistakes} из 7`);
      svg.replaceChildren(...GALLOWS.slice(0, mistakes).map(d => {
        const path = document.createElementNS("http://www.w3.org/2000/svg", "path");
        path.setAttribute("d", d);
        return path;
      }));
    }
  };
}

/** Показывает текст: набранное верно - зелёным, первая ошибка и дальше - красным. */
export function showTyped(el, text, typed) {
  let right = 0;
  while (right < typed.length && typed[right] === text[right]) right++;
  el.replaceChildren(
    h("span", { class: "ok" }, text.slice(0, right)),
    h("span", { class: "bad" }, text.slice(right, Math.max(right, typed.length))),
    text.slice(Math.max(right, typed.length)));
  return right;
}

/** Рисует змеек и еду на canvas. */
export function drawSnakes(canvas, w, h, snakes, food) {
  const g = canvas.getContext("2d"), size = canvas.width / w;
  g.clearRect(0, 0, canvas.width, canvas.height);
  g.fillStyle = css("--food");
  g.beginPath();
  g.arc((food % w + .5) * size, (Math.floor(food / w) + .5) * size, size * .4, 0, 7);
  g.fill();
  snakes.forEach((snake, p) => {
    g.fillStyle = css(`--p${p}`);
    snake.forEach((c, i) => {
      g.globalAlpha = i === 0 ? 1 : .72;
      g.beginPath();
      g.roundRect(c % w * size + 1, Math.floor(c / w) * size + 1, size - 2, size - 2, size * .28);
      g.fill();
    });
    g.globalAlpha = 1;
  });
}
