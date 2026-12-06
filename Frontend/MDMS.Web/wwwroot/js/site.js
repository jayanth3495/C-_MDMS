// Please see documentation at https://learn.microsoft.com/aspnet/core/client-side/bundling-and-minification
// for details on configuring this project to bundle and minify static web assets.

function toggleSidebar() {
  document.getElementById("sidebar")?.classList.toggle("open");
}

function togglePassword(id) {
  const input = document.getElementById(id);
  if (!input) return;
  input.type = input.type === "password" ? "text" : "password";
}

document.addEventListener("DOMContentLoaded", () => {
  const storedTheme = localStorage.getItem("mdms-theme");
  if (storedTheme === "dark") document.body.classList.add("dark");

  document.getElementById("themeToggle")?.addEventListener("click", () => {
    document.body.classList.toggle("dark");
    localStorage.setItem(
      "mdms-theme",
      document.body.classList.contains("dark") ? "dark" : "light");
  });

  document.querySelectorAll(".mdms-sidebar nav a").forEach((link) => {
    const path = window.location.pathname;
    if (link.pathname === path || (link.pathname !== "/zone/dashboard" && path.startsWith(`${link.pathname}/`))) {
      link.classList.add("active");
    }
  });

  document.getElementById("profileMenuButton")?.addEventListener("click", () => {
    document.getElementById("profileDropdown")?.classList.toggle("open");
  });

  document.querySelector("[data-zone-selector]")?.addEventListener("change", (event) => {
    const zoneId = event.currentTarget.value;
    const url = new URL(window.location.href);
    if (zoneId) url.searchParams.set("zoneId", zoneId);
    else url.searchParams.delete("zoneId");
    window.location.assign(url);
  });

  window.addEventListener("pageshow", () => {
    const refreshButton = document.getElementById("refreshButton");
    if (refreshButton) {
      refreshButton.disabled = false;
      refreshButton.classList.remove("is-refreshing");
    }
  });

  renderMdmsContent();
});

function refreshPage(button) {
  if (!button || button.disabled) return;
  button.disabled = true;
  button.classList.add("is-refreshing");
  window.setTimeout(() => window.location.reload(), 160);
}

function renderMdmsContent() {
  const root = document.getElementById("mdms-content");
  const source = document.getElementById("mdms-api-data");
  if (!root || !source) return;

  let data;
  try { data = JSON.parse(source.textContent); }
  catch { root.innerHTML = '<div class="alert-state"><strong>Invalid API response</strong></div>'; return; }

  const payload = data.items ? data.items : data;
  const values = Array.isArray(payload) ? payload : [payload];
  const recordCollections = Array.isArray(payload)
    ? [payload]
    : payload && typeof payload === "object"
      ? Object.values(payload).filter(Array.isArray)
      : [];

  if (!Array.isArray(payload) && payload && typeof payload === "object") {
    const statFields = Object.entries(payload).filter(([, value]) =>
      typeof value === "number" || typeof value === "string" || typeof value === "boolean");
    if (statFields.length) {
      const grid = document.createElement("div");
      grid.className = "stat-grid";
      statFields.forEach(([key, value]) => {
        const card = document.createElement("article");
        card.className = "stat-card";
          card.innerHTML = `<span class="stat-icon" aria-hidden="true">${statIcon(key)}</span><strong>${escapeHtml(formatValue(value))}</strong><span>${escapeHtml(humanize(key))}</span>`;
        grid.appendChild(card);
      });
      root.appendChild(grid);
    }
  }

  if (Array.isArray(payload) || values.some((item) => item && typeof item === "object")) {
    renderTable(root, payload);
  }

  if (recordCollections.length && recordCollections.every((rows) => rows.length === 0)) {
    const empty = document.createElement("div");
    empty.className = "empty-state";
    empty.innerHTML = "<h2>No records yet</h2><p>There is no data available for this view.</p>";
    root.appendChild(empty);
  }

  values.forEach((item) => {
    if (!item || typeof item !== "object") return;
    Object.entries(item).forEach(([key, value]) => {
      if (Array.isArray(value) && value.length && value.every((row) => row && typeof row === "object")) {
        renderChart(root, key, value);
      }
    });
  });

  if (typeof window.Chart === "undefined") return;
  root.querySelectorAll("canvas[data-chart]").forEach((canvas) => {
    const rows = JSON.parse(canvas.dataset.chart);
    if (!rows.length) return;
    const labelKey = Object.keys(rows[0]).find((key) => typeof rows[0][key] === "string") || "label";
    const valueKeys = Object.keys(rows[0]).filter((key) => typeof rows[0][key] === "number");
    const valueKey = valueKeys.find((key) => !/id$/i.test(key)) || valueKeys[0];
    if (!valueKey) return;
    new Chart(canvas, {
      type: "bar",
      data: {
        labels: rows.map((row) => row[labelKey] ?? row.name ?? row.zoneName),
        datasets: [{ label: humanize(valueKey), data: rows.map((row) => row[valueKey]), backgroundColor: "#176b87" }]
      },
      options: { responsive: true, maintainAspectRatio: false }
    });
  });
}

function renderTable(root, payload) {
  const rows = Array.isArray(payload) ? payload : Object.values(payload).find(Array.isArray);
  if (!Array.isArray(rows) || !rows.length) return;
  const keys = Object.keys(rows[0]).filter((key) => typeof rows[0][key] !== "object");
  const statusKey = keys.find((key) => /status|severity/i.test(key));
  const card = document.createElement("div");
  card.className = "table-card";
  card.innerHTML = `<div class="table-toolbar"><label class="table-search-label">Search<input type="search" class="table-search" placeholder="Search this table..." aria-label="Search table"></label>` +
    `${statusKey ? `<label class="table-filter-label">Status<select class="table-status-filter" aria-label="Filter by status"><option value="">All</option></select></label>` : ""}` +
    `</div><div class="table-scroll"><table class="mdms-table"><thead><tr>${keys.map((key) => `<th><button type="button" class="sort-button" data-sort="${escapeHtml(key)}">${escapeHtml(humanize(key))}<span aria-hidden="true"> ↕</span></button></th>`).join("")}</tr></thead>` +
    `<tbody></tbody></table></div><div class="table-pagination"><span class="table-count"></span><div><button type="button" class="btn btn-secondary table-prev">Previous</button><button type="button" class="btn btn-secondary table-next">Next</button></div></div>`;
  root.appendChild(card);

  const pageSize = 10;
  let page = 0;
  let sortKey = null;
  let sortAscending = true;
  const search = card.querySelector(".table-search");
  const statusFilter = card.querySelector(".table-status-filter");
  if (statusKey && statusFilter) {
    [...new Set(rows.map((row) => row[statusKey]).filter((value) => value !== null && value !== undefined))]
      .sort()
      .forEach((value) => statusFilter.add(new Option(String(value), String(value))));
  }

  const updateTable = () => {
    const term = search.value.trim().toLowerCase();
    const selectedStatus = statusFilter?.value ?? "";
    let filtered = rows.filter((row) =>
      (!term || keys.some((key) => String(row[key] ?? "").toLowerCase().includes(term))) &&
      (!selectedStatus || String(row[statusKey]) === selectedStatus));
    if (sortKey) {
      filtered = [...filtered].sort((a, b) => {
        const left = a[sortKey] ?? "";
        const right = b[sortKey] ?? "";
        const comparison = typeof left === "number" && typeof right === "number"
          ? left - right
          : String(left).localeCompare(String(right), undefined, { numeric: true, sensitivity: "base" });
        return sortAscending ? comparison : -comparison;
      });
    }

    const pageCount = Math.max(1, Math.ceil(filtered.length / pageSize));
    page = Math.min(page, pageCount - 1);
    const body = card.querySelector("tbody");
    body.innerHTML = filtered.slice(page * pageSize, (page + 1) * pageSize).map((row) =>
      `<tr>${keys.map((key) => `<td>${renderTableValue(row[key])}</td>`).join("")}</tr>`).join("");
    card.querySelector(".table-count").textContent = filtered.length
      ? `${page * pageSize + 1}–${Math.min((page + 1) * pageSize, filtered.length)} of ${filtered.length}`
      : "No matching records";
    card.querySelector(".table-prev").disabled = page === 0;
    card.querySelector(".table-next").disabled = page >= pageCount - 1;
  };

  search.addEventListener("input", () => { page = 0; updateTable(); });
  statusFilter?.addEventListener("change", () => { page = 0; updateTable(); });
  card.querySelector(".table-prev").addEventListener("click", () => { page -= 1; updateTable(); });
  card.querySelector(".table-next").addEventListener("click", () => { page += 1; updateTable(); });
  card.querySelectorAll(".sort-button").forEach((button) => {
    button.addEventListener("click", () => {
      const nextKey = button.dataset.sort;
      sortAscending = sortKey === nextKey ? !sortAscending : true;
      sortKey = nextKey;
      updateTable();
    });
  });
  updateTable();
}

function renderChart(root, key, rows) {
  const card = document.createElement("div");
  card.className = "chart-card";
  card.innerHTML = `<h2>${escapeHtml(humanize(key))}</h2><canvas data-chart="${escapeHtml(JSON.stringify(rows))}" height="220"></canvas>`;
  root.appendChild(card);
}

function renderTableValue(value) {
  if (value === null || value === undefined) return "-";
  if (typeof value === "boolean") return value ? "Enabled" : "Disabled";
  if (typeof value === "string" && /^(Paid|Pending|Overdue|Active|Inactive|Open|Acknowledged|Critical|Medium|Faulty|Unpaid)$/i.test(value))
    return `<span class="status-badge status-${value.toLowerCase()}">${escapeHtml(value)}</span>`;
  return escapeHtml(formatValue(value));
}

function formatValue(value) {
  if (typeof value === "number") return new Intl.NumberFormat("en-IN", { maximumFractionDigits: 2 }).format(value);
  return String(value);
}

function humanize(value) {
  return String(value).replace(/([A-Z])/g, " $1").replace(/^./, (letter) => letter.toUpperCase());
}

function statIcon(key) {
  const name = key.toLowerCase();
  if (name.includes("meter")) return "◉";
  if (name.includes("customer") || name.includes("user")) return "♟";
  if (name.includes("consumption") || name.includes("usage")) return "⌁";
  if (name.includes("bill") || name.includes("amount") || name.includes("outstanding")) return "▤";
  if (name.includes("alert")) return "!";
  if (name.includes("zone")) return "◎";
  return "•";
}

function escapeHtml(value) {
  return String(value).replace(/[&<>"']/g, (character) => ({
    "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#039;"
  })[character]);
}
