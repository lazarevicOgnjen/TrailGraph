(() => {
  let planMode = "path"; // "path" | "circular"

  let planVersion = 0;
  let autoRecalculate = false;
  let previous = null;
  const modeBtns = document.querySelectorAll("#plan-mode-switch .seg-btn");
  const form = document.getElementById("planner-form");
  const fromSelect = document.getElementById("plan-from");
  const toSelect = document.getElementById("plan-to");
  const toLabel = document.getElementById("plan-to-label");
  const toHint = document.getElementById("plan-to-hint");
  const waypointsWrap = document.getElementById("plan-waypoints-wrap");
  const waypointsList = document.getElementById("plan-waypoints-list");
  const btnAddWaypoint = document.getElementById("btn-add-waypoint");
  const criteriaSelect = document.getElementById("plan-criteria");
  const maxDiffSelect = document.getElementById("plan-max-diff");
  const btnClear = document.getElementById("btn-plan-clear");
  const btnCalculate = form.querySelector('button[type="submit"]');
  const planStatus = document.getElementById("plan-status");
  const easyHint = document.getElementById("plan-easy-hint");

  const resultCard = document.getElementById("plan-result");
  const resultBadge = document.getElementById("plan-result-badge");
  const resDistance = document.getElementById("res-distance");
  const resDuration = document.getElementById("res-duration");
  const resElevation = document.getElementById("res-elevation");
  const resDifficulty = document.getElementById("res-difficulty");
  const resPointsList = document.getElementById("res-points-list");
  const btnOpenPublish = document.getElementById("btn-open-publish");

  const CRITERIA_LABELS = {
    FASTEST: "Najbrža",
    SHORTEST: "Najkraća",
    EASIEST: "Najlakša"
  };

  toSelect.required = true;

  function populateSelects() {
    const pts = TG.state.points;
    TG.ui.fillPointSelect(fromSelect, pts, {
      placeholder: "— Izaberi početnu tačku —"
    });
    TG.ui.fillPointSelect(toSelect, pts, {
      placeholder:
        planMode === "circular"
          ? "Automatska kružna tura (opciono)"
          : "— Izaberi ciljnu tačku —"
    });

    waypointsList.querySelectorAll("select").forEach((sel) => {
      TG.ui.fillPointSelect(sel, pts, {
        placeholder: "— Izaberi usputnu tačku —"
      });
    });
  }

  function setPlanMode(mode) {
    invalidate();
    planMode = mode;
    modeBtns.forEach((b) => b.classList.toggle("active", b.dataset.mode === mode));

    const isCircular = mode === "circular";
    waypointsWrap.classList.toggle("hidden", isCircular);
    toHint.classList.toggle("hidden", !isCircular);
    toLabel.textContent = isCircular ? "Kroz tačku / cilj (opciono)" : "Ciljna tačka";
    toSelect.required = !isCircular;
    populateSelects();
    if (isCircular) toSelect.value = "";
  }

  function addWaypointRow(selectedId = "") {
    invalidate();
    const row = document.createElement("div");
    row.className = "waypoint-row";

    const sel = document.createElement("select");
    sel.className = "input";
    TG.ui.fillPointSelect(sel, TG.state.points, {
      placeholder: "— Izaberi usputnu tačku —",
      keepValue: false
    });
    if (selectedId) sel.value = selectedId;

    const removeBtn = document.createElement("button");
    removeBtn.type = "button";
    removeBtn.className = "btn btn-sm btn-outline";
    removeBtn.textContent = "✕";
    removeBtn.title = "Ukloni usputnu tačku";
    removeBtn.addEventListener("click", () => {
      row.remove();
      invalidate();
    });

    row.append(sel, removeBtn);
    waypointsList.appendChild(row);
  }

  function renderPlanResult(data) {
    TG.state.lastPlan = data;
    resultBadge.textContent = `${planMode === "circular" ? "Kružna · " : ""}${CRITERIA_LABELS[data.criteria] || data.criteria}`;
    resDistance.textContent = `${data.totalDistance} km`;
    resDuration.textContent = TG.ui.formatDuration(data.totalDurationMin);
    resElevation.textContent = `+${data.elevationGain} m`;
    resDifficulty.textContent = `${data.maxDifficulty} / 5`;

    resPointsList.innerHTML = (data.points || [])
      .map(
        (p) => `
        <li>
          <strong>${TG.ui.escapeHtml(p.name)}</strong>
          <span class="muted">(${p.elevation}m · ${TG.ui.typeLabel(p.type)})</span>
        </li>
      `
      )
      .join("");

    resultCard.classList.remove("hidden");
    TG.map.highlightPath(data.points);
  }

  function setStatus(message) {
    planStatus.textContent = message;
    planStatus.hidden = !message;
  }

  function comparePlan(data, limit) {
    // Ista kružna tura može da se obiđe i u suprotnom smeru.
    const ids = data.pointIds;
    const same = previous && ids.length === previous.ids.length &&
      (ids.every((id, i) => id === previous.ids[i]) ||
       (planMode === "circular" && ids.every((id, i) => id === previous.ids[ids.length - 1 - i])));
    let message = "";
    if (same && previous.criteria !== data.criteria) {
      message = "Ista ruta je optimalna i po novom kriterijumu.";
    } else if (same && previous.limit !== limit) {
      message = limit === null
        ? "I bez ograničenja ova ruta ostaje optimalna."
        : `Ruta ostaje ista. Najteža deonica ima težinu ${data.maxDifficulty}, a dozvoljeno je do ${limit}.`;
    }
    previous = { ids, criteria: data.criteria, limit };
    setStatus(message);
  }

  function clearResult() {
    planVersion++;
    if (TG.state.lastPlan) TG.map.clearHighlight();
    TG.state.lastPlan = null;
    resultCard.classList.add("hidden");
    btnCalculate.disabled = false;
    setStatus("");
  }

  function invalidate() {
    autoRecalculate = false;
    previous = null;
    clearResult();
  }

  function clearPlan() {
    invalidate();
    waypointsList.innerHTML = "";
    form.reset();
    fromSelect.value = "";
    toSelect.value = "";
    criteriaSelect.value = "FASTEST";
    maxDiffSelect.value = "";
    easyHint.classList.add("hidden");
  }

  modeBtns.forEach((btn) => {
    btn.addEventListener("click", () => setPlanMode(btn.dataset.mode));
  });

  btnAddWaypoint.addEventListener("click", () => addWaypointRow());
  btnClear.addEventListener("click", clearPlan);

  form.addEventListener("change", (e) => {
    if (e.target !== criteriaSelect && e.target !== maxDiffSelect) {
      invalidate();
      return;
    }
    easyHint.classList.toggle("hidden", criteriaSelect.value !== "EASIEST");
    if (autoRecalculate) form.requestSubmit();
  });
  form.addEventListener("submit", async (e) => {
    e.preventDefault();
    clearResult();
    const version = planVersion;
    if (!fromSelect.value) {
      TG.ui.toast("Izaberi početnu tačku.", "warning");
      return;
    }
    if (planMode === "path" && !toSelect.value) {
      TG.ui.toast("Izaberi ciljnu tačku.", "warning");
      return;
    }

    const criteria = criteriaSelect.value;
    const maxDifficulty = maxDiffSelect.value ? Number(maxDiffSelect.value) : null;
    autoRecalculate = true;
    btnCalculate.disabled = true;
    setStatus("Računam rutu…");

    try {
      let data;
      if (planMode === "path") {
        const mids = Array.from(waypointsList.querySelectorAll("select")).map((s) => s.value);
        const waypointIds = [fromSelect.value, ...mids, toSelect.value].filter(Boolean);
        data = await TG.api.planPath({ waypointIds, criteria, maxDifficulty });
      } else {
        data = await TG.api.planCircular({
          startPointId: fromSelect.value,
          viaPointId: toSelect.value || null,
          criteria,
          maxDifficulty
        });
      }
      if (version !== planVersion) return;
      comparePlan(data, maxDifficulty);
      renderPlanResult(data);
    } catch (err) {
      if (version !== planVersion) return;
      setStatus(err.status === 422 && maxDifficulty !== null
        ? `Nema rute uz maksimalnu težinu ${maxDifficulty}. Pokušaj sa višom granicom ili promeni tačke.`
        : err.message);
    } finally {
      if (version === planVersion) btnCalculate.disabled = false;
    }
  });

  btnOpenPublish.addEventListener("click", () => {
    if (!TG.state.lastPlan) return;
    if (!TG.state.currentUser) {
      TG.ui.toast("Prijavi se da bi objavio rutu.", "warning");
      TG.ui.openModal("auth-modal");
      return;
    }
    TG.routes?.openPublishModal(TG.state.lastPlan);
  });

  TG.events.on("network-loaded", () => {
    invalidate();
    populateSelects();
  });

  TG.planner = {
    setFrom(pointId) {
      invalidate();
      TG.ui.switchTab("planner");
      fromSelect.value = pointId;
      TG.ui.toast("Postavljena početna tačka.", "success", 2000);
    },
    setTo(pointId) {
      invalidate();
      TG.ui.switchTab("planner");
      toSelect.value = pointId;
      TG.ui.toast("Postavljena ciljna tačka.", "success", 2000);
    },
    invalidate,
    clearPlan
  };
})();
