"use strict";

const sections = ["Produce", "Bakery", "Meat", "Dairy", "Pantry", "Frozen", "Household", "Other"];
const days = ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday"];
const $ = id => document.getElementById(id);
const saved = (key, otherwise) => {
  try { return JSON.parse(localStorage.getItem(key)) ?? otherwise; } catch { return otherwise; }
};
const save = (key, value) => localStorage.setItem(key, JSON.stringify(value));

let me = saved("me", "");
let list = saved("list", { items: [] });
let cookbook = saved("cookbook", { meals: [] });
let week = { dinners: [] };
let monday = mondayOf(new Date());
let habits = [];
let problem = "";
let isLive = true;
let isSignedIn = true;

// What this phone did that the server has not confirmed, oldest first, kept so that a dead spot in the store loses nothing.
let waiting = saved("waiting", []);
let isSending = false;

// What the server confirmed, until the list that comes of it is here.
let confirmed = [];

function el(tag, properties, ...children) {
  const made = Object.assign(document.createElement(tag), properties);
  made.append(...children.filter(child => child !== null && child !== undefined));
  return made;
}

// ---- Where the keyboard is.

// What opened the dialog, to go back to once it closes.
let opener = null;

// Puts new content in place of the old. The keyboard stays on the button it was on, which its name and value tell, or
// goes to the next of that name if it is gone.
function show(id, ...children) {
  const content = $(id);
  const old = opener ?? document.activeElement;
  const isHere = content.contains(old);
  const isSeen = isHere && old.matches(":focus-visible");
  const named = () => [...content.querySelectorAll("button")].filter(button => button.name === old.name);
  const before = isHere ? named() : [];
  content.replaceChildren(...children);
  if (!isHere) return;
  const at = before.indexOf(old);
  const now = new Map(named().map(button => [button.value, button]));
  const next = [...before.slice(at), ...before.slice(0, at).reverse()].map(button => now.get(button.value)).find(Boolean)
    ?? content.querySelector("button") ?? document.querySelector(".tabs [aria-current]");
  if (opener) opener = next; else next.focus({ preventScroll: !isSeen });
}

// ---- Dates, in this phone's own time zone.

function mondayOf(date) {
  const day = new Date(date.getFullYear(), date.getMonth(), date.getDate());
  day.setDate(day.getDate() - (day.getDay() + 6) % 7);
  return day;
}

function plus(date, count) {
  return new Date(date.getFullYear(), date.getMonth(), date.getDate() + count);
}

function written(date) {
  const two = number => String(number).padStart(2, "0");
  return `${date.getFullYear()}-${two(date.getMonth() + 1)}-${two(date.getDate())}`;
}

// ---- Telling the server.

function tell(method, path, body, what) {
  waiting.push({ method, path, body, what });
  save("waiting", waiting);
  render();
  send();
}

async function send() {
  if (isSending) return;
  isSending = true;
  try {
    while (waiting.length > 0) {
      const next = waiting[0];
      const answer = await fetch(next.path, {
        method: next.method,
        headers: next.body ? { "Content-Type": "application/json" } : {},
        body: next.body ? JSON.stringify(next.body) : undefined,
        signal: AbortSignal.timeout(10000),
      });
      if (answer.status === 401) return void askSignIn();
      if (answer.status >= 500 || answer.status === 429) throw new Error("later");
      if (!answer.ok) say(await answer.text() || "That could not be saved.");
      waiting.shift();
      if (answer.ok && next.path.startsWith("/api/list/")) confirmed.push(next);
      save("waiting", waiting);
      render();
    }
  } catch {
    setTimeout(send, 3000);
  } finally {
    isSending = false;
    render();
  }
}

function say(text) {
  problem = text;
  setTimeout(() => { problem = ""; render(); }, 5000);
}

// ---- Hearing from it.

let live;
let isFirst = {};
let losing;

function follow() {
  live?.close();
  isFirst = { list: true, week: true, cookbook: true };
  live = new EventSource(`/api/live/${written(monday)}`);
  live.onopen = () => { clearTimeout(losing); losing = undefined; isLive = true; isFirst = { list: true, week: true, cookbook: true }; send(); render(); };
  live.onerror = () => {
    // A host may end a connection every few minutes, and the next is there before anyone need know.
    losing ??= setTimeout(() => { isLive = false; render(); }, 4000);
    // The browser gives up for good on some errors, such as when nobody is signed in.
    if (live.readyState === EventSource.CLOSED) setTimeout(async () => { if (await findMe()) follow(); }, 1000);
  };
  for (const name of ["list", "week", "cookbook"]) {
    live.addEventListener(name, event => { take(name, JSON.parse(event.data), isFirst[name]); isFirst[name] = false; render(); });
  }
}

function take(name, view, isFirst) {
  if (name === "list") {
    confirmed = [];
    const isTripDone = list.items.some(item => item.boughtBy) && !view.items.some(item => item.boughtBy);
    list = view;
    if (isTripDone || isFirst) learnHabits();
  }
  if (name === "week") week = view;
  if (name === "cookbook") cookbook = view;
  if (name !== "week") save(name, view);
}

async function learnHabits() {
  try {
    const answer = await fetch("/api/habits");
    if (answer.ok) habits = (await answer.json()).habits;
    render();
  } catch { /* They are only an offer. */ }
}

// ---- The list.

// With what this phone ticked and removed already done, as the store's signal may be slow to agree.
function itemsNow() {
  let items = list.items;
  for (const { path, body } of [...confirmed, ...waiting]) {
    if (path === "/api/list/tick") items = items.map(item => item.name === body.name ? { ...item, boughtBy: body.isBought ? me : null } : item);
    if (path === "/api/list/remove") items = items.filter(item => item.name !== body.name);
    if (path === "/api/list/finish") items = items.filter(item => !item.boughtBy);
  }
  return items;
}

function why(item) {
  if (item.boughtBy) return item.boughtBy === me ? "In your cart" : `${item.boughtBy} has it`;
  return item.reasons.map(reason => {
    const whom = reason.dinner ? `for ${reason.for}` : reason.for === me ? "" : `from ${reason.for}`;
    return [reason.amount, whom].filter(Boolean).join(" ");
  }).filter(Boolean).join(", ");
}

function row(item) {
  const tick = el("button", { type: "button", name: item.boughtBy ? "untick" : "tick", value: item.name, className: item.boughtBy ? "item has" : "item" },
    el("span", { className: "box" }), el("span", { className: "name" }, item.name), el("span", { className: "why" }, why(item)));
  tick.setAttribute("aria-pressed", item.boughtBy ? "true" : "false");
  tick.onclick = () => tell("POST", "/api/list/tick", { name: item.name, isBought: !item.boughtBy });
  const more = el("button", { type: "button", name: "change", value: item.name, className: "more" }, "⋯");
  more.setAttribute("aria-label", `Change ${item.name}`);
  more.onclick = () => changeItem(item);
  return el("li", {}, tick, more);
}

function shelf(name, items, className) {
  return el("section", { className: "aisle" },
    el("h2", { className }, name),
    el("ul", { className: "shelf" }, ...[...items].sort((one, other) => one.name.localeCompare(other.name)).map(row)));
}

function showList() {
  const items = itemsNow();
  const wanted = items.filter(item => !item.boughtBy);
  const inCart = items.filter(item => item.boughtBy);
  const aisles = sections.flatMap(section => {
    const here = wanted.filter(item => item.section === section);
    return here.length > 0 ? [shelf(section, here, "sign")] : [];
  });
  const beside = [];
  if (items.length === 0) {
    aisles.push(el("div", { className: "empty" }, el("h2", {}, "Nothing to buy"), el("p", {}, "Add something, or plan a dinner and what it needs will be here.")));
  }
  if (inCart.length > 0) {
    const finish = el("button", { type: "button", name: "finish", className: "main-action" }, "Finish shopping");
    finish.onclick = () => tell("PUT", "/api/list/finish");
    beside.push(shelf("In the cart", inCart, "sign cart"), finish);
  }

  const known = new Set(items.map(item => item.name.toLowerCase()));
  const usuals = habits.filter(habit => habit.trips > 1 && !known.has(habit.name.toLowerCase()))
    .sort((one, other) => other.trips - one.trips || other.lastAt.localeCompare(one.lastAt)).slice(0, 10);
  if (usuals.length > 0) {
    beside.push(el("section", { className: "usuals" }, el("h2", {}, "You often buy"), el("div", {}, ...usuals.map(habit => {
      const add = el("button", { type: "button", name: "usual", value: habit.name }, habit.name);
      add.onclick = () => tell("POST", "/api/list/add", { text: habit.name }, habit.name);
      return add;
    }))));
  }
  show("list-content", el("div", { className: "aisles" }, ...aisles), el("div", { className: "beside" }, ...beside));
}

function changeItem(item) {
  const where = el("select", {}, ...sections.map(section => el("option", { selected: section === item.section }, section)));
  where.onchange = () => { tell("POST", "/api/list/shelve", { name: item.name, section: where.value }); close(); };
  open(item.name, el("label", {}, "Where it is in the store", where),
    others(action("Take off the list", () => tell("POST", "/api/list/remove", { name: item.name })), action("Close", () => {})));
}

// ---- The week.

function showWeek() {
  const sunday = plus(monday, 6);
  const short = { month: "short", day: "numeric" };
  const isThis = written(monday) === written(mondayOf(new Date()));
  $("week-name").textContent = isThis ? "This week" : written(monday) === written(plus(mondayOf(new Date()), 7)) ? "Next week"
    : `${monday.toLocaleDateString(undefined, short)} – ${sunday.toLocaleDateString(undefined, short)}`;
  show("week-content", el("ul", { className: "days" }, ...days.map((day, index) => {
    const date = plus(monday, index);
    const dinner = week.dinners.find(each => each.day === day);
    const open = el("button", { type: "button", name: "day", value: day, className: "day" },
      el("span", { className: "date" }, date.toLocaleDateString(undefined, { weekday: "short" }), el("b", {}, String(date.getDate()))),
      el("span", { className: dinner ? "name" : "none" }, dinner ? dinner.title : "Plan a dinner"));
    open.onclick = () => dinner ? changeDinner(day, dinner) : planDinner(day);
    return el("li", { className: written(date) === written(new Date()) ? "today" : "" }, open);
  })));
}

const text = line => line.amount ? `${line.amount} ${line.name}` : line.name;

function plan(day, title, lines) {
  tell("PUT", `/api/weeks/${written(monday)}/${day}`, { title, lines }, title);
}

function planDinner(day) {
  const meals = [...cookbook.meals].sort((one, other) => one.name.localeCompare(other.name));
  const title = el("input", { maxLength: 80, placeholder: meals.length > 0 ? "Leftovers" : "Tacos" });
  const form = el("form", {}, el("label", {}, meals.length > 0 ? "Or something else" : "What to eat", title), el("button", { className: "main-action" }, "Plan it"));
  form.onsubmit = event => {
    event.preventDefault();
    if (title.value.trim()) { plan(day, title.value.trim(), []); close(); }
  };
  open(day,
    meals.length > 0 ? el("ul", { className: "choices" }, ...meals.map(meal => {
      const choose = el("button", { type: "button" }, meal.name);
      choose.onclick = () => { plan(day, meal.name, meal.lines.map(text)); close(); };
      return el("li", {}, choose);
    })) : null,
    form, others(action("Close", () => {})));
}

function changeDinner(day, dinner) {
  const to = el("select", {}, ...days.map(each => el("option", { selected: each === day }, each)));
  to.onchange = () => { tell("POST", `/api/weeks/${written(monday)}/move`, { dinner: dinner.id.value, to: to.value }); close(); };
  open(dinner.title,
    dinner.lines.length > 0 ? el("ul", { className: "needs" }, ...dinner.lines.map(line => el("li", {}, text(line)))) : null,
    el("label", {}, "Day", to),
    others(action("Take off the plan", () => tell("DELETE", `/api/weeks/${written(monday)}/${day}`)), action("Close", () => {})));
}

// ---- The meals.

function showMeals() {
  const add = el("button", { type: "button", name: "add-meal", className: "main-action" }, "Add a meal");
  add.onclick = () => editMeal(null);
  const out = el("button", { type: "button", name: "sign-out", className: "plain-action" }, "Sign out");
  out.onclick = signOut;
  const meals = [...cookbook.meals].sort((one, other) => one.name.localeCompare(other.name));
  show("meals-content",
    meals.length > 0
      ? el("ul", { className: "shelf meals" }, ...meals.map(meal => {
        const edit = el("button", { type: "button", name: "meal", value: meal.id.value, className: "meal" },
          el("span", { className: "name" }, meal.name), el("span", { className: "why" }, meal.lines.map(line => line.name).join(", ")));
        edit.onclick = () => editMeal(meal);
        return el("li", {}, edit);
      }))
      : el("div", { className: "empty" }, el("h2", {}, "No meals yet"), el("p", {}, "Add the dinners you make often. Planning one puts what it needs on the list.")),
    add, el("p", { className: "account" }, `Signed in as ${me}.`, out));
}

// randomUUID is missing where the page came without HTTPS, as it does at home.
function newId() {
  const bytes = crypto.getRandomValues(new Uint8Array(16));
  bytes[6] = bytes[6] & 0x0f | 0x40;
  bytes[8] = bytes[8] & 0x3f | 0x80;
  return [...bytes].map(byte => byte.toString(16).padStart(2, "0")).join("").replace(/^(.{8})(.{4})(.{4})(.{4})(.{12})$/, "$1-$2-$3-$4-$5");
}

function editMeal(meal) {
  const name = el("input", { maxLength: 80, required: true, value: meal?.name ?? "", placeholder: "Tacos" });
  const lines = el("textarea", { value: meal?.lines.map(text).join("\n") ?? "", placeholder: "1 lb ground beef\n8 tortillas\n2 limes\ncilantro", autocapitalize: "off" });
  const form = el("form", {}, el("label", {}, "Name", name), el("label", {}, "What it needs, one to a line", lines), el("button", { className: "main-action" }, "Save meal"));
  const id = meal?.id.value ?? newId();
  form.onsubmit = event => {
    event.preventDefault();
    tell("PUT", `/api/meals/${id}`, { name: name.value.trim(), lines: lines.value.split("\n") }, name.value.trim());
    close();
  };
  open(meal ? "Change meal" : "Add a meal", form, others(
    meal ? action("Delete meal", () => { if (confirm(`Delete ${meal.name}?`)) tell("DELETE", `/api/meals/${id}`); }) : null,
    action("Close", () => {})));
}

// ---- The dialog, of which there is one at a time.

function action(name, does) {
  const button = el("button", { type: "button", className: "plain-action" }, name);
  button.onclick = () => { does(); close(); };
  return button;
}

const others = (...actions) => el("div", { className: "others" }, ...actions);

function open(title, ...content) {
  $("dialog").replaceChildren(el("h2", { id: "dialog-title" }, title), ...content.filter(Boolean));
  $("dialog").setAttribute("aria-labelledby", "dialog-title");
  opener ??= document.activeElement;
  $("dialog").showModal();
}

function close() {
  $("dialog").close();
}

// ---- Who it is.

// Asks the server who is signed in, and goes on with whom it last was if there is no connection.
async function findMe() {
  try {
    const answer = await fetch("/api/session");
    if (answer.status === 401) { askSignIn(); return false; }
    if (answer.ok) {
      me = (await answer.json()).name ?? "Someone";
      save("me", me);
      if (!isSignedIn) { isSignedIn = true; close(); }
      render();
    }
  } catch { /* As above. */ }
  return true;
}

async function askSignIn() {
  if (!isSignedIn) return;
  isSignedIn = false;
  live?.close();
  clearTimeout(losing);
  losing = undefined;
  isLive = true;
  render();
  const failed = document.cookie.split("; ").some(each => each.startsWith("sign-in-failed="));
  if (failed) document.cookie = "sign-in-failed=; path=/; max-age=0";
  const why = el("p", {}, failed ? "That did not work. Only accounts that were let in can use this list." : "This list is for those who share it.");
  const go = el("button", { type: "button", className: "main-action" }, "Sign in");
  go.onclick = () => { location.href = "/api/session/sign-in?returnUrl=/"; };
  open("Groceries", why, await isDevelopment() ? nameForm() : go);
}

// On a developer's computer there is no provider, and a name is enough.
async function isDevelopment() {
  try { return (await fetch("/api/session/development")).status === 204; } catch { return false; }
}

function nameForm() {
  const name = el("input", { maxLength: 40, required: true, autocomplete: "given-name", value: me });
  const form = el("form", {}, el("label", {}, "Your name", name), el("button", { className: "main-action" }, "Sign in"));
  form.onsubmit = async event => {
    event.preventDefault();
    await fetch("/api/session/development", { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify({ name: name.value }) });
    if (await findMe()) { follow(); send(); }
  };
  return form;
}

async function signOut() {
  if (waiting.length > 0 && !confirm("Some changes were not sent yet, and will be lost. Sign out?")) return;
  try {
    if (!(await fetch("/api/session", { method: "DELETE" })).ok) throw new Error("later");
    localStorage.clear();
    location.reload();
  } catch { say("You are still signed in, as there is no connection."); render(); }
}

$("dialog").addEventListener("cancel", event => { if (!isSignedIn) event.preventDefault(); });
$("dialog").addEventListener("close", () => {
  if ($("dialog").open) return;
  const to = opener;
  opener = null;
  to?.focus({ preventScroll: true });
});

// As the keyboard goes on to the next thing, Enter held down would tick them all.
document.addEventListener("keydown", event => { if (event.repeat && event.key === "Enter" && event.target.matches("button")) event.preventDefault(); });

// ---- All of it.

let view = "list";

function render() {
  const unsent = waiting.filter(each => each.what).map(each => each.what);
  const notice = problem || (!isLive && waiting.length > 0 ? `No connection. ${waiting.length === 1 ? "1 change waits" : `${waiting.length} changes wait`} to be sent${unsent.length > 0 ? `: ${unsent.join(", ")}` : ""}.`
    : !isLive ? "No connection. You can go on, and it is sent later." : "");
  $("notice").textContent = notice;
  $("notice").hidden = !notice;
  for (const name of ["list", "week", "meals"]) $(name).hidden = name !== view || !isSignedIn;
  $("bar").hidden = !isSignedIn;
  $("add").hidden = view !== "list";
  for (const tab of document.querySelectorAll(".tabs button")) {
    if (tab.dataset.view === view) tab.setAttribute("aria-current", "page"); else tab.removeAttribute("aria-current");
  }
  if (view === "list") showList();
  if (view === "week") showWeek();
  if (view === "meals") showMeals();
}

function turnTo(other) {
  monday = other;
  week = { dinners: [] };
  follow();
  render();
}

$("add").onsubmit = event => {
  event.preventDefault();
  const typed = $("add-text").value.trim();
  if (typed) tell("POST", "/api/list/add", { text: typed }, typed);
  $("add-text").value = "";
};
$("week-before").onclick = () => turnTo(plus(monday, -7));
$("week-after").onclick = () => turnTo(plus(monday, 7));
for (const tab of document.querySelectorAll(".tabs button")) tab.onclick = () => { view = tab.dataset.view; scrollTo(0, 0); render(); };

// A phone that slept may hold a connection that is dead without knowing.
document.addEventListener("visibilitychange", () => { if (!document.hidden && isSignedIn) follow(); });

render();
findMe().then(isIn => { if (isIn) { follow(); send(); } });
