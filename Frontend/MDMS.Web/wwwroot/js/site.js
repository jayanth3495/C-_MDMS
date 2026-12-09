
// Please see documentation at https://learn.microsoft.com/aspnet/core/client-side/bundling-and-minification
// for details on configuring this project to bundle and minify static web assets.

function toggleSidebar() {
  const sidebar = document.getElementById("sidebar");
  const backdrop = document.querySelector(".sidebar-backdrop");
  const open = !sidebar?.classList.contains("open");
  sidebar?.classList.toggle("open", open);
  backdrop?.classList.toggle("open", open);
  document.querySelector(".menu-toggle")?.setAttribute("aria-expanded", String(open));
}

function closeSidebar() {
  document.getElementById("sidebar")?.classList.remove("open");
  document.querySelector(".sidebar-backdrop")?.classList.remove("open");
  document.querySelector(".menu-toggle")?.setAttribute("aria-expanded", "false");
}

function togglePassword(id) {
  const input = document.getElementById(id);
  if (!input) return;
  input.type = input.type === "password" ? "text" : "password";
}

document.addEventListener("DOMContentLoaded", () => {
  const storedTheme = localStorage.getItem("mdms-theme");
  if (storedTheme === "dark") document.body.classList.add("dark");
  updateThemeButton();

  document.getElementById("themeToggle")?.addEventListener("click", () => {
    document.body.classList.toggle("dark");
    localStorage.setItem(
      "mdms-theme",
      document.body.classList.contains("dark") ? "dark" : "light");
    updateThemeButton();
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

function updateThemeButton() {
  const button = document.getElementById("themeToggle");
  const dark = document.body.classList.contains("dark");
  if (!button) return;
  const icon = button.querySelector(".theme-icon");
  if (icon) icon.textContent = dark ? "☀" : "☾";
  button.title = dark ? "Switch to light theme" : "Switch to dark theme";
  button.setAttribute("aria-label", button.title);
}

function refreshPage(button) {
  if (!button || button.disabled) return;
  button.disabled = true;
  button.classList.add("is-refreshing");
  window.setTimeout(() => window.location.reload(), 160);
}

function renderMdmsContent(root = document.getElementById("mdms-content"), source = document.getElementById("mdms-api-data")) {
  if (!root || !source) return;

  let data;
  try { data = JSON.parse(source.textContent); }
  catch { root.innerHTML = '<div class="alert-state"><strong>Invalid API response</strong></div>'; return; }

  if (data && typeof data.period === "string" && Array.isArray(data.buckets)) {
    const emptyBuckets = data.buckets.filter((bucket) => Number(bucket.readingCount) === 0).length;
    if (emptyBuckets > 0) {
      const note = document.createElement("p");
      note.className = "report-data-note";
      note.textContent = `${emptyBuckets} ${emptyBuckets === 1 ? "period has" : "periods have"} no stored meter readings. Only recorded readings are included in the report.`;
      root.appendChild(note);
    }
    renderConsumptionReport(root, data);
    return;
  }

  const payload = data.items ? data.items : data;
  const values = Array.isArray(payload) ? payload : [payload];
  const recordCollections = Array.isArray(payload)
    ? [payload]
    : payload && typeof payload === "object"
      ? Object.values(payload).filter(Array.isArray)
      : [];

  if (root.dataset.managementResource?.startsWith("settings-")) {
    renderSettingsForm(root, payload, root.dataset.managementResource);
    return;
  }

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
    if (Array.isArray(payload) && (root.dataset.zoneMap === "true" || payload.some((row) => row && row.latitude !== undefined && row.longitude !== undefined)))
      renderZoneMap(root, payload);
    renderTable(root, payload, data);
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
    const dark = document.body.classList.contains("dark");
    const mutedColor = getComputedStyle(document.body).getPropertyValue("--mdms-muted").trim() || (dark ? "#a7b6c8" : "#607184");
    const gridColor = dark ? "rgba(167, 182, 200, .12)" : "rgba(96, 113, 132, .14)";
    new Chart(canvas, {
      type: "bar",
      data: {
        labels: rows.map((row) => row[labelKey] ?? row.name ?? row.zoneName),
        datasets: [{
          label: humanize(valueKey),
          data: rows.map((row) => row[valueKey]),
          backgroundColor: dark ? "rgba(112, 183, 239, .78)" : "rgba(35, 112, 169, .78)",
          borderColor: dark ? "#8bc9f5" : "#1769aa",
          borderWidth: 1,
          borderRadius: 7,
          maxBarThickness: 38
        }]
      },
      options: {
        responsive: true,
        maintainAspectRatio: false,
        interaction: { mode: "index", intersect: false },
        plugins: {
          legend: { display: false },
          tooltip: { backgroundColor: dark ? "#0d1826" : "#15283d", titleColor: "#fff", bodyColor: "#e7eef6", padding: 11, cornerRadius: 9, displayColors: false }
        },
        scales: {
          x: { grid: { display: false }, ticks: { color: mutedColor, maxRotation: 0, autoSkip: true } },
          y: { beginAtZero: true, grid: { color: gridColor }, ticks: { color: mutedColor, precision: 0 }, border: { display: false } }
        }
      },
    });
  });
}

function renderConsumptionReport(root, report) {
  const buckets = report.buckets;
  const totalKwh = buckets.reduce((sum, bucket) => sum + (Number(bucket.consumptionKwh) || 0), 0);
  const totalReadings = buckets.reduce((sum, bucket) => sum + (Number(bucket.readingCount) || 0), 0);
  const average = totalReadings ? totalKwh / totalReadings : 0;
  const summary = document.createElement("div");
  summary.className = "report-summary-grid";
  const metrics = [
    ["Total consumption", `${formatValue(totalKwh)} kWh`],
    ["Meter readings", formatValue(totalReadings)],
    ["Average per reading", `${formatValue(average)} kWh`]
  ];
  metrics.forEach(([label, value]) => {
    const card = document.createElement("article");
    card.className = "report-summary-card";
    card.innerHTML = `<span>${escapeHtml(label)}</span><strong>${escapeHtml(value)}</strong>`;
    summary.appendChild(card);
  });
  root.appendChild(summary);

  const chart = document.createElement("section");
  chart.className = "report-bucket-chart";
  chart.innerHTML = `<h2>Consumption by period</h2><div class="report-bars"></div>`;
  const bars = chart.querySelector(".report-bars");
  const max = Math.max(0, ...buckets.map((bucket) => Number(bucket.consumptionKwh) || 0));
  buckets.forEach((bucket) => {
    const amount = Number(bucket.consumptionKwh) || 0;
    const width = max ? Math.max(amount > 0 ? 2 : 0, Math.min(100, amount / max * 100)) : 0;
    const row = document.createElement("div");
    row.className = "report-bar-row";
    row.innerHTML = `<span class="report-bar-label">${escapeHtml(bucket.label)}</span><span class="report-bar-track"><span class="report-bar-fill" style="width:${width}%"></span></span><strong>${escapeHtml(formatValue(amount))} kWh</strong>`;
    bars.appendChild(row);
  });
  root.appendChild(chart);
  renderTable(root, buckets, report);
}

function renderZoneMap(root, rows) {
  const points = rows.filter((row) => row.latitude !== null && row.latitude !== undefined && row.longitude !== null && row.longitude !== undefined && Number.isFinite(Number(row.latitude)) && Number.isFinite(Number(row.longitude)));
  const card = document.createElement("section");
  card.className = "zone-map-card";
  const title = document.createElement("h2");
  title.textContent = "Zone locations";
  if (!points.length) {
    const message = document.createElement("p");
    message.className = "empty-state";
    message.textContent = "No zone coordinates are configured yet. Add latitude and longitude to the zone records to display map markers.";
    card.append(title, message);
    root.appendChild(card);
    return;
  }
  const plot = document.createElement("div");
  plot.className = "zone-map-plot";
  plot.setAttribute("role", "img");
  plot.setAttribute("aria-label", `Map of ${points.length} zones with location coordinates`);
  const longitudes = points.map((row) => Number(row.longitude));
  const latitudes = points.map((row) => Number(row.latitude));
  const minLon = Math.min(...longitudes), maxLon = Math.max(...longitudes);
  const minLat = Math.min(...latitudes), maxLat = Math.max(...latitudes);
  if (typeof window.L !== "undefined") {
    plot.classList.add("leaflet-map");
    card.append(title, plot);
    root.appendChild(card);
    const map = window.L.map(plot).setView([latitudes[0], longitudes[0]], points.length > 1 ? 6 : 10);
    window.L.tileLayer("https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png", {
      maxZoom: 19,
      attribution: "© OpenStreetMap contributors"
    }).addTo(map);
    const markers = [];
    points.forEach((row) => {
      const popup = `<strong>${escapeHtml(row.name ?? "Zone")}</strong><br>` +
        `Customers: ${escapeHtml(row.customerCount ?? 0)}<br>` +
        `Monthly consumption: ${escapeHtml(formatValue(Number(row.monthlyConsumptionKwh ?? 0)))} kWh<br>` +
        `Critical alerts: ${escapeHtml(row.criticalAlertCount ?? 0)}`;
      markers.push(window.L.marker([Number(row.latitude), Number(row.longitude)]).addTo(map).bindPopup(popup));
    });
    if (markers.length > 1) map.fitBounds(window.L.featureGroup(markers).getBounds().pad(0.2));
    return;
  }
  points.forEach((row) => {
    const marker = document.createElement("span");
    marker.className = "zone-map-marker";
    const x = maxLon === minLon ? 50 : 8 + ((Number(row.longitude) - minLon) / (maxLon - minLon)) * 84;
    const y = maxLat === minLat ? 50 : 8 + ((maxLat - Number(row.latitude)) / (maxLat - minLat)) * 84;
    marker.style.left = `${x}%`;
    marker.style.top = `${y}%`;
    marker.title = String(row.name ?? "Zone");
    const popup = document.createElement("span");
    popup.className = "zone-map-popup";
    popup.textContent = `${row.name ?? "Zone"} · Customers ${row.customerCount ?? "-"} · Monthly ${formatValue(Number(row.monthlyConsumptionKwh ?? 0))} kWh · Critical alerts ${row.criticalAlertCount ?? 0}`;
    marker.addEventListener("click", () => {
      plot.querySelector(".zone-map-popup")?.remove();
      plot.appendChild(popup);
    });
    const label = document.createElement("span");
    label.className = "zone-map-label";
    label.textContent = String(row.name ?? "Zone");
    marker.appendChild(label);
    plot.appendChild(marker);
  });
  card.append(title, plot);
  root.appendChild(card);
}

function renderTable(root, payload, pageData = null) {
  const rows = Array.isArray(payload) ? payload : Object.values(payload).find(Array.isArray);
  const managementResource = root.dataset.managementResource || "";
  const canManage = ["zones", "customers", "meters", "users"].includes(managementResource);

  // Show View actions only on the End User Bills page.
  const isEndUserBills = window.location.pathname.replace(/\/+$/, "") === "/user/bills";
  const hasActions = canManage || isEndUserBills;

  if (!Array.isArray(rows) || (!rows.length && !canManage)) return;
  const serverPaged = pageData && Number.isInteger(pageData.page) && Number.isInteger(pageData.pageSize) && Number.isInteger(pageData.totalCount);

  // Hide billing date fields only on the End User Bills & Payments page.
  // The original API data remains unchanged.
  const hiddenEndUserBillDateFields = new Set([
  "issuedat",
  "dueat"
]);

  const endUserBillFields = new Set([
    "meterid", "meternumber", "openingreading", "closingreading", "tariffperkwh", "generatedat"
  ]);
  const rowKeys = isEndUserBills
    ? [...new Set(rows.flatMap((row) => Object.keys(row)))]
    : rows.length ? Object.keys(rows[0]) : [];
  const keys = rowKeys.length
    ? rowKeys.filter((key) =>
        (typeof rows[0][key] !== "object" ||
          (isEndUserBills && endUserBillFields.has(key.toLowerCase()) &&
            rows.every((row) => Object.hasOwn(row, key)))) &&
        !(isEndUserBills && hiddenEndUserBillDateFields.has(key.toLowerCase())))
    : [];

  const statusKey = keys.find((key) => /status|severity|isactive|isread/i.test(key));
  const card = document.createElement("div");
  card.className = isEndUserBills ? "table-card bill-history-table-card" : "table-card";
  card.innerHTML = `<p class="management-message" role="status" aria-live="polite"></p><div class="table-toolbar"><label class="table-search-label">Search<input type="search" class="table-search" placeholder="Search this table..." aria-label="Search table"></label>` +
    `${statusKey ? `<label class="table-filter-label">Status<select class="table-status-filter" aria-label="Filter by status"><option value="">All</option></select></label>` : ""}` +
    `${canManage && managementResource !== "users" ? '<button type="button" class="btn btn-primary management-create">Add record</button>' : ""}` +
    `</div><div class="table-scroll"><table class="mdms-table"><thead><tr>${keys.map((key) => `<th><button type="button" class="sort-button" data-sort="${escapeHtml(key)}">${escapeHtml(humanize(key))}<span aria-hidden="true"> ↕</span></button></th>`).join("")}${hasActions ? "<th>Actions</th>" : ""}</tr></thead>` +
    `<tbody></tbody></table></div><div class="table-pagination"><span class="table-count"></span><div><button type="button" class="btn btn-secondary table-prev">Previous</button><button type="button" class="btn btn-secondary table-next">Next</button></div></div>`;
  root.appendChild(card);

  const queryPrefix = root.dataset.queryPrefix || "";
  const queryKey = (key) => queryPrefix ? `${queryPrefix}${key[0].toUpperCase()}${key.slice(1)}` : key;
  const pageSize = serverPaged ? pageData.pageSize : 10;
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

  const renderRows = (items) => items.map((row, rowIndex) => {
    const billId = row.id ?? row.Id;

    const actions = canManage
      ? `<td class="table-actions"><button type="button" class="btn btn-secondary management-edit" data-row="${rowIndex}">Edit</button>${managementResource !== "meters" && typeof row.isActive === "boolean" ? `<button type="button" class="btn btn-secondary management-status" data-row="${rowIndex}" data-active="${row.isActive}">${row.isActive ? "Deactivate" : "Activate"}</button>` : managementResource === "meters" && row.status !== undefined ? `<button type="button" class="btn btn-secondary management-status" data-row="${rowIndex}" data-active="${escapeHtml(row.status)}">${String(row.status).toLowerCase() === "active" ? "Deactivate" : "Activate"}</button>` : ""}</td>`
      : isEndUserBills
        ? `<td class="table-actions">${billId !== undefined && billId !== null ? `<a class="btn btn-secondary" href="/user/bills/${encodeURIComponent(String(billId))}">View</a>` : "-"}</td>`
        : "";

    return `<tr>${keys.map((key) => `<td>${renderTableValue(row[key], key)}</td>`).join("")}${actions}</tr>`;
  }).join("");

  const bindManagement = (items) => {
    if (!canManage) return;
    card.querySelectorAll(".management-edit").forEach((button) => button.addEventListener("click", () =>
      openManagementDialog(root, managementResource, "update", items[Number(button.dataset.row)])));
    card.querySelectorAll(".management-status").forEach((button) => button.addEventListener("click", async () => {
      const row = items[Number(button.dataset.row)];
      let body;
      if (managementResource === "meters") body = { status: String(button.dataset.active).toLowerCase() === "active" ? "Inactive" : "Active" };
      else body = { isActive: button.dataset.active !== "true" };
      await submitManagementAction(root, managementResource, "status", row.id, body);
    }));
  };

  card.querySelector(".management-create")?.addEventListener("click", () => openManagementDialog(root, managementResource, "create", null));

  if (serverPaged) {
    const query = new URLSearchParams(window.location.search);
    search.value = query.get(queryKey("search")) ?? "";
    if (statusFilter && statusKey) {
      const filterKey = statusKey.toLowerCase() === "isactive" ? "isActive" : statusKey.toLowerCase() === "isread" ? "isRead" : statusKey.toLowerCase() === "severity" ? "severity" : "status";
      statusFilter.value = query.get(queryKey(filterKey)) ?? "";
    }
    const submitQuery = (update) => {
      const next = new URL(window.location.href);
      const params = next.searchParams;
      params.set(queryKey("page"), "1");
      params.set(queryKey("pageSize"), String(pageSize));
      update(params);
      window.location.assign(next);
    };
    let searchTimer;
    search.addEventListener("input", () => {
      window.clearTimeout(searchTimer);
      searchTimer = window.setTimeout(() => submitQuery((params) => {
        const term = search.value.trim();
        if (term) params.set(queryKey("search"), term); else params.delete(queryKey("search"));
      }), 350);
    });
    statusFilter?.addEventListener("change", () => submitQuery((params) => {
      const filterKey = statusKey.toLowerCase() === "isactive" ? "isActive" : statusKey.toLowerCase() === "isread" ? "isRead" : statusKey.toLowerCase() === "severity" ? "severity" : "status";
      if (statusFilter.value) params.set(queryKey(filterKey), statusFilter.value); else params.delete(queryKey(filterKey));
    }));
    card.querySelectorAll(".sort-button").forEach((button) => button.addEventListener("click", () => submitQuery((params) => {
      const nextKey = button.dataset.sort;
      const sortByKey = queryKey("sortBy");
      const sortDescendingKey = queryKey("sortDescending");
      const descending = params.get(sortByKey) === nextKey ? params.get(sortDescendingKey) !== "true" : false;
      params.set(sortByKey, nextKey);
      params.set(sortDescendingKey, String(descending));
    })));
    const serverUpdate = (nextPage) => {
      const next = new URL(window.location.href);
      next.searchParams.set(queryKey("page"), String(nextPage));
      next.searchParams.set(queryKey("pageSize"), String(pageSize));
      window.location.assign(next);
    };
    const serverBody = card.querySelector("tbody");
    serverBody.innerHTML = renderRows(rows);
    bindManagement(rows);
    const current = pageData.page;
    const total = pageData.totalCount;
    card.querySelector(".table-count").textContent = total
      ? `${(current - 1) * pageSize + 1}–${Math.min(current * pageSize, total)} of ${total}` : "No matching records";
    card.querySelector(".table-prev").disabled = current <= 1;
    card.querySelector(".table-next").disabled = current * pageSize >= total;
    card.querySelector(".table-prev").addEventListener("click", () => serverUpdate(Math.max(1, current - 1)));
    card.querySelector(".table-next").addEventListener("click", () => serverUpdate(current + 1));
    return;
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
    const visibleRows = filtered.slice(page * pageSize, (page + 1) * pageSize);
    body.innerHTML = renderRows(visibleRows);
    bindManagement(visibleRows);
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

function renderTableValue(value, key = "") {
  if (value === null || value === undefined) return "-";
  if (typeof value === "boolean") return value ? "Enabled" : "Disabled";
  if (typeof value === "string" && /^(Paid|Pending|Overdue|Active|Inactive|Open|Acknowledged|Critical|Medium|Faulty|Unpaid)$/i.test(value))
    return `<span class="status-badge status-${value.toLowerCase()}">${escapeHtml(value)}</span>`;
  if (["periodstart", "periodend"].includes(key.toLowerCase()) && typeof value === "string") {
    const dateParts = value.match(/^(\d{4})-(\d{2})-(\d{2})(?:$|T)/);
    if (dateParts) {
      const calendarDate = new Date(Date.UTC(Number(dateParts[1]), Number(dateParts[2]) - 1, Number(dateParts[3])));
      return escapeHtml(new Intl.DateTimeFormat("en-GB", {
        day: "2-digit", month: "short", year: "numeric", timeZone: "UTC"
      }).format(calendarDate));
    }
  }
  if (key.toLowerCase() === "generatedat") {
    const date = new Date(value);
    if (!Number.isNaN(date.getTime())) {
      const parts = new Intl.DateTimeFormat("en-GB", {
        day: "2-digit", month: "short", year: "numeric",
        hour: "2-digit", minute: "2-digit", hour12: true
      }).formatToParts(date).reduce((result, part) => ({ ...result, [part.type]: part.value }), {});
      return escapeHtml(`${parts.day} ${parts.month} ${parts.year}, ${parts.hour}:${parts.minute} ${String(parts.dayPeriod).toUpperCase()}`);
    }
  }
  return escapeHtml(formatValue(value));
}

function managementFields(resource, row) {
  const common = {
    zones: [
      ["name", "Zone name", "text"], ["code", "Zone code", "text"], ["region", "Region", "text"],
      ["latitude", "Latitude", "number"], ["longitude", "Longitude", "number"]
    ],
    customers: [
      ["customerNumber", "Customer number", "text"], ["fullName", "Full name", "text"],
      ["email", "Email", "email"], ["phone", "Phone", "tel"], ["address", "Address", "text"]
    ],
    meters: [
      ["customerId", "Customer ID", "number"], ["serialNumber", "Serial number", "text"],
      ["meterType", "Meter type", "text"], ["status", "Status", "select", ["Active", "Inactive", "Faulty"]],
      ["installedAt", "Installed date", "datetime-local"]
    ],
    users: [["fullName", "Full name", "text"]]
  }[resource] ?? [];
  const fields = common.map(([key, label, type, options]) => ({ key, label, type, options, value: row?.[key] ?? "" }));
  if (resource === "customers") fields.push({ key: "zoneId", label: "Zone ID", type: "hidden", value: row?.zoneId ?? document.getElementById("mdms-content")?.dataset.zoneId ?? "" });
  if (resource === "meters" && row?.installedAt) fields.find((field) => field.key === "installedAt").value = String(row.installedAt).slice(0, 16);
  if (resource === "meters" && !row) fields.find((field) => field.key === "installedAt").value = new Date().toISOString().slice(0, 16);
  return fields;
}

function openManagementDialog(root, resource, operation, row) {
  const fields = managementFields(resource, row);
  const dialog = document.createElement("dialog");
  dialog.className = "management-dialog";
  const formFields = fields.map((field) => {
    if (field.type === "hidden") return `<input type="hidden" name="${field.key}" value="${escapeHtml(field.value)}">`;
    const control = field.type === "select"
      ? `<select name="${field.key}" required>${field.options.map((option) => `<option value="${option}" ${String(field.value) === option ? "selected" : ""}>${option}</option>`).join("")}</select>`
      : `<input name="${field.key}" type="${field.type}" value="${escapeHtml(field.value)}" ${field.type === "number" ? 'step="any"' : ""} required>`;
    return `<label>${escapeHtml(field.label)}${control}</label>`;
  }).join("");
  dialog.innerHTML = `<form method="dialog" class="management-form"><div class="management-dialog-header"><h2>${operation === "create" ? "Add" : "Edit"} ${escapeHtml(resource.slice(0, -1))}</h2><button type="button" class="management-close" aria-label="Close">×</button></div><div class="management-fields">${formFields}</div><p class="management-error" role="alert"></p><div class="management-dialog-actions"><button type="button" class="btn btn-secondary management-cancel">Cancel</button><button type="submit" class="btn btn-primary">Save</button></div></form>`;
  document.body.appendChild(dialog);
  dialog.showModal();
  dialog.querySelector(".management-close").addEventListener("click", () => dialog.close());
  dialog.querySelector(".management-cancel").addEventListener("click", () => dialog.close());
  dialog.querySelector("form").addEventListener("submit", async (event) => {
    event.preventDefault();
    const body = {};
    fields.forEach((field) => {
      const control = dialog.querySelector(`[name="${field.key}"]`);
      if (!control) return;
      const value = control.value.trim();
      body[field.key] = field.type === "number" || field.key === "zoneId" ? (value === "" ? null : Number(value)) : value;
    });
    const error = dialog.querySelector(".management-error");
    const result = await submitManagementAction(root, resource, operation, row?.id, body, false);
    if (!result.succeeded) { error.textContent = result.error ?? "The change could not be saved."; return; }
    dialog.close();
    const next = new URL(window.location.href);
    next.searchParams.set("saved", "true");
    window.location.assign(next);
  });
  dialog.addEventListener("close", () => dialog.remove(), { once: true });
}

async function submitManagementAction(root, resource, operation, id, body, reload = true) {
  const error = root.querySelector(".management-message");
  try {
    const suffix = id === null || id === undefined ? "" : `/${encodeURIComponent(id)}`;
    const routeResource = resource.startsWith("settings-") ? resource : resource;
    const query = resource === "settings-zone" && root.dataset.zoneId ? `?zoneId=${encodeURIComponent(root.dataset.zoneId)}` : "";
    const response = await fetch(`/management/${encodeURIComponent(routeResource)}/${encodeURIComponent(operation)}${suffix}${query}`, {
      method: "POST", headers: {
        "Content-Type": "application/json",
        "RequestVerificationToken": document.getElementById("management-antiforgery")?.value ?? ""
      }, body: JSON.stringify(body)
    });
    const payload = await response.json().catch(() => ({}));
    if (!response.ok || !payload.succeeded) {
      const message = payload.error ?? `The request failed (${response.status}).`;
      if (error) error.textContent = message;
      return { succeeded: false, error: message };
    }
    if (reload) {
      const next = new URL(window.location.href);
      next.searchParams.set("saved", "true");
      window.location.assign(next);
    }
    return { succeeded: true };
  } catch {
    const message = "The request could not reach the application. Try again.";
    if (error) error.textContent = message;
    return { succeeded: false, error: message };
  }
}

function renderSettingsForm(root, data, resource) {
  if (!data || typeof data !== "object" || Array.isArray(data)) {
    root.innerHTML = '<div class="empty-state"><h2>Settings are unavailable</h2><p>The API did not return editable settings.</p></div>';
    return;
  }
  const title = resource === "settings-zone" ? "Zone settings" : "Enterprise settings";
  const form = document.createElement("section");
  form.className = "mdms-card settings-form-card";
  form.innerHTML = `<h2>${title}</h2><form class="settings-form"><div class="management-fields"></div><p class="management-message" role="status" aria-live="polite"></p><div class="management-dialog-actions"><button type="submit" class="btn btn-primary">Save settings</button></div></form>`;
  const fields = form.querySelector(".management-fields");
  const editable = Object.entries(data).filter(([key, value]) => key.toLowerCase() !== "zoneid" && ["number", "string", "boolean"].includes(typeof value));
  editable.forEach(([key, value]) => {
    const label = document.createElement("label");
    label.textContent = humanize(key);
    const input = document.createElement("input");
    input.name = key;
    if (typeof value === "boolean") { input.type = "checkbox"; input.checked = value; }
    else { input.type = typeof value === "number" ? "number" : "text"; input.value = String(value); if (typeof value === "number") input.step = "any"; }
    label.appendChild(input);
    fields.appendChild(label);
  });
  form.querySelector("form").addEventListener("submit", async (event) => {
    event.preventDefault();
    const body = {};
    editable.forEach(([key, value]) => {
      const input = fields.querySelector(`[name="${key}"]`);
      body[key] = typeof value === "boolean" ? input.checked : typeof value === "number" ? Number(input.value) : input.value.trim();
    });
    await submitManagementAction(root, resource, "update", null, body);
  });
  root.appendChild(form);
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
