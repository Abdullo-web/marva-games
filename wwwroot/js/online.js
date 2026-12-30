// Как выглядят игры на двоих. Правила и проверка ходов - на сервере, в C#.
// Каждая функция один раз строит поле и возвращает update(state).
import { h, cells, css, CARD_ICONS, directions, onKey, letterKeys, gallows, showTyped, drawSnakes } from "./util.js";

const MARKS = ["✕", "○"];
const HANDS = ["✊", "✌️", "✋"];
const HAND_NAMES = ["Камень", "Ножницы", "Бумага"];

export const VIEWS = {
  xo(root, send) {
    const board = cells(9, "cell", cell => send({ cell }));
    root.append(h("div", { class: "grid xo" }, ...board));
    return s => board.forEach((b, i) => {
      const p = s.view.board[i];
      b.textContent = MARKS[p] ?? "";
      b.className = `cell p${p} ${s.view.line?.includes(i) ? "win" : ""}`;
      b.disabled = p !== -1 || !s.myMove;
    });
  },

  rps(root, send) {
    const points = h("div", { class: "points" });
    const duel = h("div", { class: "duel" });
    const note = h("p", { class: "soft" });
    const picks = HANDS.map((hand, pick) =>
      h("button", { class: "pick", ariaLabel: HAND_NAMES[pick], title: HAND_NAMES[pick], onclick: () => send({ pick }) }, hand));
    root.append(points, duel, note, h("div", { class: "picks" }, ...picks));
    return s => {
      const { last, mine, ready } = s.view, me = s.you;
      points.textContent = `${s.view.points[0]} : ${s.view.points[1]}`;
      duel.textContent = last ? `${HANDS[last[0]]} ${HANDS[last[1]]}` : "";
      note.textContent = mine !== -1 ? "Ждём соперника" : ready && !s.bot ? "Соперник уже выбрал"
        : !last ? "Играем до 3 побед"
        : last[0] === last[1] ? "Одинаково, ещё раз"
        : (last[me] + 1) % 3 === last[1 - me] ? "Раунд твой" : "Раунд соперника";
      picks.forEach((b, i) => { b.disabled = !s.myMove; b.classList.toggle("on", mine === i); });
    };
  },

  connect4(root, send) {
    const board = cells(42, "cell", i => send({ col: i % 7 }));
    root.append(h("div", { class: "grid c4" }, ...board));
    return s => board.forEach((b, i) => {
      const p = s.view.board[i];
      b.className = `cell ${p === -1 ? "" : "disc" + p} ${s.view.line?.includes(i) || (!s.view.line && s.view.last === i) ? "win" : ""}`;
      b.disabled = !s.myMove || s.view.board[i % 7] !== -1;
    });
  },

  battleship(root, send) {
    const enemy = cells(100, "cell", cell => send({ cell }));
    const mine = Array.from({ length: 100 }, () => h("div", { class: "cell" }));
    root.append(h("div", { class: "seas" },
      h("div", {}, h("h3", {}, "Поле соперника"), h("div", { class: "grid sea" }, ...enemy)),
      h("div", {}, h("h3", {}, "Твои корабли"), h("div", { class: "grid sea" }, ...mine))));
    const paint = (list, field) => list.forEach((c, i) => {
      c.className = `cell s${field[i]}`;
      c.textContent = ["", "", "•", "✕", "✕"][field[i]];
    });
    return s => {
      paint(enemy, s.view.enemy);
      paint(mine, s.view.mine);
      enemy.forEach((b, i) => { b.disabled = !s.myMove || s.view.enemy[i] !== 0; });
    };
  },

  checkers(root, send) {
    let state = null, picked = -1;
    // Второй игрок видит доску перевёрнутой, чтобы его шашки были снизу.
    const real = i => state.you === 1 ? 63 - i : i;
    const board = cells(64, "cell", i => {
      const cell = real(i);
      if (state.view.moves.some(m => m[0] === picked && m[1] === cell)) {
        send({ from: picked, to: cell });
        picked = -1;
      } else picked = state.view.moves.some(m => m[0] === cell) ? cell : -1;
      paint();
    });
    root.append(h("div", { class: "grid draughts" }, ...board));

    function paint() {
      const { board: pieces, moves, last } = state.view;
      board.forEach((b, i) => {
        const cell = real(i), piece = pieces[cell];
        const dark = (cell % 8 + Math.floor(cell / 8)) % 2 === 1;
        const can = moves.some(m => picked === -1 ? m[0] === cell : m[0] === picked && m[1] === cell);
        b.className = `cell ${dark ? "dark" : ""} ${last?.includes(cell) ? "last" : ""} ${can ? "can" : ""} ${picked === cell ? "picked" : ""}`;
        b.disabled = !state.myMove || !dark;
        b.replaceChildren(...(piece ? [h("span", { class: `piece disc${(piece - 1) % 2}` }, piece > 2 ? "♛" : "")] : []));
      });
    }
    return s => {
      state = s;
      if (!s.view.moves.some(m => m[0] === picked)) picked = -1;
      // Если бить может только одна шашка, выбираем её сразу.
      const from = new Set(s.view.moves.map(m => m[0]));
      if (picked === -1 && from.size === 1) picked = [...from][0];
      paint();
    };
  },

  memory(root, send) {
    const points = h("div", { class: "points" });
    const board = cells(16, "cell", cell => send({ cell }));
    root.append(points, h("div", { class: "grid cards" }, ...board));
    return s => {
      points.textContent = `${s.view.points[0]} : ${s.view.points[1]}`;
      board.forEach((b, i) => {
        const card = s.view.cards[i], owner = s.view.owner[i];
        b.textContent = CARD_ICONS[card] ?? "";
        b.className = `cell ${card === -1 ? "closed" : ""} ${owner === -1 ? "" : "own" + owner}`;
        b.disabled = !s.myMove || owner !== -1;
      });
    };
  },

  hangman(root, send, signal) {
    const input = h("input", { maxLength: 15, placeholder: "Слово по-русски", autocomplete: "off" });
    const form = h("form", { class: "row", onsubmit: e => { e.preventDefault(); send({ word: input.value }); } },
      input, h("button", { class: "btn main" }, "Загадать"));
    const picture = gallows(), word = h("div", { class: "word" });
    let myTurn = false;
    const keys = letterKeys(signal, letter => { if (myTurn) send({ letter }); });
    root.append(form, picture.el, word, keys.el);
    return s => {
      const v = s.view;
      myTurn = s.myMove && v.phase === "guess";
      form.hidden = v.phase !== "word" || !s.myMove;
      if (v.phase === "guess") input.value = "";
      picture.el.toggleAttribute("hidden", v.phase === "word");
      picture.update(v.mistakes);
      word.replaceChildren(...v.word.map(l => h("span", {}, l === "_" ? "\u00a0" : l)));
      keys.el.hidden = v.phase === "word" || v.setter === s.you;
      keys.update(v.letters, myTurn);
    };
  },

  typing(root, send) {
    const text = h("p", { class: "text" });
    const input = h("input", { class: "type", placeholder: "Печатай здесь", autocomplete: "off", autocapitalize: "off", spellcheck: false });
    const bars = [0, 1].map(p => h("div", { class: "disc" + p }));
    let current = "";
    input.oninput = () => { showTyped(text, current, input.value); send({ typed: input.value }); };
    root.append(text, input, ...bars.map(b => h("div", { class: "track" }, b)));
    return s => {
      if (current !== s.view.text) { current = s.view.text; input.value = ""; }
      showTyped(text, current, input.value);
      const wasDisabled = input.disabled;
      input.disabled = !s.myMove;
      if (wasDisabled && s.myMove) input.focus();
      bars.forEach((b, p) => { b.style.width = `${s.view.progress[p] / current.length * 100}%`; });
    };
  },

  snake(root, send, signal) {
    const canvas = h("canvas", { width: 720, height: 540 });
    const wait = h("div", { class: "points" });
    root.append(wait, canvas, directions(signal, canvas, dir => send({ dir })));
    return s => {
      wait.textContent = s.view.wait > 0 ? `Старт через ${s.view.wait}` : "Ешь и не врезайся";
      drawSnakes(canvas, s.view.w, s.view.h, s.view.snakes, s.view.food);
    };
  },

  pong(root, send, signal) {
    const k = 8; // точек на единицу поля
    const canvas = h("canvas", { width: 100 * k, height: 60 * k });
    const points = h("div", { class: "points" });
    root.append(points, canvas, h("p", { class: "soft" }, "Води мышью или пальцем по полю, либо жми ↑ и ↓"));

    let sent = 0;
    canvas.addEventListener("pointermove", e => {
      if (performance.now() - sent < 30) return;
      sent = performance.now();
      const box = canvas.getBoundingClientRect();
      send({ y: (e.clientY - box.top) / box.height * 60 });
    }, { signal });
    const dirs = { ArrowUp: -1, KeyW: -1, ArrowDown: 1, KeyS: 1 };
    let held = null;
    onKey(signal, e => {
      if (!(e.code in dirs)) return false;
      if (held !== e.code) { held = e.code; send({ dir: dirs[e.code] }); }
    });
    onKey(signal, e => {
      if (held !== e.code) return false;
      held = null;
      send({ dir: 0 });
    }, "keyup");

    return s => {
      const g = canvas.getContext("2d"), { y, ball } = s.view;
      points.textContent = `${s.view.points[0]} : ${s.view.points[1]}`;
      g.clearRect(0, 0, canvas.width, canvas.height);
      g.fillStyle = css("--line");
      for (let i = 1; i < 60; i += 4) g.fillRect(49.7 * k, i * k, .6 * k, 2 * k);
      [1, 97].forEach((x, p) => {
        g.fillStyle = css(`--p${p}`);
        g.fillRect(x * k, (y[p] - 6) * k, 2 * k, 12 * k);
      });
      g.fillStyle = css("--text");
      g.beginPath();
      g.arc(ball[0] * k, ball[1] * k, 1.2 * k, 0, 7);
      g.fill();
    };
  }
};
