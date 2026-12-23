(() => {
  const TYPE_COLORS = {
    SUMMIT: "#dc2626",
    HUT: "#d97706",
    SPRING: "#2563eb",
    JUNCTION: "#1f5c3e",
    SADDLE: "#1f5c3e",
    OTHER: "#475569"
  };

  const map = L.map("map", { zoomControl: true }).setView([43.55, 22.25], 9);
  const legend = document.querySelector(".map-legend");
  const narrow = window.matchMedia("(max-width: 900px)");
  legend.open = !narrow.matches;
  narrow.addEventListener("change", () => { legend.open = !narrow.matches; });
  const resize = new ResizeObserver(() => map.invalidateSize({ pan: false }));
  resize.observe(map.getContainer());

  L.tileLayer("https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png", {
    maxZoom: 18,
    attribution: "&copy; OpenStreetMap"
  }).addTo(map);

  const trailsLayer = L.layerGroup().addTo(map);
  const pointsLayer = L.layerGroup().addTo(map);
  const highlightLayer = L.layerGroup().addTo(map);
  const tempLayer = L.layerGroup().addTo(map);

  const pointMarkers = new Map();
  const pointsById = new Map();
  const trailsById = new Map();

  // DOM elementi
  const mountainSelect = document.getElementById("mountain-select");
  const searchInput = document.getElementById("search-input");
  const searchResults = document.getElementById("search-results");
  const btnNearestMode = document.getElementById("btn-nearest-mode");
  const mapBanner = document.getElementById("map-mode-banner");
  const mapBannerText = document.getElementById("map-mode-text");
  const btnCancelMapMode = document.getElementById("btn-cancel-map-mode");

  // Forma tačke
  const btnPickPointLoc = document.getElementById("btn-pick-point-loc");
  const pointForm = document.getElementById("point-form");
  const ptId = document.getElementById("pt-id");
  const ptTitle = document.getElementById("point-form-title");
  const ptName = document.getElementById("pt-name");
  const ptType = document.getElementById("pt-type");
  const ptElevation = document.getElementById("pt-elevation");
  const ptMountain = document.getElementById("pt-mountain");
  const ptLat = document.getElementById("pt-lat");
  const ptLon = document.getElementById("pt-lon");
  const btnPtDelete = document.getElementById("btn-pt-delete");
  const btnPtReset = document.getElementById("btn-pt-reset");

  // Forma staze
  const trailForm = document.getElementById("trail-form");
  const trId = document.getElementById("tr-id");
  const trTitle = document.getElementById("trail-form-title");
  const trFrom = document.getElementById("tr-from");
  const trTo = document.getElementById("tr-to");
  const trDistance = document.getElementById("tr-distance");
  const trDuration = document.getElementById("tr-duration");
  const trDifficulty = document.getElementById("tr-difficulty");
  const trStatus = document.getElementById("tr-status");
  const btnTrDelete = document.getElementById("btn-tr-delete");
  const btnTrReset = document.getElementById("btn-tr-reset");

  const closedTrailsList = document.getElementById("closed-trails-list");

  function setMapMode(mode) {
    TG.state.mapMode = mode;
    btnNearestMode.classList.toggle("active", mode === "nearest");
    btnPickPointLoc.classList.toggle("active", mode === "pick-point");

    if (mode === "nearest") {
      mapBannerText.textContent = "Klikni bilo gde na mapu da pronađeš najbližu planinarsku tačku.";
      mapBanner.classList.remove("hidden");
    } else if (mode === "pick-point") {
      mapBannerText.textContent = "Klikni na mapu da popuniš koordinate nove tačke.";
      mapBanner.classList.remove("hidden");
    } else {
      mapBanner.classList.add("hidden");
    }
  }

  function updateMountainDropdown(points) {
    const set = new Set(TG.state.allMountains);
    for (const p of points) {
      if (p.mountain) set.add(p.mountain);
    }
    TG.state.allMountains = Array.from(set).sort((a, b) => a.localeCompare(b, "sr"));

    const current = TG.state.selectedMountain;
    mountainSelect.innerHTML = `<option value="">Sve planine</option>`;
    for (const m of TG.state.allMountains) {
      const opt = document.createElement("option");
      opt.value = m;
      opt.textContent = m;
      mountainSelect.appendChild(opt);
    }
    mountainSelect.value = current;
  }

  function renderNetwork(fit = false) {
    trailsLayer.clearLayers();
    pointsLayer.clearLayers();
    pointMarkers.clear();
    pointsById.clear();
    trailsById.clear();

    for (const p of TG.state.points) {
      pointsById.set(p.id, p);
    }

    // Staze
    for (const t of TG.state.trails) {
      trailsById.set(t.id, t);
      const a = pointsById.get(t.fromId);
      const b = pointsById.get(t.toId);
      if (!a || !b) continue;

      const isClosed = t.status === "CLOSED";
      const line = L.polyline(
        [
          [a.lat, a.lon],
          [b.lat, b.lon]
        ],
        {
          color: isClosed ? "#dc2626" : "#1f5c3e",
          weight: isClosed ? 4 : 3.5,
          opacity: isClosed ? 0.9 : 0.78,
          dashArray: isClosed ? "8, 8" : null
        }
      );

      const toggleLabel = isClosed ? "Otvori stazu" : "Zatvori (odron)";
      const toggleBtnClass = isClosed ? "btn-primary" : "btn-danger";
      line.bindPopup(`
        <div class="popup-title">${TG.ui.escapeHtml(a.name)} ↔ ${TG.ui.escapeHtml(b.name)}</div>
        <div class="popup-meta">
          ${t.distance} km · ${TG.ui.formatDuration(t.durationMin)} · Težina ${t.difficulty}/5 ·
          <strong>${isClosed ? "ZATVORENO" : "OTVORENO"}</strong>
        </div>
        <div class="popup-actions">
          <button class="btn btn-sm ${toggleBtnClass}" data-map-action="toggle-trail" data-id="${TG.ui.escapeHtml(t.id)}">${toggleLabel}</button>
          <button class="btn btn-sm btn-outline" data-map-action="edit-trail" data-id="${TG.ui.escapeHtml(t.id)}">Izmeni</button>
        </div>
      `);

      line.addTo(trailsLayer);
    }

    // Tačke
    const coords = [];
    for (const p of TG.state.points) {
      coords.push([p.lat, p.lon]);
      const color = TYPE_COLORS[p.type] || TYPE_COLORS.OTHER;

      const marker = L.circleMarker([p.lat, p.lon], {
        radius: p.type === "SUMMIT" ? 8 : 6.5,
        fillColor: color,
        color: "#ffffff",
        weight: 2,
        fillOpacity: 0.95
      });

      marker.bindTooltip(`${TG.ui.escapeHtml(p.name)} (${p.elevation}m)`, { direction: "top", offset: [0, -6] });
      marker.bindPopup(`
        <div class="popup-title">${TG.ui.escapeHtml(p.name)}</div>
        <div class="popup-meta">${TG.ui.typeLabel(p.type)} · ${p.elevation} m · ${TG.ui.escapeHtml(p.mountain)}</div>
        <div class="popup-actions">
          <button class="btn btn-sm btn-primary" data-map-action="set-from" data-id="${TG.ui.escapeHtml(p.id)}">Početak</button>
          <button class="btn btn-sm btn-accent" data-map-action="set-to" data-id="${TG.ui.escapeHtml(p.id)}">Cilj</button>
          <button class="btn btn-sm btn-outline" data-map-action="edit-point" data-id="${TG.ui.escapeHtml(p.id)}">Izmeni</button>
        </div>
      `);

      marker.addTo(pointsLayer);
      pointMarkers.set(p.id, marker);
    }

    if (fit && coords.length > 0) {
      map.fitBounds(coords, { padding: [36, 36], maxZoom: 13 });
    }

    TG.ui.fillPointSelect(trFrom, TG.state.points);
    TG.ui.fillPointSelect(trTo, TG.state.points);
    renderClosedTrails();
  }

  function renderClosedTrails() {
    const closed = TG.state.trails.filter((t) => t.status === "CLOSED");
    if (closed.length === 0) {
      closedTrailsList.innerHTML = `<p class="muted">Trenutno nema zatvorenih staza. Sve staze su prohodne.</p>`;
      return;
    }

    closedTrailsList.innerHTML = closed
      .map((t) => {
        const a = pointsById.get(t.fromId)?.name || t.fromId;
        const b = pointsById.get(t.toId)?.name || t.toId;
        return `
          <div class="trail-card">
            <div class="route-card-top">
              <span class="route-card-title">${TG.ui.escapeHtml(a)} ↔ ${TG.ui.escapeHtml(b)}</span>
              <span class="badge badge-danger">ODRON</span>
            </div>
            <div class="route-card-meta">
              <span>${t.distance} km · ${TG.ui.formatDuration(t.durationMin)} · Težina ${t.difficulty}/5</span>
            </div>
            <div class="actions-row mt-sm">
              <button class="btn btn-sm btn-primary" data-reopen-trail="${TG.ui.escapeHtml(t.id)}">Ponovo otvori stazu</button>
            </div>
          </div>
        `;
      })
      .join("");
  }

  async function toggleTrailStatus(trailId) {
    const trail = trailsById.get(trailId);
    if (!trail) return;
    const nextStatus = trail.status === "CLOSED" ? "OPEN" : "CLOSED";

    try {
      const res = await TG.api.setTrailStatus(trailId, nextStatus);
      map.closePopup();
      await loadNetwork(false);
      TG.events.emit("routes-changed");

      const affected = (res.affectedRoutes || []).filter(Boolean);
      if (nextStatus === "CLOSED" && affected.length > 0) {
        const names = affected.map((r) => r.name).join(", ");
        TG.ui.toast(`Staza zatvorena. Pogođene rute (${affected.length}): ${names}`, "warning", 5500);
      } else {
        TG.ui.toast(
          nextStatus === "CLOSED" ? "Staza označena kao zatvorena (odron)." : "Staza je ponovo otvorena.",
          "success"
        );
      }
    } catch (err) {
      TG.ui.toast(err.message, "error");
    }
  }

  async function loadNetwork(fit = false) {
    try {
      const data = await TG.api.getNetwork(TG.state.selectedMountain);
      TG.state.points = data.points || [];
      TG.state.trails = data.trails || [];
      updateMountainDropdown(TG.state.points);
      renderNetwork(fit);
      TG.events.emit("network-loaded", data);
    } catch (err) {
      TG.ui.toast(`Neuspelo učitavanje mreže: ${err.message}`, "error");
    }
  }

  function highlightPath(points) {
    highlightLayer.clearLayers();
    if (!points || points.length < 2) return;

    const latlngs = points.map((p) => [p.lat, p.lon]);
    L.polyline(latlngs, {
      color: "#f59e0b",
      weight: 6.5,
      opacity: 0.95
    }).addTo(highlightLayer);

    points.forEach((p, idx) => {
      const isEnd = idx === 0 || idx === points.length - 1;
      L.circleMarker([p.lat, p.lon], {
        radius: isEnd ? 9 : 6,
        fillColor: idx === 0 ? "#16a34a" : idx === points.length - 1 ? "#ea580c" : "#f59e0b",
        color: "#ffffff",
        weight: 2.5,
        fillOpacity: 1
      })
        .bindTooltip(`${idx + 1}. ${TG.ui.escapeHtml(p.name)}`)
        .addTo(highlightLayer);
    });

    map.fitBounds(latlngs, { padding: [48, 48], maxZoom: 14 });
  }

  function clearHighlight() {
    highlightLayer.clearLayers();
    tempLayer.clearLayers();
  }

  function focusPoint(pointId) {
    const p = pointsById.get(pointId);
    const marker = pointMarkers.get(pointId);
    if (!p) return;
    map.setView([p.lat, p.lon], 13);
    marker?.openPopup();
  }

  // ==================== FORME ZA TAČKE I STAZE ====================

  function resetPointForm() {
    ptId.value = "";
    ptTitle.textContent = "Nova tačka";
    pointForm.reset();
    ptElevation.value = "1000";
    ptLat.readOnly = false;
    ptLon.readOnly = false;
    btnPtDelete.classList.add("hidden");
  }

  function loadPointIntoForm(pointId) {
    const p = pointsById.get(pointId);
    if (!p) return;
    ptId.value = p.id;
    ptTitle.textContent = `Izmena: ${p.name}`;
    ptName.value = p.name;
    ptType.value = p.type;
    ptElevation.value = p.elevation;
    ptMountain.value = p.mountain;
    ptLat.value = p.lat;
    ptLon.value = p.lon;
    ptLat.readOnly = true;
    ptLon.readOnly = true;
    btnPtDelete.classList.remove("hidden");

    TG.ui.switchTab("network");
    TG.ui.switchNetworkSub("points");
  }

  function resetTrailForm() {
    trId.value = "";
    trTitle.textContent = "Nova staza";
    trailForm.reset();
    trDifficulty.value = "3";
    trStatus.value = "OPEN";
    trFrom.disabled = false;
    trTo.disabled = false;
    btnTrDelete.classList.add("hidden");
  }

  function loadTrailIntoForm(trailId) {
    const t = trailsById.get(trailId);
    if (!t) return;
    trId.value = t.id;
    trTitle.textContent = "Izmena staze";
    trFrom.value = t.fromId;
    trTo.value = t.toId;
    trDistance.value = t.distance;
    trDuration.value = t.durationMin;
    trDifficulty.value = String(t.difficulty);
    trStatus.value = t.status;
    trFrom.disabled = true;
    trTo.disabled = true;
    btnTrDelete.classList.remove("hidden");

    TG.ui.switchTab("network");
    TG.ui.switchNetworkSub("trails");
  }

  pointForm.addEventListener("submit", async (e) => {
    e.preventDefault();
    const id = ptId.value.trim();
    const payload = {
      name: ptName.value.trim(),
      type: ptType.value,
      mountain: ptMountain.value.trim(),
      elevation: Number(ptElevation.value),
      lat: Number(ptLat.value),
      lon: Number(ptLon.value)
    };

    try {
      if (id) {
        await TG.api.updatePoint(id, payload);
        TG.ui.toast("Tačka je ažurirana.", "success");
      } else {
        await TG.api.createPoint(payload);
        TG.ui.toast("Nova tačka je dodata u mrežu.", "success");
      }
      resetPointForm();
      tempLayer.clearLayers();
      await loadNetwork(false);
    } catch (err) {
      TG.ui.toast(err.message, "error");
    }
  });

  btnPtDelete.addEventListener("click", async () => {
    const id = ptId.value.trim();
    if (!id || !confirm("Obrisati ovu tačku i sve staze koje vode do nje?")) return;
    try {
      await TG.api.deletePoint(id);
      TG.ui.toast("Tačka je obrisana.", "success");
      resetPointForm();
      await loadNetwork(false);
    } catch (err) {
      TG.ui.toast(err.message, "error");
    }
  });

  btnPtReset.addEventListener("click", resetPointForm);

  trailForm.addEventListener("submit", async (e) => {
    e.preventDefault();
    const id = trId.value.trim();
    const distance = trDistance.value ? Number(trDistance.value) : null;
    const durationMin = trDuration.value ? Number(trDuration.value) : null;

    try {
      if (id) {
        await TG.api.updateTrail(id, {
          difficulty: Number(trDifficulty.value),
          status: trStatus.value,
          distance,
          durationMin
        });
        TG.ui.toast("Staza je ažurirana.", "success");
      } else {
        await TG.api.createTrail({
          fromId: trFrom.value,
          toId: trTo.value,
          difficulty: Number(trDifficulty.value),
          status: trStatus.value,
          distance,
          durationMin
        });
        TG.ui.toast("Nova staza je dodata.", "success");
      }
      resetTrailForm();
      await loadNetwork(false);
      TG.events.emit("routes-changed");
    } catch (err) {
      TG.ui.toast(err.message, "error");
    }
  });

  btnTrDelete.addEventListener("click", async () => {
    const id = trId.value.trim();
    if (!id || !confirm("Obrisati ovu stazu?")) return;
    try {
      await TG.api.deleteTrail(id);
      TG.ui.toast("Staza je obrisana.", "success");
      resetTrailForm();
      await loadNetwork(false);
    } catch (err) {
      TG.ui.toast(err.message, "error");
    }
  });

  btnTrReset.addEventListener("click", resetTrailForm);

  closedTrailsList.addEventListener("click", (e) => {
    const btn = e.target.closest("[data-reopen-trail]");
    if (btn) toggleTrailStatus(btn.dataset.reopenTrail);
  });

  // ==================== INTERAKCIJA SA MAPOM I PRETRAGOM ====================

  document.getElementById("map").addEventListener("click", (e) => {
    const btn = e.target.closest("[data-map-action]");
    if (!btn) return;
    const { mapAction, id } = btn.dataset;

    if (mapAction === "set-from") {
      TG.planner?.setFrom(id);
      map.closePopup();
    } else if (mapAction === "set-to") {
      TG.planner?.setTo(id);
      map.closePopup();
    } else if (mapAction === "edit-point") {
      loadPointIntoForm(id);
      map.closePopup();
    } else if (mapAction === "edit-trail") {
      loadTrailIntoForm(id);
      map.closePopup();
    } else if (mapAction === "toggle-trail") {
      toggleTrailStatus(id);
    }
  });

  map.on("click", async (e) => {
    const { lat, lng } = e.latlng;
    if (TG.state.mapMode === "pick-point") {
      ptLat.readOnly = false;
      ptLon.readOnly = false;
      ptLat.value = lat.toFixed(6);
      ptLon.value = lng.toFixed(6);
      tempLayer.clearLayers();
      L.marker([lat, lng]).addTo(tempLayer);
      setMapMode(null);
      TG.ui.toast("Koordinate su popunjene u formi.", "success");
    } else if (TG.state.mapMode === "nearest") {
      try {
        const nearest = await TG.api.nearestPoint(lat, lng);
        tempLayer.clearLayers();
        L.polyline(
          [
            [lat, lng],
            [nearest.lat, nearest.lon]
          ],
          { color: "#2563eb", weight: 3, dashArray: "5, 6" }
        ).addTo(tempLayer);
        setMapMode(null);

        if (TG.state.selectedMountain && nearest.mountain !== TG.state.selectedMountain) {
          TG.state.selectedMountain = "";
          mountainSelect.value = "";
          await loadNetwork(false);
        }
        focusPoint(nearest.id);
        TG.ui.toast(`Najbliža tačka: ${nearest.name} (${nearest.distanceMeters} m)`, "success");
      } catch (err) {
        TG.ui.toast(err.message, "error");
      }
    }
  });

  btnNearestMode.addEventListener("click", () => {
    setMapMode(TG.state.mapMode === "nearest" ? null : "nearest");
  });

  btnPickPointLoc.addEventListener("click", () => {
    resetPointForm();
    setMapMode(TG.state.mapMode === "pick-point" ? null : "pick-point");
  });

  btnCancelMapMode.addEventListener("click", () => setMapMode(null));

  mountainSelect.addEventListener("change", async () => {
    TG.state.selectedMountain = mountainSelect.value;
    clearHighlight();
    await loadNetwork(true);
    TG.events.emit("routes-changed");
  });

  // Pretraga tačaka sa debounce-om
  let searchTimer = null;
  searchInput.addEventListener("input", () => {
    clearTimeout(searchTimer);
    const q = searchInput.value.trim();
    if (!q) {
      searchResults.classList.add("hidden");
      searchResults.innerHTML = "";
      return;
    }

    searchTimer = setTimeout(async () => {
      try {
        const items = await TG.api.searchPoints(q);
        if (items.length === 0) {
          searchResults.innerHTML = `<div class="search-item muted">Nema pronađenih tačaka</div>`;
        } else {
          searchResults.innerHTML = items
            .map(
              (p) => `
              <div class="search-item" data-search-id="${TG.ui.escapeHtml(p.id)}" data-mountain="${TG.ui.escapeHtml(p.mountain)}">
                <div>
                  <strong>${TG.ui.escapeHtml(p.name)}</strong>
                  <div class="muted">${TG.ui.typeLabel(p.type)} · ${TG.ui.escapeHtml(p.mountain)}</div>
                </div>
                <span class="badge badge-primary">${p.elevation}m</span>
              </div>
            `
            )
            .join("");
        }
        searchResults.classList.remove("hidden");
      } catch (err) {
        TG.ui.toast(err.message, "error");
      }
    }, 220);
  });

  searchResults.addEventListener("click", async (e) => {
    const item = e.target.closest("[data-search-id]");
    if (!item) return;
    const id = item.dataset.searchId;
    const mountain = item.dataset.mountain;
    searchResults.classList.add("hidden");
    searchInput.value = "";

    if (TG.state.selectedMountain && TG.state.selectedMountain !== mountain) {
      TG.state.selectedMountain = "";
      mountainSelect.value = "";
      await loadNetwork(false);
    }
    focusPoint(id);
  });

  document.addEventListener("click", (e) => {
    if (!e.target.closest(".search-box")) {
      searchResults.classList.add("hidden");
    }
  });

  TG.map = {
    loadNetwork,
    highlightPath,
    clearHighlight,
    focusPoint,
    setMapMode
  };

  document.addEventListener("DOMContentLoaded", () => loadNetwork(true));
})();