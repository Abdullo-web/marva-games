// Главная страница, переходы между экранами и связь с сервером.
import { h } from "./util.js";
import { VIEWS } from "./online.js";
import { SOLO } from "./solo.js";

// score - что написать рядом с рекордом
const GAMES = [
  { id: "xo", icon: "❌", name: "Крестики-нолики", about: "Собери три в ряд", bot: true, friend: true },
  { id: "rps", icon: "✌️", name: "Камень, ножницы, бумага", about: "До трёх побед", bot: true, friend: true },
  { id: "snake", icon: "🐍", name: "Змейка", about: "Ешь, расти, не врезайся", solo: true, friend: true, score: "очков" },
  { id: "connect4", icon: "🔴", name: "4 в ряд", about: "Бросай фишки в столбцы", bot: true, friend: true },
  { id: "battleship", icon: "🚢", name: "Морской бой", about: "Найди и потопи 10 кораблей", bot: true, friend: true },
  { id: "pong", icon: "🏓", name: "Пинг-понг", about: "До пяти очков", bot: true, friend: true },
  { id: "checkers", icon: "⚫", name: "Шашки", about: "Русские, бить обязательно", bot: true, friend: true },
  { id: "memory", icon: "🃏", name: "Найди пару", about: "Запоминай карточки", solo: true, friend: true, score: "ходов" },
  { id: "hangman", icon: "🔤", name: "Виселица", about: "Угадай слово по буквам", solo: true, friend: true },
  { id: "typing", icon: "⌨️", name: "Гонка печати", about: "Кто быстрее наберёт текст", solo: true, friend: true, score: "зн/мин" },
  { id: "2048", icon: "🔢", name: "2048", about: "Складывай одинаковые числа", solo: true, score: "очков" },
  { id: "tetris", icon: "🧱", name: "Тетрис", about: "Собирай полные линии", solo: true, score: "очков" },
  { id: "mines", icon: "💣", name: "Сапёр", about: "Открой всё, кроме мин", solo: true, score: "с" }
];

const app = document.getElementById("app");
const nickInput = document.getElementById("nick");
let closeScreen = () => {};

// Браузер может запретить хранилище, тогда просто ничего не запоминаем.
function load(store, key) { try { return window[store].getItem(key); } catch { return null; } }
function save(store, key, value) { try { window[store].setItem(key, value); } catch { } }

nickInput.value = load("localStorage", "nick") ?? "";
nickInput.oninput = () => save("localStorage", "nick", nickInput.value);
const nick = () => nickInput.value.trim() || "Игрок";

// По этому ключу сервер узнаёт игрока после обрыва связи или обновления страницы.
const playerId = load("sessionStorage", "id") ??
  [...crypto.getRandomValues(new Uint8Array(16))].map(b => b.toString(16).padStart(2, "0")).join("");
save("sessionStorage", "id", playerId);

function go(url) {
  history.pushState(null, "", url);
  route();
}

function route() {
  closeScreen();
  closeScreen = () => {};
  app.replaceChildren();
  scrollTo(0, 0);
  const q = new URLSearchParams(location.search);
  if (q.has("room")) openOnline({ room: q.get("room") });
  else if (q.has("game")) openOnline({ game: q.get("game"), mode: q.get("mode") ?? "friend" });
  else if (Object.hasOwn(SOLO, q.get("solo"))) openSolo(GAMES.find(g => g.id === q.get("solo")));
  else openHome();
}

const head = title => h("div", { class: "head" }, h("h1", {}, title),
  h("button", { class: "btn", onclick: () => go("/") }, "Все игры"));

function openHome() {
  document.title = "Marva Games";
  const code = h("input", { placeholder: "Код комнаты", maxLength: 6, autocomplete: "off", ariaLabel: "Код комнаты" });
  app.append(
    h("section", { class: "hello" },
      h("h1", {}, "Играй один, с компьютером или с другом"),
      h("form", {
        class: "row",
        onsubmit: e => { e.preventDefault(); if (code.value.trim()) go(`/?room=${encodeURIComponent(code.value.trim().toUpperCase())}`); }
      }, code, h("button", { class: "btn" }, "Войти к другу"))),
    h("section", { class: "games" }, ...GAMES.map(g => {
      const play = (text, url) => h("button", { class: "btn", onclick: () => go(url) }, text);
      return h("article", { class: "game" },
        h("div", {}, h("div", { class: "icon" }, g.icon), h("h2", {}, g.name), h("p", { class: "soft" }, g.about)),
        h("div", { class: "row" },
          g.solo ? play("Один", `/?solo=${g.id}`) : null,
          g.bot ? play("Компьютер", `/?game=${g.id}&mode=bot`) : null,
          g.friend ? play("С другом", `/?game=${g.id}&mode=friend`) : null));
    })));
}

// ---------- Игры для одного ----------

function openSolo(game) {
  document.title = game.name;
  let current = null;
  const status = h("div", { class: "status", role: "status" });
  const board = h("div", { class: "board" });
  const top = h("ol", { class: "top10" });
  const again = h("button", { class: "btn main", onclick: start }, "Начать заново");
  const showTop = list => top.replaceChildren(...(list.length
    ? list.map(s => h("li", {}, s.nick, h("span", {}, `${s.value} ${game.score}`)))
    : [h("p", { class: "soft" }, "Пока пусто. Будь первым!")]));

  app.append(h("div", { class: "screen" }, head(game.name), status, board, again,
    game.score ? h("div", { class: "box" }, h("h3", {}, "Рекорды"), top) : null));

  function start() {
    current?.abort();
    const mine = current = new AbortController();
    board.replaceChildren();
    again.blur(); // иначе пробел в тетрисе нажмёт эту кнопку
    SOLO[game.id](board, {
      signal: mine.signal,
      status: text => { status.textContent = text; },
      finish: async (text, value) => {
        status.textContent = text;
        if (!game.score || value <= 0) return;
        try {
          const answer = await fetch("/api/scores", {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({ game: game.id, nick: nick(), value })
          });
          if (!answer.ok) throw new Error(answer.status);
          showTop(await answer.json());
        } catch {
          if (current === mine) status.textContent = `${text}. Рекорд не сохранился, нет связи`;
        }
      }
    });
  }

  closeScreen = () => current?.abort();
  if (game.score) fetch(`/api/scores/${game.id}`).then(r => r.json()).then(showTop).catch(() => {});
  start();
}

// ---------- Игры на двоих ----------

function openOnline(params) {
  const closed = new AbortController();
  let socket, update, retry;

  const title = h("div", { class: "head" });
  const names = [0, 1].map(p => h("div", { class: `player p${p}` }));
  const score = h("div", { class: "score" });
  const players = h("div", { class: "players", hidden: true }, names[0], score, names[1]);
  const status = h("div", { class: "status", role: "status" }, "Подключаемся");
  const board = h("div", { class: "board" });
  const again = h("button", { class: "btn main", hidden: true, onclick: () => send({ type: "again" }) }, "Играть ещё");

  const link = h("input", { readOnly: true, ariaLabel: "Ссылка для друга", onclick: () => link.select() });
  const copy = h("button", {
    class: "btn main",
    onclick: async () => {
      link.select();
      // Без HTTPS браузер не даёт navigator.clipboard, поэтому есть запасной способ.
      try { await navigator.clipboard.writeText(link.value); }
      catch { document.execCommand("copy"); }
      copy.textContent = "Скопировано";
      setTimeout(() => { copy.textContent = "Скопировать"; }, 1500);
    }
  }, "Скопировать");
  const code = h("b");
  const invite = h("div", { class: "box", hidden: true },
    h("h3", {}, "Отправь ссылку другу"), h("div", { class: "row" }, link, copy),
    h("p", { class: "soft" }, "Или скажи код комнаты: ", code));

  const messages = h("div", { class: "messages", role: "log" });
  const chatInput = h("input", { placeholder: "Сообщение", maxLength: 200, autocomplete: "off", ariaLabel: "Сообщение" });
  const chat = h("div", { class: "box", hidden: true }, h("h3", {}, "Чат"), messages,
    h("form", {
      class: "row",
      onsubmit: e => {
        e.preventDefault();
        if (!chatInput.value.trim()) return;
        send({ type: "chat", text: chatInput.value });
        chatInput.value = "";
      }
    }, chatInput, h("button", { class: "btn" }, "Отправить")));

  title.append(...head("Игра").childNodes);
  app.append(h("div", { class: "screen" }, title, players, status, invite, board, again, chat));

  const send = message => { if (socket?.readyState === WebSocket.OPEN) socket.send(JSON.stringify(message)); };
  const move = data => send({ ...data, type: "move" });

  function connect() {
    const query = new URLSearchParams({ ...params, id: playerId, nick: nick() });
    socket = new WebSocket(`${location.protocol === "https:" ? "wss" : "ws"}://${location.host}/ws?${query}`);
    socket.onmessage = e => { if (!closed.signal.aborted) receive(JSON.parse(e.data)); };
    socket.onclose = e => {
      // 1000 - сервер закрыл связь сам, переподключаться не нужно.
      if (closed.signal.aborted || e.code === 1000) return;
      status.textContent = "Связь пропала, подключаемся снова";
      retry = setTimeout(connect, 1500);
    };
  }

  let errorTimer, lastState;
  function receive(m) {
    if (m.type === "fatal") { status.textContent = m.text; return; }
    if (m.type === "error") {
      status.textContent = m.text;
      clearTimeout(errorTimer);
      errorTimer = setTimeout(() => { status.textContent = statusText(lastState); }, 1500);
      return;
    }
    if (m.type === "chat") {
      messages.append(h("div", {}, h("b", { class: `p${m.from}` }, `${m.nick}: `), m.text));
      messages.scrollTop = messages.scrollHeight;
      return;
    }

    lastState = m;
    clearTimeout(errorTimer);
    if (!update) {
      const game = GAMES.find(g => g.id === m.game);
      document.title = game.name;
      title.querySelector("h1").textContent = game.name;
      params = { room: m.code };
      history.replaceState(null, "", `/?room=${m.code}`);
      link.value = location.href;
      code.textContent = m.code;
      update = VIEWS[m.game](board, move, closed.signal);
    }
    players.hidden = board.hidden = !m.started;
    invite.hidden = m.started;
    chat.hidden = !m.started || m.bot;
    again.hidden = m.winner === null;
    score.textContent = `${m.score[0]} : ${m.score[1]}`;
    const live = m.game === "snake" || m.game === "pong" || m.game === "typing";
    names.forEach((n, p) => {
      n.textContent = (m.names[p] ?? "") + (p === m.you ? " (ты)" : "");
      n.classList.toggle("turn", m.started && m.winner === null && !live && m.game !== "rps" && m.turn === p);
      n.classList.toggle("off", !m.online[p]);
    });
    const text = statusText(m);
    if (status.textContent !== text) status.textContent = text;
    if (m.started) update(m);
  }

  function statusText(m) {
    if (!m.started) return "Ждём друга";
    if (m.winner === 2) return "Ничья";
    if (m.winner !== null) return m.winner === m.you ? "Победа!" : "В этот раз победил соперник";
    if (!m.online[1 - m.you]) return "Соперник отключился, ждём его";
    if (m.game === "snake" || m.game === "pong") return `Ты ${m.you === 0 ? "красный" : "синий"}`;
    if (m.game === "typing") return "Печатай!";
    if (m.game === "hangman" && m.view.phase === "word") return m.myMove ? "Загадай слово" : "Соперник загадывает слово";
    return m.myMove ? "Твой ход" : "Ход соперника";
  }

  closeScreen = () => {
    closed.abort();
    clearTimeout(retry);
    clearTimeout(errorTimer);
    socket?.close();
  };
  connect();
}

document.querySelector(".logo").onclick = e => { e.preventDefault(); go("/"); };
addEventListener("popstate", route);
route();
