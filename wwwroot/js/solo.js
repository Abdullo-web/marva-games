// Игры для одного. Они целиком работают в браузере.
// root - куда рисовать, ui.status(текст) - строка сверху,
// ui.finish(текст, рекорд) - конец игры, ui.signal - игру закрыли.
import { h, cells, css, CARD_ICONS, shuffle, directions, onKey, letterKeys, gallows, showTyped, drawSnakes } from "./util.js";

function every(ms, signal, action) {
  const timer = setInterval(action, ms);
  signal.addEventListener("abort", () => clearInterval(timer));
  return () => clearInterval(timer);
}

const WORDS = ["компьютер", "черепаха", "молоко", "самолет", "библиотека", "клавиатура", "апельсин", "велосипед",
  "гитара", "космонавт", "праздник", "снеговик", "футболист", "холодильник", "крокодил", "подушка", "телефон",
  "картошка", "динозавр", "парашют", "чемодан", "радуга", "учебник", "водопад", "магазин"];

const TEXTS = [
  "Утром город просыпается медленно, и только дворники знают, каким тихим он бывает.",
  "Хорошая программа похожа на хороший рассказ: в ней нет ничего лишнего.",
  "Мы долго шли вдоль реки, пока не увидели старый деревянный мост.",
  "Кот сидел на окне и внимательно следил за каждым голубем во дворе.",
  "Зимой темнеет рано, поэтому фонари на нашей улице включают уже в пять часов."
];

export const SOLO = {
  snake(root, ui) {
    const W = 20, H = 20, moves = [-W, 1, W, -1];
    const canvas = h("canvas", { width: 480, height: 480 });
    let snake = [210, 209, 208], dir = 1, queue = [], food = 215, score = 0;

    root.append(canvas, directions(ui.signal, canvas, d => {
      // Очередь из двух поворотов, чтобы быстрые нажатия не терялись.
      const last = queue.at(-1) ?? dir;
      if (d !== last && (d + 2) % 4 !== last && queue.length < 2) queue.push(d);
    }));
    ui.status("Очки: 0");
    drawSnakes(canvas, W, H, [snake], food);

    const stop = every(125, ui.signal, () => {
      dir = queue.shift() ?? dir;
      const head = snake[0], next = head + moves[dir];
      const wall = next < 0 || next >= W * H || (dir === 1 && next % W === 0) || (dir === 3 && head % W === 0);
      const eats = next === food;
      if (wall || (eats ? snake : snake.slice(0, -1)).includes(next)) {
        stop();
        ui.finish(`Врезался. Очки: ${score}`, score);
        return;
      }
      snake.unshift(next);
      if (eats) {
        score++;
        ui.status(`Очки: ${score}`);
        const free = Array.from({ length: W * H }, (_, i) => i).filter(c => !snake.includes(c));
        food = free[Math.floor(Math.random() * free.length)];
      } else snake.pop();
      drawSnakes(canvas, W, H, [snake], food);
    });
  },

  2048(root, ui) {
    const view = Array.from({ length: 16 }, () => h("div", { class: "cell" }));
    const grid = h("div", { class: "grid g2048" }, ...view);
    let board = Array(16).fill(0), score = 0, over = false;

    const add = () => {
      const free = board.flatMap((v, i) => v ? [] : [i]);
      board[free[Math.floor(Math.random() * free.length)]] = Math.random() < .9 ? 2 : 4;
    };
    // Клетки каждой линии в порядке от той стены, к которой двигаем.
    const lines = dir => [0, 1, 2, 3].map(a => [0, 1, 2, 3].map(b =>
      [b * 4 + a, a * 4 + 3 - b, (3 - b) * 4 + a, a * 4 + b][dir]));

    function slide(from, dir) {
      const next = Array(16).fill(0);
      let points = 0;
      for (const line of lines(dir)) {
        const values = line.map(c => from[c]).filter(Boolean), merged = [];
        while (values.length) {
          let v = values.shift();
          if (v === values[0]) { v += values.shift(); points += v; }
          merged.push(v);
        }
        merged.forEach((v, i) => { next[line[i]] = v; });
      }
      return { next, points, moved: next.some((v, i) => v !== from[i]) };
    }
    function paint() {
      ui.status(`Очки: ${score}`);
      view.forEach((c, i) => {
        const v = board[i], power = v ? Math.log2(v) : 0;
        c.textContent = v || "";
        c.style.background = v ? `hsl(${50 - power * 5} 80% ${72 - power * 3}%)` : "";
        c.style.color = v ? (power > 6 ? "#fff" : "#1d2a21") : "";
      });
    }
    add(); add(); paint();
    root.append(grid, directions(ui.signal, grid, dir => {
      if (over) return;
      const { next, points, moved } = slide(board, dir);
      if (!moved) return;
      board = next;
      score += points;
      add();
      paint();
      if ([0, 1, 2, 3].every(d => !slide(board, d).moved)) {
        over = true;
        ui.finish(`Ходов больше нет. Очки: ${score}`, score);
      }
    }));
  },

  tetris(root, ui) {
    const W = 10, H = 20, S = 26;
    const canvas = h("canvas", { width: W * S, height: H * S });
    const SHAPES = [
      [[1, 1, 1, 1]], [[1, 1], [1, 1]], [[0, 1, 0], [1, 1, 1]], [[1, 0, 0], [1, 1, 1]],
      [[0, 0, 1], [1, 1, 1]], [[0, 1, 1], [1, 1, 0]], [[1, 1, 0], [0, 1, 1]]
    ];
    const COLORS = ["#2a9db0", "#d9a514", "#9254c8", "#2563c9", "#dd7a1e", "#2f9a58", "#d9412f"];
    const field = Array.from({ length: H }, () => Array(W).fill(null));
    let piece, x, y, color, score = 0, rows = 0, over = false, timer;

    const fits = (shape, px, py) => shape.every((row, r) => row.every((v, c) =>
      !v || (px + c >= 0 && px + c < W && py + r < H && !field[py + r][px + c])));

    function spawn() {
      color = Math.floor(Math.random() * SHAPES.length);
      piece = SHAPES[color];
      x = Math.floor((W - piece[0].length) / 2);
      y = 0;
      if (!fits(piece, x, y)) {
        over = true;
        clearTimeout(timer);
        ui.finish(`Стакан полон. Очки: ${score}`, score);
      }
    }
    function draw() {
      const g = canvas.getContext("2d");
      g.clearRect(0, 0, canvas.width, canvas.height);
      const block = (c, r, fill, alpha = 1) => {
        g.globalAlpha = alpha;
        g.fillStyle = fill;
        g.fillRect(c * S + 1, r * S + 1, S - 2, S - 2);
        g.globalAlpha = 1;
      };
      field.forEach((row, r) => row.forEach((v, c) => { if (v) block(c, r, v); }));
      let ghost = y;
      while (fits(piece, x, ghost + 1)) ghost++;
      piece.forEach((row, r) => row.forEach((v, c) => {
        if (!v) return;
        block(x + c, ghost + r, COLORS[color], .25);
        block(x + c, y + r, COLORS[color]);
      }));
    }
    function land() {
      piece.forEach((row, r) => row.forEach((v, c) => { if (v) field[y + r][x + c] = COLORS[color]; }));
      const left = field.filter(row => row.some(v => !v)), full = H - left.length;
      field.splice(0, H, ...Array.from({ length: full }, () => Array(W).fill(null)), ...left);
      rows += full;
      score += [0, 100, 300, 500, 800][full];
      ui.status(`Очки: ${score}`);
      spawn();
    }
    function act(name) {
      if (over) return;
      if (name === "left" && fits(piece, x - 1, y)) x--;
      if (name === "right" && fits(piece, x + 1, y)) x++;
      if (name === "down") { if (fits(piece, x, y + 1)) y++; else land(); }
      if (name === "drop") { while (fits(piece, x, y + 1)) y++; land(); }
      if (name === "turn") {
        const turned = piece[0].map((_, c) => piece.map(row => row[c]).reverse());
        const shift = [0, -1, 1, -2, 2].find(d => fits(turned, x + d, y));
        if (shift !== undefined) { piece = turned; x += shift; }
      }
      draw();
    }
    function tick() {
      act("down");
      // Каждые 10 линий становится быстрее.
      if (!over) timer = setTimeout(tick, Math.max(90, 600 - Math.floor(rows / 10) * 60));
    }

    const KEYS = { ArrowLeft: "left", KeyA: "left", ArrowRight: "right", KeyD: "right", ArrowDown: "down", KeyS: "down", ArrowUp: "turn", KeyW: "turn", Space: "drop" };
    onKey(ui.signal, e => e.code in KEYS ? act(KEYS[e.code]) : false);
    ui.signal.addEventListener("abort", () => clearTimeout(timer));
    const key = (cls, text, name, label) => h("button", { class: cls, ariaLabel: label, onclick: () => act(name) }, text);
    root.append(canvas, h("div", { class: "pad" },
      key("left", "←", "left", "Влево"), key("", "⟳", "turn", "Повернуть"), key("", "→", "right", "Вправо"),
      key("up", "⤓", "drop", "Сбросить")));
    ui.status("Очки: 0");
    spawn();
    draw();
    timer = setTimeout(tick, 600);
  },

  mines(root, ui) {
    const N = 9, MINES = 10, COLORS = ["", "--p1", "--good", "--p0", "--text", "--food", "--p1", "--text", "--soft"];
    const open = new Set(), flags = new Set();
    let mines = null, over = false, flagMode = false, started = 0, stop = () => {};

    const around = c => [-1, 0, 1].flatMap(dy => [-1, 0, 1].map(dx => [c % N + dx, Math.floor(c / N) + dy]))
      .filter(([x, y]) => x >= 0 && x < N && y >= 0 && y < N).map(([x, y]) => y * N + x).filter(i => i !== c);
    const count = c => around(c).filter(i => mines.has(i)).length;
    const seconds = () => Math.max(1, Math.round((performance.now() - started) / 1000));

    const board = cells(N * N, "cell", c => flagMode ? flag(c) : dig(c));
    board.forEach((b, c) => { b.oncontextmenu = e => { e.preventDefault(); flag(c); }; });
    const mode = h("button", { class: "btn", onclick: () => { flagMode = !flagMode; mode.classList.toggle("on", flagMode); } }, "🚩 Ставить флажки");
    root.append(h("div", { class: "grid mines" }, ...board), mode);

    function flag(c) {
      if (over || open.has(c)) return;
      if (!flags.delete(c)) flags.add(c);
      paint();
    }
    function dig(c) {
      if (over || flags.has(c) || open.has(c)) return;
      if (!mines) {
        // Мины появляются после первого хода, поэтому он всегда безопасный.
        const safe = new Set([c, ...around(c)]);
        mines = new Set(shuffle([...Array(N * N).keys()].filter(i => !safe.has(i))).slice(0, MINES));
        started = performance.now();
        stop = every(1000, ui.signal, paint);
      }
      if (mines.has(c)) {
        over = true;
        stop();
        paint();
        ui.finish("Мина! Попробуй ещё раз", 0);
        return;
      }
      const queue = [c];
      while (queue.length) {
        const next = queue.pop();
        if (open.has(next)) continue;
        open.add(next);
        flags.delete(next);
        if (count(next) === 0) queue.push(...around(next));
      }
      if (open.size === N * N - MINES) {
        over = true;
        stop();
        paint();
        ui.finish(`Поле чистое за ${seconds()} с`, seconds());
        return;
      }
      paint();
    }
    function paint() {
      ui.status(`Мин: ${MINES - flags.size}, время: ${mines ? seconds() : 0} с`);
      board.forEach((b, c) => {
        const number = open.has(c) ? count(c) : 0;
        b.classList.toggle("open", open.has(c));
        b.textContent = over && mines.has(c) ? "💣" : flags.has(c) ? "🚩" : number || "";
        b.style.color = number ? css(COLORS[number]) : "";
      });
    }
    paint();
  },

  memory(root, ui) {
    const cards = shuffle([...Array(16).keys()].map(i => i >> 1));
    const found = new Set();
    let opened = [], moves = 0;
    const board = cells(16, "cell", c => {
      if (opened.length === 2) opened = [];
      if (found.has(c) || opened.includes(c)) return;
      opened.push(c);
      if (opened.length === 2) {
        moves++;
        if (cards[opened[0]] === cards[opened[1]]) { opened.forEach(i => found.add(i)); opened = []; }
      }
      paint();
      if (found.size === 16) ui.finish(`Все пары найдены. Ходов: ${moves}`, moves);
    });
    function paint() {
      ui.status(`Ходов: ${moves}`);
      board.forEach((b, i) => {
        const shown = found.has(i) || opened.includes(i);
        b.textContent = shown ? CARD_ICONS[cards[i]] : "";
        b.className = `cell ${shown ? "" : "closed"} ${found.has(i) ? "own0" : ""}`;
      });
    }
    root.append(h("div", { class: "grid cards" }, ...board));
    paint();
  },

  hangman(root, ui) {
    const word = WORDS[Math.floor(Math.random() * WORDS.length)];
    const used = [];
    let over = false;
    const picture = gallows(), view = h("div", { class: "word" });
    const keys = letterKeys(ui.signal, letter => {
      if (over || used.includes(letter)) return;
      used.push(letter);
      paint();
    });
    function paint() {
      const mistakes = used.filter(l => !word.includes(l)).length;
      const won = [...word].every(l => used.includes(l));
      over = won || mistakes >= 7;
      ui.status(`Ошибок: ${mistakes} из 7`);
      picture.update(mistakes);
      view.replaceChildren(...[...word].map(l => h("span", {}, over || used.includes(l) ? l : "\u00a0")));
      keys.update(used, !over);
      if (over) ui.finish(won ? "Угадал!" : `Не вышло. Слово: ${word}`, 0);
    }
    root.append(picture.el, view, keys.el);
    paint();
  },

  typing(root, ui) {
    const text = TEXTS[Math.floor(Math.random() * TEXTS.length)];
    const view = h("p", { class: "text" });
    const input = h("input", { class: "type", placeholder: "Печатай здесь", autocomplete: "off", autocapitalize: "off", spellcheck: false });
    let started = 0;
    input.oninput = () => {
      started ||= performance.now();
      if (showTyped(view, text, input.value) < text.length) return;
      input.disabled = true;
      const speed = Math.round(text.length / ((performance.now() - started) / 60000));
      ui.finish(`Скорость: ${speed} знаков в минуту`, speed);
    };
    root.append(view, input);
    showTyped(view, text, "");
    ui.status("Время пойдёт с первой буквы");
    input.focus();
  }
};
