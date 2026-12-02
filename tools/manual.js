// Navs built from the modules; the stop you are reading lights up; search filters pieces.
const modules = [...document.querySelectorAll(".module")];
const gauge = document.getElementById("gauge");
const mlist = document.getElementById("mlist");
const mcur = document.getElementById("mcur");
const mnav = document.getElementById("mnav");
const empty = document.getElementById("empty");
const links = [];
const navItems = [];
for (const m of modules) {
  const depth = m.querySelector(".depth").textContent;
  const make = () => {
    const li = document.createElement("li");
    li.innerHTML = `<a href="#${m.id}"><span class="m">${depth}</span><span>${m.dataset.title}</span></a>`;
    return li;
  };
  const g = make(); gauge.appendChild(g); links.push(g.firstChild);
  const ml = make(); mlist.appendChild(ml);
  ml.firstChild.addEventListener("click", () => { mnav.open = false; });
  navItems.push([g, ml]);
}

const root = document.documentElement;
function update() {
  const line = window.innerHeight * 0.35;
  let cur = 0;
  modules.forEach((m, i) => { if (!m.hidden && m.getBoundingClientRect().top <= line) cur = i; });
  links.forEach((a, i) => {
    a.classList.toggle("here", i === cur);
    a.classList.toggle("passed", i < cur);
    if (i === cur) a.setAttribute("aria-current", "true"); else a.removeAttribute("aria-current");
  });
  const max = root.scrollHeight - window.innerHeight;
  root.style.setProperty("--depth", (max > 0 ? Math.min(100, window.scrollY / max * 100) : 0).toFixed(1) + "%");
  mcur.textContent = modules[cur].dataset.title;
}
document.addEventListener("scroll", update, { passive: true });
window.addEventListener("resize", update);

// Search: matches the question, answer, title, file names and code of each piece.
const norm = s => s.toLowerCase().normalize("NFD").replace(/[\u0300-\u036f]/g, "");
const specs = [...document.querySelectorAll(".spec")].map(el => ({ el, text: norm(el.textContent) }));
const inputs = [...document.querySelectorAll(".q-input")];
function filter(q) {
  const words = norm(q).split(/\s+/).filter(Boolean);
  let any = false;
  for (const s of specs) {
    const ok = words.every(w => s.text.includes(w));
    s.el.classList.toggle("off", !ok);
    any ||= ok;
  }
  modules.forEach((m, i) => {
    const visible = !words.length || m.querySelector(".spec:not(.off)") !== null;
    m.hidden = !visible;
    navItems[i].forEach(li => li.classList.toggle("off", !visible));
    const ov = m.querySelector(".overview");
    if (ov) ov.hidden = words.length > 0;
  });
  empty.hidden = any || !words.length;
  update();
}
inputs.forEach(inp => inp.addEventListener("input", () => {
  inputs.forEach(o => { if (o !== inp) o.value = inp.value; });
  filter(inp.value);
}));
update();

// Floating search for phones: bottom sheet, quick-search chips, live result count.
const fab = document.querySelector(".fab");
const sheet = document.getElementById("sheet");
if (fab && sheet) {
  const sheetInput = sheet.querySelector(".q-input");
  const go = sheet.querySelector(".sheet-go");
  const chips = [...sheet.querySelectorAll(".chip")];
  const fabQ = fab.querySelector(".fab-q");
  let backdrop = null;
  const visible = () => document.querySelectorAll(".spec:not(.off)").length;
  const refresh = () => {
    const q = sheetInput.value.trim();
    const n = visible();
    go.textContent = !q ? "Ver todo" : n === 0 ? "Sin resultados" : n === 1 ? "Ver 1 resultado" : `Ver ${n} resultados`;
    go.disabled = q && n === 0;
    chips.forEach(c => c.setAttribute("aria-pressed", String(norm(c.dataset.q) === norm(q))));
    fabQ.hidden = !q;
    fabQ.textContent = q;
    fab.setAttribute("aria-label", q ? `Buscar (filtrando: ${q})` : "Buscar");
  };
  const setQuery = q => {
    inputs.forEach(i => { i.value = q; });
    filter(q);
    refresh();
  };
  const open = () => {
    sheet.hidden = false;
    fab.setAttribute("aria-expanded", "true");
    backdrop = document.createElement("div");
    backdrop.className = "sheet-backdrop";
    backdrop.addEventListener("click", close);
    document.body.appendChild(backdrop);
    refresh();
    sheetInput.focus();
  };
  function close() {
    sheet.hidden = true;
    fab.setAttribute("aria-expanded", "false");
    backdrop?.remove();
    backdrop = null;
    fab.focus();
  }
  const showResults = () => {
    close();
    const first = document.querySelector(".spec:not(.off)");
    if (sheetInput.value.trim() && first) first.scrollIntoView({ block: "start" });
  };
  fab.addEventListener("click", () => (sheet.hidden ? open() : close()));
  sheet.querySelector(".sheet-close").addEventListener("click", close);
  sheet.querySelector(".sheet-clear").addEventListener("click", () => { setQuery(""); sheetInput.focus(); });
  go.addEventListener("click", showResults);
  chips.forEach(c => c.addEventListener("click", () => {
    const same = norm(c.dataset.q) === norm(sheetInput.value);
    setQuery(same ? "" : c.dataset.q);
  }));
  sheetInput.addEventListener("input", refresh);
  sheetInput.addEventListener("keydown", e => { if (e.key === "Enter") { e.preventDefault(); if (!go.disabled) showResults(); } });
  document.addEventListener("keydown", e => { if (e.key === "Escape" && !sheet.hidden) close(); });
}