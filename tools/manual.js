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
