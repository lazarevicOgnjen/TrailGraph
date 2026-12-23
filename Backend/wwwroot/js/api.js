window.TG = window.TG || {};

TG.state = {
  points: [],
  trails: [],
  allMountains: [],
  selectedMountain: "",
  currentUser: null,
  lastPlan: null,
  activeRouteId: null,
  mapMode: null // null | "nearest" | "pick-point"
};

TG.events = {
  emit(name, detail) {
    document.dispatchEvent(new CustomEvent(`tg:${name}`, { detail }));
  },
  on(name, handler) {
    document.addEventListener(`tg:${name}`, (e) => handler(e.detail));
  }
};

TG.api = {
  async request(url, options = {}) {
    const config = {
      headers: { "Content-Type": "application/json", ...(options.headers || {}) },
      ...options
    };
    if (config.body && typeof config.body !== "string") {
      config.body = JSON.stringify(config.body);
    }

    const res = await fetch(url, config);
    if (res.status === 204) return null;

    const text = await res.text();
    let data = null;
    try {
      data = text ? JSON.parse(text) : null;
    } catch {
      data = { error: text };
    }

    if (!res.ok) {
      if (res.status === 401 && url.startsWith("/api/routes")) TG.events.emit("session-expired");
      const error = new Error(data?.error || `Greška servera (${res.status})`);
      error.status = res.status;
      throw error;
    }
    return data;
  },

  // Mreža i tačke
  getNetwork(mountain) {
    const q = mountain ? `?mountain=${encodeURIComponent(mountain)}` : "";
    return this.request(`/api/network${q}`);
  },
  searchPoints(q) {
    return this.request(`/api/points/search?q=${encodeURIComponent(q)}`);
  },
  nearestPoint(lat, lon) {
    return this.request(`/api/points/nearest?lat=${encodeURIComponent(lat)}&lon=${encodeURIComponent(lon)}`);
  },
  createPoint(body) {
    return this.request("/api/points", { method: "POST", body });
  },
  updatePoint(id, body) {
    return this.request(`/api/points/${encodeURIComponent(id)}`, { method: "PUT", body });
  },
  deletePoint(id) {
    return this.request(`/api/points/${encodeURIComponent(id)}`, { method: "DELETE" });
  },

  // Staze i odroni
  createTrail(body) {
    return this.request("/api/trails", { method: "POST", body });
  },
  updateTrail(id, body) {
    return this.request(`/api/trails/${encodeURIComponent(id)}`, { method: "PUT", body });
  },
  setTrailStatus(id, status) {
    return this.request(`/api/trails/${encodeURIComponent(id)}/status`, {
      method: "PATCH",
      body: { status }
    });
  },
  deleteTrail(id) {
    return this.request(`/api/trails/${encodeURIComponent(id)}`, { method: "DELETE" });
  },

  // Planiranje (GDS Dijkstra & kružne ture)
  planPath(body) {
    return this.request("/api/plan/path", { method: "POST", body });
  },
  planCircular(body) {
    return this.request("/api/plan/circular", { method: "POST", body });
  },

  // Korisnici
  getUsers() {
    return this.request("/api/users");
  },
  register(body) {
    return this.request("/api/users", { method: "POST", body });
  },
  login(username, password) {
    return this.request("/api/users/login", { method: "POST", body: { username, password } });
  },
  session() {
    return this.request("/api/users/session");
  },
  logout() {
    return this.request("/api/users/logout", { method: "POST" });
  },

  // Rute i ocene
  getRoutes({ mountain, userId, sort } = {}) {
    const params = new URLSearchParams();
    if (mountain) params.set("mountain", mountain);
    if (userId) params.set("userId", userId);
    if (sort) params.set("sort", sort);
    const qs = params.toString();
    return this.request(`/api/routes${qs ? `?${qs}` : ""}`);
  },
  getRecommendations(userId) {
    const q = userId ? `?userId=${encodeURIComponent(userId)}` : "";
    return this.request(`/api/routes/recommendations${q}`);
  },
  getRoute(id) {
    return this.request(`/api/routes/${encodeURIComponent(id)}`);
  },
  createRoute(body) {
    return this.request("/api/routes", { method: "POST", body });
  },
  updateRoute(id, body) {
    return this.request(`/api/routes/${encodeURIComponent(id)}`, { method: "PUT", body });
  },
  deleteRoute(id) {
    return this.request(`/api/routes/${encodeURIComponent(id)}`, { method: "DELETE" });
  },
  rateRoute(id, body) {
    return this.request(`/api/routes/${encodeURIComponent(id)}/ratings`, { method: "POST", body });
  },
  deleteRating(routeId, userId) {
    return this.request(`/api/routes/${encodeURIComponent(routeId)}/ratings/${encodeURIComponent(userId)}`, {
      method: "DELETE"
    });
  }
};

TG.ui = {
  escapeHtml(str) {
    return String(str ?? "")
      .replace(/&/g, "&amp;")
      .replace(/</g, "&lt;")
      .replace(/>/g, "&gt;")
      .replace(/"/g, "&quot;")
      .replace(/'/g, "&#39;");
  },

  formatDuration(min) {
    const total = Number(min) || 0;
    const h = Math.floor(total / 60);
    const m = total % 60;
    return h > 0 ? `${h}h ${m}min` : `${m}min`;
  },

  typeLabel(type) {
    const labels = {
      SUMMIT: "Vrh",
      HUT: "Dom",
      SPRING: "Izvor",
      JUNCTION: "Raskrsnica",
      SADDLE: "Prevoj",
      OTHER: "Tačka"
    };
    return labels[type] || type;
  },

  toast(message, type = "info", duration = 3600) {
    const container = document.getElementById("toast-container");
    if (!container) return;
    const el = document.createElement("div");
    el.className = `toast ${type !== "info" ? `toast-${type}` : ""}`.trim();
    el.textContent = message;
    container.appendChild(el);
    setTimeout(() => {
      el.remove();
    }, duration);
  },

  openModal(id) {
    const modal = document.getElementById(id);
    if (modal) modal.classList.remove("hidden");
  },

  closeModal(id) {
    const modal = document.getElementById(id);
    if (modal) modal.classList.add("hidden");
  },

  switchTab(tabName) {
    document.querySelectorAll(".tabs .tab").forEach((btn) => {
      btn.classList.toggle("active", btn.dataset.tab === tabName);
    });
    document.querySelectorAll(".tab-panel").forEach((panel) => {
      panel.classList.toggle(
        "active",
        panel.id === `tab-${tabName}` || panel.dataset.tab === tabName
      );
    });
  },

  switchNetworkSub(subName) {
    const container = document.getElementById("tab-network");
    if (!container) return;

    container.querySelectorAll(".seg-btn").forEach((btn) => {
      const val = btn.dataset.sub || btn.dataset.netSub || btn.dataset.panel;
      btn.classList.toggle("active", val === subName);
    });
    container.querySelectorAll(".sub-panel").forEach((panel) => {
      const match =
        panel.id === `sub-${subName}` ||
        panel.id === `net-${subName}` ||
        panel.id === `network-${subName}` ||
        panel.id === subName ||
        panel.dataset.sub === subName;
      panel.classList.toggle("active", match);
    });
  },

  fillPointSelect(selectEl, points, { placeholder = null, keepValue = true } = {}) {
    if (!selectEl) return;
    const prevValue = keepValue ? selectEl.value : "";

    selectEl.innerHTML = "";
    if (placeholder) {
      const ph = document.createElement("option");
      ph.value = "";
      ph.textContent = placeholder;
      selectEl.appendChild(ph);
    }

    for (const p of points || []) {
      const opt = document.createElement("option");
      opt.value = p.id;
      opt.textContent = `${p.name} (${p.elevation}m · ${p.mountain})`;
      selectEl.appendChild(opt);
    }

    if (keepValue && prevValue && Array.from(selectEl.options).some((o) => o.value === prevValue)) {
      selectEl.value = prevValue;
    } else if (placeholder) {
      selectEl.value = "";
    }
  }
};

document.addEventListener("DOMContentLoaded", () => {
  // Glavni tabovi
  document.querySelectorAll(".tabs .tab").forEach((btn) => {
    btn.addEventListener("click", () => {
      if (btn.dataset.tab) TG.ui.switchTab(btn.dataset.tab);
    });
  });

  // Pod-tabovi u tabu "Mreža"
  document.querySelectorAll("#tab-network .seg-btn").forEach((btn) => {
    btn.addEventListener("click", () => {
      const sub = btn.dataset.sub || btn.dataset.netSub || btn.dataset.panel;
      if (sub) TG.ui.switchNetworkSub(sub);
    });
  });

  // Zatvaranje modala klikom na pozadinu ili dugme za zatvaranje
  document.addEventListener("click", (e) => {
    const closeBtn = e.target.closest("[data-close-modal], .modal .btn-icon, .modal-backdrop");
    if (!closeBtn) return;
    const targetId = closeBtn.dataset.closeModal;
    if (targetId) {
      TG.ui.closeModal(targetId);
    } else {
      closeBtn.closest(".modal")?.classList.add("hidden");
    }
  });

  document.addEventListener("keydown", (e) => {
    if (e.key === "Escape") {
      document.querySelectorAll(".modal:not(.hidden)").forEach((m) => m.classList.add("hidden"));
    }
  });
});