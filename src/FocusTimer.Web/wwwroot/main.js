// FocusTimer web. La lógica es FocusTimer.Core (C#) compilado a WebAssembly; aquí solo se dibuja
// el estado que devuelve C# y se conecta con el navegador (almacenamiento, avisos, sonido, pestaña).
// Nada sale del navegador: no hay fetch a ningún servidor (y la CSP de index.html lo impide).

import { dotnet } from "./_framework/dotnet.js";

const $ = id => document.getElementById(id);
const PREFIX = "focustimer/";
const SOUND_KEY = PREFIX + "sound";

let api = null;          // exports de C# (WebApp)
let state = null;        // último estado
let stats = null;        // últimas estadísticas (llegan solo cuando cambian)
let page = 0;
let attention = false;   // aviso pendiente mientras la pestaña estaba oculta
let ticker = null;
let tickInterval = 0;
// Errores y avisos de la última acción del usuario: se quedan hasta la siguiente (los ticks no los borran).
const notes = { timer: "", cat: "", data: "" };

// ------------------------------------------------------------------ almacenamiento (lo llama C#)

const storage = {
  get: key => { try { return localStorage.getItem(key); } catch { return null; } },
  set: (key, value) => { try { localStorage.setItem(key, value); return true; } catch { return false; } },
  remove: key => { try { localStorage.removeItem(key); } catch { /* nada que hacer */ } },
};

// ------------------------------------------------------------------ arranque

function splash(text, retry = false) {
  $("splash-text").textContent = text;
  $("splash-retry").classList.toggle("hidden", !retry);
  for (const s of document.querySelectorAll("section.page[data-page]")) s.classList.add("hidden");
  $("splash").classList.remove("hidden");
}

async function boot() {
  const { setModuleImports, getAssemblyExports, getConfig, runMain } = await dotnet.create();
  setModuleImports("main.js", { storage });
  const exports = await getAssemblyExports(getConfig().mainAssemblyName);
  await runMain();
  api = exports.FocusTimer.Web.WebApp;
  $("splash").classList.add("hidden");
  wire();
  apply(api.Init());
  showPage(0);
  startTicker();
  if (navigator.storage?.persist) navigator.storage.persist().catch(() => {});
  if ("serviceWorker" in navigator && (location.protocol === "https:" || location.hostname === "localhost"))
    navigator.serviceWorker.register("sw.js").catch(() => {});
}

// Una sola pestaña a la vez (como la app de escritorio): dos pestañas escribirían los mismos datos.
async function start() {
  try {
    if (navigator.locks) {
      await navigator.locks.request("focustimer-app", { ifAvailable: true }, async lock => {
        if (!lock) { splash("FocusTimer is already open in another tab. Close it, then:", true); return; }
        await boot();
        await new Promise(() => {}); // se mantiene el candado mientras la pestaña esté abierta
      });
    } else {
      await boot();
    }
  } catch (e) {
    console.error(e);
    splash("FocusTimer couldn't start in this browser. Try reloading the page or using an up-to-date browser.");
  }
}
$("splash-retry").addEventListener("click", () => location.reload());

// ------------------------------------------------------------------ ciclo

function call(fn, ...args) {
  if (!api) return;
  const json = api[fn](...args);
  if (fn !== "Tick" && fn !== "State") {
    const err = JSON.parse(json).error ?? "";
    if (/^(Timer|Preset)/.test(fn)) notes.timer = err;
    else if (fn.startsWith("Category")) notes.cat = err;
  }
  apply(json);
}

function apply(json) {
  state = JSON.parse(json);
  if (state.stats) stats = state.stats;
  render();
  for (const n of state.notices) alertUser(n.title, n.body);
  setTickInterval(state.fast ? 500 : 30000);
}

// Un worker marca el ritmo: los temporizadores de una pestaña en segundo plano se frenan mucho más.
function startTicker() {
  ticker = new Worker("ticker.js");
  ticker.onmessage = () => call("Tick");
  document.addEventListener("visibilitychange", () => {
    if (document.hidden) return;
    attention = false;
    call("Tick");
  });
}

function setTickInterval(ms) {
  if (!ticker || ms === tickInterval) return;
  tickInterval = ms;
  ticker.postMessage(ms);
}

// ------------------------------------------------------------------ dibujar

function render() {
  const s = state, p = s.pomodoro;
  document.title = (attention ? "● " : "") + s.title;
  $("title").textContent = s.title;
  favicon(s.progress, s.fraction);

  // Pomodoro
  setText($("phase"), p.phaseText);
  $("phase").className = "phase" + (p.paused ? "" : p.phase === "focus" ? " focus" : p.phase === "idle" ? "" : " break");
  setText($("clock"), p.clock);
  $("clock").classList.toggle("paused", p.paused);
  const focusing = p.phase === "focus";
  if (chosenCat && !s.categories.some(c => c.id === chosenCat)) chosenCat = null;
  renderChips(s.categories, focusing ? p.categoryId : chosenCat ?? p.categoryId, focusing);
  setText($("new-cat-error"), newCatOpen() ? notes.cat : "");
  if (document.activeElement !== $("task")) $("task").value = p.task;
  $("task").disabled = p.phase === "focus";
  renderList($("recent-tasks"), s.recentTasks, t => { const o = document.createElement("option"); o.value = t; return o; });
  $("start").disabled = !p.canStart;
  $("pause").disabled = !p.canPause;
  setText($("pause"), p.paused ? "Resume" : "Pause");
  $("stop").disabled = !p.canStop;
  $("skip").disabled = !p.canSkip;
  setText($("status"), s.status);
  $("notify-hint").classList.toggle("hidden", !("Notification" in window) || Notification.permission !== "denied");

  // Timers
  renderPresets(s.presets);
  $("timers-empty").classList.toggle("hidden", s.timers.length > 0);
  renderTimers(s.timers);
  setText($("timer-error"), notes.timer);

  // Panel y metas
  if (stats) { renderGoals(stats); if (page === 2) renderDashboard(stats); }

  // Ajustes
  renderSettings(s);

  renderPip(s);
}

const textCache = new WeakMap();
function setText(el, text) {
  if (textCache.get(el) === text) return;
  textCache.set(el, text);
  el.textContent = text;
}

/** Rehace los hijos de un contenedor solo si cambiaron los datos. */
const listCache = new WeakMap();
function renderList(container, items, make) {
  const key = JSON.stringify(items);
  if (listCache.get(container) === key) return false;
  listCache.set(container, key);
  container.replaceChildren(...items.map(make));
  return true;
}

function el(tag, cls, text) {
  const e = document.createElement(tag);
  if (cls) e.className = cls;
  if (text !== undefined) e.textContent = text;
  return e;
}

const colorClass = i => i >= 0 ? "c" + (i % 8) : "cX";

// Categoría elegida en los chips (antes de empezar); null = la del último pomodoro.
let chosenCat = null;

function renderChips(categories, selected, disabled) {
  const items = categories.map(c => ({ ...c, selected: c.id === selected, disabled }));
  renderList($("chips"), [...items, { add: true, disabled }], c => {
    if (c.add) {
      const add = el("button", "chip add", "+ New");
      add.title = "Create a category";
      add.disabled = c.disabled;
      return add;
    }
    const b = el("button", "chip" + (c.selected ? " selected" : ""), c.name);
    b.setAttribute("role", "radio");
    b.setAttribute("aria-checked", c.selected);
    b.disabled = c.disabled;
    b.dataset.id = c.id;
    return b;
  });
}

function barRow(label, value, fraction, color, done, plain = false) {
  const row = el("div", "bar-row " + (color === undefined ? "" : colorClass(color)) + (done ? " done" : "") + (plain ? " plain" : ""));
  const labels = el("div", "labels");
  labels.append(el("span", "", label), el("span", "", (done ? "✓ " : "") + value));
  row.append(labels);
  if (fraction >= 0) {
    const track = el("div", "track"), fill = el("div", "fill");
    fill.style.width = Math.min(100, fraction * 100) + "%";
    track.append(fill);
    row.append(track);
  }
  return row;
}

function renderGoals(st) {
  renderList($("goals"), st.goals, g => barRow(g.label, g.value, g.fraction, g.color, g.done));
}

function renderPresets(presets) {
  renderList($("presets"), presets, p => {
    const b = el("button", "preset", p.text);
    b.dataset.index = p.index;
    return b;
  });
  $("presets").classList.toggle("hidden", presets.length === 0);
  $("presets-hint").classList.toggle("hidden", presets.length > 0);
}

function renderTimers(timers) {
  const box = $("timers");
  // Estructura (qué timers y en qué estado) aparte de los tiempos, para no rehacer botones cada 500 ms.
  renderList(box, timers.map(t => ({ id: t.id, label: t.label, state: t.state })), t => {
    const row = el("div", "timer " + t.state);
    row.dataset.id = t.id;
    const top = el("div", "top"), text = el("div", "text");
    text.append(el("div", "label", t.label), el("div", "time"));
    top.append(text);
    if (t.state === "finished") top.append(button("↻ Again", "again", "Run this timer again"));
    else top.append(button(t.state === "paused" ? "Resume" : "Pause", "toggle"));
    top.append(button("✕", "remove", "Remove"));
    const track = el("div", "track"), fill = el("div", "fill");
    track.append(fill);
    row.append(top, track);
    return row;
  });
  timers.forEach((t, i) => {
    const row = box.children[i];
    if (!row) return;
    setText(row.querySelector(".time"), t.time + (t.state === "paused" ? "  paused" : ""));
    row.querySelector(".fill").style.width = (t.fraction * 100).toFixed(2) + "%";
  });
}

function button(text, action, title) {
  const b = el("button", "", text);
  b.dataset.action = action;
  if (title) b.title = title;
  return b;
}

function renderDashboard(st) {
  setText($("d-focus"), st.todayFocus);
  setText($("d-done"), `${st.todayDone} / ${st.dailyGoal}`);
  $("d-done").classList.toggle("done", st.todayDone >= st.dailyGoal);
  setText($("d-streak"), String(st.streak));
  renderList($("d-today"), st.todayByCategory.length ? st.todayByCategory : [null],
    b => b ? barRow(b.name, b.value, b.fraction, b.color, false) : el("p", "muted", "No sessions yet today."));
  setText($("d-week"), "This week · " + st.weekTotal);
  renderChart(st);
  renderList($("legend"), st.legend, l => el("span", colorClass(l.color), l.name));
  renderList($("d-goals"), st.weeklyGoals.length ? st.weeklyGoals : [null],
    g => g ? barRow(g.label, g.value, g.fraction, g.color, g.done) : el("p", "muted", "No category goals yet. Add them in Settings."));
}

const SVG = "http://www.w3.org/2000/svg";
function svg(tag, attrs, text) {
  const e = document.createElementNS(SVG, tag);
  for (const [k, v] of Object.entries(attrs)) e.setAttribute(k, v);
  if (text !== undefined) e.textContent = text;
  return e;
}

/** Barras apiladas por categoría, línea de meta diaria y días L–D (igual que el panel de escritorio). */
function renderChart(st) {
  const chart = $("chart");
  const key = JSON.stringify([st.days, st.goalMinutes]);
  if (listCache.get(chart) === key) return;
  listCache.set(chart, key);
  const W = 350, H = 160, labelH = 16, top = labelH, bottom = H - 20, plotH = bottom - top;
  const max = Math.max(Math.max(...st.days.map(d => d.minutes)), st.goalMinutes, 30) * 1.1;
  const slot = W / 7, barW = slot * 0.56;
  const parts = [svg("line", { x1: 0, y1: bottom, x2: W, y2: bottom, class: "axis" })];
  const gy = bottom - st.goalMinutes / max * plotH;
  parts.push(svg("line", { x1: 0, y1: gy, x2: W, y2: gy, class: "goal" }));
  st.days.forEach((d, i) => {
    const x = i * slot + (slot - barW) / 2;
    let b = bottom;
    for (const seg of d.segments) {
      const h = Math.max(1, seg.minutes / max * plotH);
      parts.push(svg("rect", { x, y: b - h, width: barW, height: h, class: colorClass(seg.color) }));
      b -= h;
    }
    if (d.minutes > 0) parts.push(svg("text", { x: x + barW / 2, y: b - 4, "text-anchor": "middle" }, String(d.minutes)));
    parts.push(svg("text", { x: i * slot + slot / 2, y: H - 4, "text-anchor": "middle", class: d.isToday ? "today" : "" }, d.label));
  });
  const atLeft = st.days[0].minutes <= st.days[6].minutes;
  const label = svg("text", { x: atLeft ? 2 : W - 2, y: Math.max(11, gy - 4), "text-anchor": atLeft ? "start" : "end" },
    `goal ${Math.round(st.goalMinutes)} min`);
  parts.push(label);
  chart.replaceChildren(...parts);
}

let selectedCat = null;
function renderSettings(s) {
  const set = (id, v) => { if (document.activeElement !== $(id)) $(id).value = v; };
  set("s-focus", s.settings.focus);
  set("s-short", s.settings.shortBreak);
  set("s-long", s.settings.longBreak);
  set("s-every", s.settings.longBreakEvery);
  set("s-daily", s.settings.dailyGoal);

  if (!s.categories.some(c => c.id === selectedCat)) selectedCat = s.categories[0]?.id ?? null;
  const list = $("cat-list");
  renderList(list, s.categories, c => { const o = el("option", "", c.name); o.value = c.id; return o; });
  list.value = selectedCat;
  const cat = s.categories.find(c => c.id === selectedCat);
  set("cat-weekly", cat ? cat.weeklyGoalMinutes : 0);
  setText($("cat-error"), notes.cat);
  setText($("data-message"), notes.data);

  $("s-sound").checked = soundOn();
  $("s-notify").classList.toggle("hidden", !("Notification" in window) || Notification.permission !== "default");
}

function showPage(index) {
  page = index;
  for (const s of document.querySelectorAll("section.page[data-page]"))
    s.classList.toggle("hidden", Number(s.dataset.page) !== index);
  for (const t of document.querySelectorAll(".tab")) {
    const on = Number(t.dataset.page) === index;
    t.classList.toggle("selected", on);
    t.setAttribute("aria-selected", on);
  }
  hideMenu();
  if (index === 2 && api) call("State", true); // el panel se dibuja con datos frescos
}

// ------------------------------------------------------------------ categoría nueva desde la pestaña Pomodoro

const newCatOpen = () => !$("new-cat").classList.contains("hidden");

function openNewCat() {
  notes.cat = "";
  $("new-cat").classList.remove("hidden");
  $("new-cat-name").focus();
  render();
}

function closeNewCat() {
  notes.cat = "";
  $("new-cat-name").value = "";
  $("new-cat").classList.add("hidden");
  render();
}

function addNewCat() {
  call("CategoryAdd", $("new-cat-name").value);
  if (state.error) { $("new-cat-name").focus(); return; }
  chosenCat = selectedCat = state.categories[state.categories.length - 1].id;
  closeNewCat();
}

// ------------------------------------------------------------------ ventanita flotante (Document Picture-in-Picture)
// Una ventana chica, siempre encima de las demás, con el reloj y los botones. Solo Chrome y Edge de escritorio.

// Minimalista: un anillo de progreso con el tiempo en el centro; los botones solo aparecen al pasar el ratón.
let pip = null; // { win, ring, arc, time, label, main, second }
const pipSupported = () => "documentPictureInPicture" in window;
const RING_R = 45, RING_LEN = 2 * Math.PI * RING_R;
const ICONS = {
  play: "M8 5.5v13l11-6.5z",
  pause: "M7 5h3.5v14H7zM13.5 5H17v14h-3.5z",
  stop: "M6.5 6.5h11v11h-11z",
  skip: "M5 5.5v13l9-6.5zM15.5 5.5H18.5v13h-3z",
};

async function openPip() {
  if (pip) { pip.win.focus(); return; }
  let win;
  try {
    win = await documentPictureInPicture.requestWindow({ width: 220, height: 220 });
  } catch (e) {
    console.warn(e);
    return;
  }
  const d = win.document;
  const NS = "http://www.w3.org/2000/svg";
  const node = (tag, attrs = {}, ns = null) => {
    const e = ns ? d.createElementNS(ns, tag) : d.createElement(tag);
    for (const [k, v] of Object.entries(attrs)) e.setAttribute(k, v);
    return e;
  };
  d.title = "FocusTimer";
  d.head.append(node("link", { rel: "stylesheet", href: new URL("app.css", location.href).href }));
  d.body.className = "pip";

  const ring = node("div", { class: "pip-ring" });
  const svgEl = node("svg", { viewBox: "0 0 100 100", "aria-hidden": "true" }, NS);
  const track = node("circle", { cx: 50, cy: 50, r: RING_R, class: "pip-track" }, NS);
  const arc = node("circle", { cx: 50, cy: 50, r: RING_R, class: "pip-arc", "stroke-dasharray": RING_LEN }, NS);
  svgEl.append(track, arc);
  const time = node("div", { class: "pip-time" }), label = node("div", { class: "pip-label" });
  const controls = node("div", { class: "pip-controls" });
  const iconButton = () => {
    const b = node("button", { class: "pip-btn" });
    const s = node("svg", { viewBox: "0 0 24 24", "aria-hidden": "true" }, NS);
    s.append(node("path", {}, NS));
    b.append(s);
    return b;
  };
  const main = iconButton(), second = iconButton();
  controls.append(main, second);
  ring.append(svgEl, time, label, controls);
  d.body.append(ring);

  main.addEventListener("click", () => main.dataset.act === "start" ? startFocus() : call("TogglePause"));
  second.addEventListener("click", () => call(second.dataset.act === "skip" ? "SkipBreak" : "Stop"));
  d.addEventListener("pointerdown", unlockAudio, { capture: true });
  d.addEventListener("keydown", e => {
    if (e.key === " " && state?.pomodoro.canPause && !e.target.closest?.("button")) { call("TogglePause"); e.preventDefault(); }
  });
  win.addEventListener("pagehide", () => { pip = null; render(); });

  pip = { win, ring, arc, time, label, main, second };
  render();
}

function setButton(b, act, icon, title, show) {
  b.classList.toggle("hidden", !show);
  if (b.dataset.act === act && b.dataset.icon === icon) return;
  b.dataset.act = act;
  b.dataset.icon = icon;
  b.title = title;
  b.setAttribute("aria-label", title);
  b.querySelector("path").setAttribute("d", ICONS[icon]);
}

function renderPip(s) {
  const supported = pipSupported();
  $("pop").classList.toggle("hidden", !supported);
  document.querySelector(".titlebar").classList.toggle("has-pop", supported);
  if (!pip) return;
  const p = s.pomodoro;

  // Qué muestra: el pomodoro; sin pomodoro, el timer que termina antes (el mismo del icono de la pestaña).
  let text = p.clock, word = "ready", kind = "idle";
  if (p.phase !== "idle") {
    word = p.paused ? "paused" : p.phase === "focus" ? "focus" : "break";
    kind = p.paused ? "paused" : p.phase === "focus" ? "focus" : "break";
  } else if (s.progress !== "none") {
    const running = s.timers.filter(t => t.state === "running");
    const t = running.sort((a, b) => Math.abs(a.fraction - s.fraction) - Math.abs(b.fraction - s.fraction))[0];
    if (t) { text = t.time; word = t.label; kind = "countdown"; }
  }
  setText(pip.time, text);
  setText(pip.label, word);
  pip.ring.className = "pip-ring " + kind;
  const fraction = kind === "idle" ? 0 : Math.max(0, Math.min(1, s.fraction));
  pip.arc.setAttribute("stroke-dashoffset", (RING_LEN * (1 - fraction)).toFixed(2));
  pip.arc.style.opacity = fraction > 0 ? "1" : "0"; // con 0, el extremo redondeado dejaría un punto
  pip.win.document.title = text + " · FocusTimer";

  if (p.canStart) setButton(pip.main, "start", "play", "Start focus", true);
  else setButton(pip.main, "pause", p.paused ? "play" : "pause", p.paused ? "Resume" : "Pause", p.canPause);
  if (p.canSkip) setButton(pip.second, "skip", "skip", "Skip break", true);
  else setButton(pip.second, "stop", "stop", "Stop", p.canStop);
}

// ------------------------------------------------------------------ avisos: notificación, sonido, título, icono

function alertUser(title, body) {
  if (document.hidden) attention = true;
  document.title = (attention ? "● " : "") + state.title;
  if (soundOn()) chime();
  if (!("Notification" in window) || Notification.permission !== "granted") return;
  const options = { body, icon: "icon-192.png", badge: "icon-192.png", tag: "focustimer", renotify: true };
  // En Android solo funcionan las notificaciones del service worker.
  navigator.serviceWorker?.getRegistration()
    .then(reg => reg ? reg.showNotification(title, options) : new Notification(title, options))
    .catch(() => { try { new Notification(title, options); } catch { /* sin notificaciones */ } });
}

function askNotifications() {
  if ("Notification" in window && Notification.permission === "default")
    Notification.requestPermission().then(() => render()).catch(() => {});
}

const soundOn = () => storage.get(SOUND_KEY) !== "off";

let audio = null;
function unlockAudio() {
  // Los navegadores solo dejan sonar audio creado tras un clic del usuario.
  if (!audio && window.AudioContext) audio = new AudioContext();
  if (audio?.state === "suspended") audio.resume().catch(() => {});
}

function chime() {
  if (!audio) return;
  const t0 = audio.currentTime;
  [[880, 0], [1175, 0.18], [1568, 0.36]].forEach(([freq, at]) => {
    const osc = audio.createOscillator(), gain = audio.createGain();
    osc.type = "sine";
    osc.frequency.value = freq;
    gain.gain.setValueAtTime(0.0001, t0 + at);
    gain.gain.exponentialRampToValueAtTime(0.25, t0 + at + 0.02);
    gain.gain.exponentialRampToValueAtTime(0.0001, t0 + at + 0.6);
    osc.connect(gain).connect(audio.destination);
    osc.start(t0 + at);
    osc.stop(t0 + at + 0.65);
  });
}

// Progreso en el icono de la pestaña: como la barra del botón de la barra de tareas, pero con colores.
let lastIcon = "";
function favicon(progress, fraction) {
  const pct = progress === "none" ? -1 : Math.round(fraction * 100);
  const key = progress + pct;
  if (key === lastIcon) return;
  lastIcon = key;
  const link = $("favicon");
  if (pct < 0) { link.href = "favicon.png"; return; }
  const c = document.createElement("canvas");
  c.width = c.height = 64;
  const g = c.getContext("2d");
  const color = { focus: "#ff6b4a", break: "#ffd54f", paused: "#a6a6a6" }[progress] ?? "#ff6b4a";
  g.fillStyle = "#000"; g.beginPath(); g.arc(32, 32, 31, 0, Math.PI * 2); g.fill();
  g.lineWidth = 10; g.strokeStyle = "#242424";
  g.beginPath(); g.arc(32, 32, 24, 0, Math.PI * 2); g.stroke();
  g.strokeStyle = color; g.lineCap = "round";
  g.beginPath(); g.arc(32, 32, 24, -Math.PI / 2, -Math.PI / 2 + Math.PI * 2 * Math.max(0.02, fraction)); g.stroke();
  link.href = c.toDataURL("image/png");
}

// ------------------------------------------------------------------ importar / exportar

function exportCsv() {
  const csv = api.ExportCsv();
  const blob = new Blob(["﻿" + csv.replace(/^﻿/, "")], { type: "text/csv;charset=utf-8" });
  const a = el("a");
  a.href = URL.createObjectURL(blob);
  a.download = "sessions.csv";
  a.click();
  setTimeout(() => URL.revokeObjectURL(a.href), 10000);
}

async function importCsv(file) {
  if (!file) return;
  if (file.size > 20 * 1024 * 1024) { notes.data = "That file is too big for a sessions.csv."; render(); return; }
  call("ImportCsv", await file.text());
  notes.data = state.error ?? state.message ?? "";
  render();
}

// ------------------------------------------------------------------ menú de los timers guardados

let menuIndex = -1;
function showMenu(index, x, y) {
  const p = state.presets[index];
  if (!p) return;
  menuIndex = index;
  $("menu-delete").textContent = `Delete "${p.name}"`;
  const m = $("menu");
  m.classList.remove("hidden");
  m.style.left = Math.min(x, window.innerWidth - m.offsetWidth - 8) + "px";
  m.style.top = Math.min(y, window.innerHeight - m.offsetHeight - 8) + "px";
}
function hideMenu() { $("menu").classList.add("hidden"); menuIndex = -1; }

// ------------------------------------------------------------------ eventos

function startFocus() {
  askNotifications();
  const chosen = document.querySelector("#chips .chip.selected")?.dataset.id ?? "";
  call("Start", chosen, $("task").value);
  $("task").blur();
}

function isTyping() {
  const a = document.activeElement;
  return a && (a.tagName === "INPUT" || a.tagName === "SELECT" || a.tagName === "TEXTAREA");
}

function wire() {
  document.addEventListener("pointerdown", unlockAudio, { capture: true });
  document.addEventListener("keydown", unlockAudio, { capture: true });

  for (const t of document.querySelectorAll(".tab")) t.addEventListener("click", () => showPage(Number(t.dataset.page)));

  // Pomodoro
  $("chips").addEventListener("click", e => {
    const b = e.target.closest(".chip");
    if (!b || b.disabled) return;
    if (b.classList.contains("add")) { newCatOpen() ? closeNewCat() : openNewCat(); return; }
    chosenCat = b.dataset.id;
    for (const c of $("chips").querySelectorAll(".chip:not(.add)")) {
      c.classList.toggle("selected", c === b);
      c.setAttribute("aria-checked", c === b);
    }
  });
  $("new-cat-add").addEventListener("click", addNewCat);
  $("new-cat-cancel").addEventListener("click", closeNewCat);
  $("new-cat-name").addEventListener("keydown", e => {
    if (e.key === "Enter") addNewCat();
    else if (e.key === "Escape") closeNewCat();
  });
  $("pop").addEventListener("click", openPip);
  $("start").addEventListener("click", startFocus);
  $("task").addEventListener("keydown", e => { if (e.key === "Enter") startFocus(); });
  $("pause").addEventListener("click", () => call("TogglePause"));
  $("stop").addEventListener("click", () => call("Stop"));
  $("skip").addEventListener("click", () => call("SkipBreak"));

  // Timers
  for (const b of document.querySelectorAll("[data-quick]"))
    b.addEventListener("click", () => { askNotifications(); call("TimerQuick", Number(b.dataset.quick)); });
  const startTimer = () => {
    askNotifications();
    call("TimerStart", $("timer-name").value, $("timer-duration").value);
    if (!state.error) { $("timer-name").value = ""; $("timer-duration").value = ""; }
    else $("timer-duration").focus();
  };
  $("timer-start").addEventListener("click", startTimer);
  for (const id of ["timer-name", "timer-duration"]) $(id).addEventListener("keydown", e => { if (e.key === "Enter") startTimer(); });
  $("preset-save").addEventListener("click", () => call("PresetSave", $("timer-name").value, $("timer-duration").value));
  $("presets").addEventListener("click", e => {
    const b = e.target.closest(".preset");
    if (b) { askNotifications(); call("TimerPreset", Number(b.dataset.index)); }
  });
  $("presets").addEventListener("contextmenu", e => {
    const b = e.target.closest(".preset");
    if (!b) return;
    e.preventDefault();
    showMenu(Number(b.dataset.index), e.clientX, e.clientY);
  });
  $("menu-edit").addEventListener("click", () => {
    const p = state.presets[menuIndex];
    hideMenu();
    if (!p) return;
    $("timer-name").value = p.name;
    $("timer-duration").value = p.input;
    $("timer-duration").focus();
  });
  $("menu-delete").addEventListener("click", () => { const i = menuIndex; hideMenu(); call("PresetDelete", i); });
  document.addEventListener("click", e => { if (!e.target.closest("#menu")) hideMenu(); });
  $("timers").addEventListener("click", e => {
    const b = e.target.closest("button[data-action]");
    if (!b) return;
    const id = Number(b.closest(".timer").dataset.id);
    call({ toggle: "TimerToggle", again: "TimerAgain", remove: "TimerRemove" }[b.dataset.action], id);
  });

  // Ajustes
  const numbers = () => call("SetNumbers", ...["s-focus", "s-short", "s-long", "s-every", "s-daily"].map(id => Number($(id).value) || 0));
  for (const id of ["s-focus", "s-short", "s-long", "s-every", "s-daily"]) $(id).addEventListener("change", numbers);
  $("cat-list").addEventListener("change", () => {
    selectedCat = $("cat-list").value;
    const c = state.categories.find(x => x.id === selectedCat);
    if (c) $("cat-name").value = c.name;
    render();
  });
  $("cat-add").addEventListener("click", () => {
    call("CategoryAdd", $("cat-name").value);
    if (!state.error) { selectedCat = state.categories[state.categories.length - 1].id; $("cat-name").value = ""; render(); }
  });
  $("cat-name").addEventListener("keydown", e => { if (e.key === "Enter") $("cat-add").click(); });
  $("cat-rename").addEventListener("click", () => selectedCat && call("CategoryRename", selectedCat, $("cat-name").value));
  $("cat-up").addEventListener("click", () => selectedCat && call("CategoryMove", selectedCat, -1));
  $("cat-down").addEventListener("click", () => selectedCat && call("CategoryMove", selectedCat, 1));
  $("cat-delete").addEventListener("click", () => {
    const c = state.categories.find(x => x.id === selectedCat);
    if (c && confirm(`Delete the category "${c.name}"?\n\nPast sessions stay in sessions.csv and keep showing under their old name.`))
      call("CategoryDelete", c.id);
  });
  $("cat-weekly").addEventListener("change", () => selectedCat && call("CategoryWeekly", selectedCat, Number($("cat-weekly").value) || 0));
  $("s-sound").addEventListener("change", () => {
    storage.set(SOUND_KEY, $("s-sound").checked ? "on" : "off");
    if ($("s-sound").checked) { unlockAudio(); chime(); }
  });
  $("s-notify").addEventListener("click", askNotifications);
  $("export").addEventListener("click", exportCsv);
  $("import").addEventListener("click", () => $("import-file").click());
  $("import-file").addEventListener("change", async () => {
    await importCsv($("import-file").files[0]);
    $("import-file").value = "";
  });

  // Teclado: 1–4 cambian de pestaña, Espacio pausa (en Pomodoro), salvo mientras escribes.
  document.addEventListener("keydown", e => {
    if (e.ctrlKey || e.metaKey || e.altKey || isTyping()) return;
    if (e.key >= "1" && e.key <= "4") { showPage(Number(e.key) - 1); e.preventDefault(); }
    else if (e.key === " " && page === 0 && state?.pomodoro.canPause && !e.target.closest("button")) {
      call("TogglePause");
      e.preventDefault();
    }
    else if (e.key === "Escape") hideMenu();
  });

  // Cerrar la pestaña con algo en marcha: al volver sigue donde estaba, pero cerrada no puede avisar.
  window.addEventListener("beforeunload", e => {
    if (api?.CloseQuestion()) { e.preventDefault(); e.returnValue = ""; }
  });
}

start();
