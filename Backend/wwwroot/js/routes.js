(() => {
  let editingRouteId = null;

  // Auth elementi
  const userBadge = document.getElementById("current-user-badge");
  const btnOpenAuth = document.getElementById("btn-open-auth");
  const btnLogout = document.getElementById("btn-logout");
  const authModeBtns = document.querySelectorAll("#auth-mode-switch .seg-btn");
  const loginForm = document.getElementById("login-form");
  const loginUserSelect = document.getElementById("login-user-select");
  const loginUsername = document.getElementById("login-username");
  const loginPassword = document.getElementById("login-password");
  const regPassword = document.getElementById("reg-password");
  const registerForm = document.getElementById("register-form");
  const regUsername = document.getElementById("reg-username");
  const regDisplayName = document.getElementById("reg-displayname");

  // Publish / Edit modal
  const publishModalTitle = document.querySelector("#publish-modal .modal-header h2");
  const publishForm = document.getElementById("publish-form");
  const pubName = document.getElementById("pub-name");
  const pubDesc = document.getElementById("pub-description");
  const pubSubmitBtn = publishForm.querySelector('button[type="submit"]');

  // Feed i detalji ruta
  const routesSort = document.getElementById("routes-sort");
  const routesOnlyMine = document.getElementById("routes-only-mine");
  const recsList = document.getElementById("recommendations-list");
  const routesList = document.getElementById("routes-list");
  const sectionBlocks = document.querySelectorAll("#tab-routes .section-block, #tab-routes .toolbar");

  const routeDetail = document.getElementById("route-detail");
  const btnCloseDetail = document.getElementById("btn-close-route-detail");
  const ownerActions = document.getElementById("route-owner-actions");
  const btnEditRoute = document.getElementById("btn-edit-route");
  const btnDeleteRoute = document.getElementById("btn-delete-route");
  const rdName = document.getElementById("rd-name");
  const rdMeta = document.getElementById("rd-meta");
  const rdClosedWarning = document.getElementById("rd-closed-warning");
  const rdDescription = document.getElementById("rd-description");
  const rdDistance = document.getElementById("rd-distance");
  const rdDuration = document.getElementById("rd-duration");
  const rdElevation = document.getElementById("rd-elevation");
  const rdRating = document.getElementById("rd-rating");
  const rdPoints = document.getElementById("rd-points");
  const rateForm = document.getElementById("rate-form");
  const rateScore = document.getElementById("rate-score");
  const rateComment = document.getElementById("rate-comment");
  const rdRatingsList = document.getElementById("rd-ratings-list");

  let activeRouteData = null;

  // ==================== KORISNICI I PRIJAVA ====================

  function setCurrentUser(user) {
    TG.state.currentUser = user;
    if (user) {
      userBadge.textContent = `👤 ${user.displayName} (@${user.username})`;
      userBadge.classList.remove("hidden");
      btnOpenAuth.classList.add("hidden");
      btnLogout.classList.remove("hidden");
    } else {
      userBadge.classList.add("hidden");
      btnOpenAuth.classList.remove("hidden");
      btnLogout.classList.add("hidden");
      routesOnlyMine.checked = false;
    }
    loadRoutesAndRecs();
    if (TG.state.activeRouteId) openRouteDetail(TG.state.activeRouteId);
  }

  async function loadUsersForSelect() {
    try {
      const users = await TG.api.getUsers();
      loginUserSelect.innerHTML = `<option value="">— Izaberi ili unesi ručno —</option>`;
      for (const u of users) {
        const opt = document.createElement("option");
        opt.value = u.username;
        opt.textContent = `${u.displayName} (@${u.username}) · ${u.routesCount} ruta`;
        loginUserSelect.appendChild(opt);
      }
    } catch {
      // Ignoriši ako baza još nije spremna
    }
  }

  authModeBtns.forEach((btn) => {
    btn.addEventListener("click", () => {
      const isLogin = btn.dataset.auth === "login";
      authModeBtns.forEach((b) => b.classList.toggle("active", b === btn));
      loginForm.classList.toggle("hidden", !isLogin);
      registerForm.classList.toggle("hidden", isLogin);
    });
  });

  loginUserSelect.addEventListener("change", () => {
    if (loginUserSelect.value) loginUsername.value = loginUserSelect.value;
  });

  btnOpenAuth.addEventListener("click", () => {
    loadUsersForSelect();
    TG.ui.openModal("auth-modal");
  });

  btnLogout.addEventListener("click", async () => {
    try {
      await TG.api.logout();
      setCurrentUser(null);
      TG.ui.toast("Uspešno si se odjavio.");
    } catch (err) {
      TG.ui.toast(err.message, "error");
    }
  });

  loginForm.addEventListener("submit", async (e) => {
    e.preventDefault();
    try {
      const user = await TG.api.login(loginUsername.value.trim(), loginPassword.value);
      setCurrentUser(user);
      TG.ui.closeModal("auth-modal");
      loginForm.reset();
      TG.ui.toast(`Dobrodošao nazad, ${user.displayName}!`, "success");
    } catch (err) {
      TG.ui.toast(err.message, "error");
    }
  });

  registerForm.addEventListener("submit", async (e) => {
    e.preventDefault();
    try {
      const user = await TG.api.register({
        username: regUsername.value.trim(),
        password: regPassword.value,
        displayName: regDisplayName.value.trim()
      });
      setCurrentUser(user);
      TG.ui.closeModal("auth-modal");
      registerForm.reset();
      TG.ui.toast(`Nalog kreiran. Dobrodošao, ${user.displayName}!`, "success");
    } catch (err) {
      TG.ui.toast(err.message, "error");
    }
  });

  // ==================== FEED I PREPORUKE ====================

  function routeCardHtml(r, showReason = false) {
    const ratingText = r.ratingsCount > 0 ? `★ ${r.avgRating} (${r.ratingsCount})` : "Bez ocena";
    const authorName = r.author?.displayName || "Nepoznat autor";
    const closedBadge = r.hasClosedTrail ? `<span class="badge badge-danger">ODRON</span>` : "";

    return `
      <div class="route-card" data-route-id="${TG.ui.escapeHtml(r.id)}">
        <div class="route-card-top">
          <span class="route-card-title">${TG.ui.escapeHtml(r.name)}</span>
          ${closedBadge}
        </div>
        <div class="route-card-meta">
          <span>${TG.ui.escapeHtml(r.mountain || "Planina")}</span>
          <span>${r.totalDistance} km</span>
          <span>${TG.ui.formatDuration(r.totalDurationMin)}</span>
          <span>${ratingText}</span>
        </div>
        <div class="route-card-meta mt-sm">
          <span>+${r.elevationGain} m</span>
          <span>Maks. težina ${r.maxDifficulty}/5</span>
          <span>Autor: ${TG.ui.escapeHtml(authorName)}</span>
        </div>
        ${showReason && r.reason ? `<div class="muted mt-sm">${TG.ui.escapeHtml(r.reason)}</div>` : ""}
      </div>
    `;
  }

  async function loadRoutesAndRecs() {
    try {
      const userId = TG.state.currentUser?.id || null;
      const [routes, recs] = await Promise.all([
        TG.api.getRoutes({
          mountain: TG.state.selectedMountain || null,
          userId: routesOnlyMine.checked && userId ? userId : null,
          sort: routesSort.value
        }),
        TG.api.getRecommendations(userId)
      ]);

      recsList.innerHTML =
        recs.length > 0
          ? recs.map((r) => routeCardHtml(r, true)).join("")
          : `<p class="muted">Nema dostupnih preporuka.</p>`;

      routesList.innerHTML =
        routes.length > 0
          ? routes.map((r) => routeCardHtml(r, false)).join("")
          : `<p class="muted">Nema objavljenih ruta za izabrani filter.</p>`;
    } catch (err) {
      TG.ui.toast(`Greška pri učitavanju ruta: ${err.message}`, "error");
    }
  }

  function showListView() {
    TG.state.activeRouteId = null;
    activeRouteData = null;
    routeDetail.classList.add("hidden");
    sectionBlocks.forEach((el) => el.classList.remove("hidden"));
    TG.map.clearHighlight();
  }

  async function openRouteDetail(routeId) {
    try {
      const r = await TG.api.getRoute(routeId);
      TG.state.activeRouteId = r.id;
      activeRouteData = r;

      sectionBlocks.forEach((el) => el.classList.add("hidden"));
      routeDetail.classList.remove("hidden");

      rdName.textContent = r.name;
      const author = r.author?.displayName || "Nepoznat autor";
      rdMeta.textContent = `${r.mountain || "Planina"} · Maks. težina ${r.maxDifficulty}/5 · Autor: ${author}`;
      rdClosedWarning.classList.toggle("hidden", !r.hasClosedTrail);
      rdDescription.textContent = r.description || "Bez opisa.";

      rdDistance.textContent = `${r.totalDistance} km`;
      rdDuration.textContent = TG.ui.formatDuration(r.totalDurationMin);
      rdElevation.textContent = `+${r.elevationGain} m`;
      rdRating.textContent = r.ratingsCount > 0 ? `★ ${r.avgRating} (${r.ratingsCount})` : "Bez ocena";

      const validPoints = (r.points || []).filter(Boolean);
      rdPoints.innerHTML = validPoints
        .map(
          (p) => `
          <li>
            <strong>${TG.ui.escapeHtml(p.name)}</strong>
            <span class="muted">(${p.elevation}m · ${TG.ui.typeLabel(p.type)})</span>
          </li>
        `
        )
        .join("");

      const isOwner = TG.state.currentUser && r.author?.id === TG.state.currentUser.id;
      ownerActions.classList.toggle("hidden", !isOwner);

      const ratings = (r.ratings || []).filter(Boolean);
      if (ratings.length === 0) {
        rdRatingsList.innerHTML = `<p class="muted">Još uvek nema ocena. Budi prvi koji će oceniti ovu rutu.</p>`;
      } else {
        rdRatingsList.innerHTML = ratings
          .map((rt) => {
            const isMine = TG.state.currentUser?.id === rt.userId;
            return `
              <div class="rating-item">
                <div class="rating-item-head">
                  <span>${TG.ui.escapeHtml(rt.displayName)}</span>
                  <span>
                    ${"★".repeat(rt.score)}${"☆".repeat(5 - rt.score)}
                    ${isMine ? `<button class="btn-link" data-delete-my-rating="1">Obriši</button>` : ""}
                  </span>
                </div>
                ${rt.comment ? `<div>${TG.ui.escapeHtml(rt.comment)}</div>` : ""}
              </div>
            `;
          })
          .join("");
      }

      if (validPoints.length >= 2) {
        TG.map.highlightPath(validPoints);
      }
    } catch (err) {
      TG.ui.toast(err.message, "error");
    }
  }

  // Klik na karticu rute u listi ili preporukama
  [routesList, recsList].forEach((container) => {
    container.addEventListener("click", (e) => {
      const card = e.target.closest("[data-route-id]");
      if (card) openRouteDetail(card.dataset.routeId);
    });
  });

  btnCloseDetail.addEventListener("click", showListView);
  routesSort.addEventListener("change", loadRoutesAndRecs);
  routesOnlyMine.addEventListener("change", () => {
    if (routesOnlyMine.checked && !TG.state.currentUser) {
      routesOnlyMine.checked = false;
      TG.ui.toast("Prijavi se da vidiš svoje rute.", "warning");
      TG.ui.openModal("auth-modal");
      return;
    }
    loadRoutesAndRecs();
  });

  // ==================== OBJAVA, IZMENA, BRISANJE I OCENJIVANJE ====================

  function openPublishModal(plan) {
    editingRouteId = null;
    publishModalTitle.textContent = "Objavi planiranu rutu";
    pubSubmitBtn.textContent = "Objavi";
    const pts = plan.points || [];
    pubName.value = pts.length >= 2 ? `${pts[0].name} → ${pts[pts.length - 1].name}` : "";
    pubDesc.value = "";
    TG.ui.openModal("publish-modal");
  }

  btnEditRoute.addEventListener("click", () => {
    if (!activeRouteData) return;
    editingRouteId = activeRouteData.id;
    publishModalTitle.textContent = "Izmeni rutu";
    pubSubmitBtn.textContent = "Sačuvaj izmene";
    pubName.value = activeRouteData.name;
    pubDesc.value = activeRouteData.description || "";
    TG.ui.openModal("publish-modal");
  });

  publishForm.addEventListener("submit", async (e) => {
    e.preventDefault();
    if (!TG.state.currentUser) {
      TG.ui.toast("Potrebna je prijava.", "warning");
      return;
    }

    try {
      if (editingRouteId) {
        await TG.api.updateRoute(editingRouteId, {
          name: pubName.value.trim(),
          description: pubDesc.value.trim()
        });
        TG.ui.closeModal("publish-modal");
        TG.ui.toast("Ruta je izmenjena.", "success");
        await loadRoutesAndRecs();
        await openRouteDetail(editingRouteId);
      } else {
        const plan = TG.state.lastPlan;
        if (!plan || !plan.pointIds?.length) {
          TG.ui.closeModal("publish-modal");
          TG.ui.toast("Izračunaj rutu ponovo.", "warning");
          return;
        }

        const created = await TG.api.createRoute({
          name: pubName.value.trim(),
          description: pubDesc.value.trim(),
          mountain: plan.points?.[0]?.mountain || null,
          pointIds: plan.pointIds
        });
        TG.ui.closeModal("publish-modal");
        TG.ui.toast("Ruta je uspešno objavljena!", "success");
        TG.ui.switchTab("routes");
        await loadRoutesAndRecs();
        await openRouteDetail(created.id);
      }
    } catch (err) {
      if (!editingRouteId && [400, 409].includes(err.status)) {
        TG.ui.closeModal("publish-modal");
        TG.planner.invalidate();
        await TG.map.loadNetwork(false);
        TG.events.emit("routes-changed");
      }
      TG.ui.toast(err.message, "error");
    }
  });

  btnDeleteRoute.addEventListener("click", async () => {
    if (!activeRouteData || !TG.state.currentUser) return;
    if (!confirm(`Trajno obrisati rutu "${activeRouteData.name}"?`)) return;
    try {
      await TG.api.deleteRoute(activeRouteData.id);
      TG.ui.toast("Ruta je obrisana.", "success");
      showListView();
      await loadRoutesAndRecs();
    } catch (err) {
      TG.ui.toast(err.message, "error");
    }
  });

  rateForm.addEventListener("submit", async (e) => {
    e.preventDefault();
    if (!TG.state.activeRouteId) return;
    if (!TG.state.currentUser) {
      TG.ui.toast("Prijavi se da bi ocenio rutu.", "warning");
      TG.ui.openModal("auth-modal");
      return;
    }

    try {
      await TG.api.rateRoute(TG.state.activeRouteId, {
        score: Number(rateScore.value),
        comment: rateComment.value.trim()
      });
      rateComment.value = "";
      TG.ui.toast("Ocena je sačuvana.", "success");
      await loadRoutesAndRecs();
      await openRouteDetail(TG.state.activeRouteId);
    } catch (err) {
      TG.ui.toast(err.message, "error");
    }
  });

  rdRatingsList.addEventListener("click", async (e) => {
    if (!e.target.closest("[data-delete-my-rating]")) return;
    if (!TG.state.activeRouteId || !TG.state.currentUser) return;
    try {
      await TG.api.deleteRating(TG.state.activeRouteId, TG.state.currentUser.id);
      TG.ui.toast("Tvoja ocena je obrisana.", "success");
      await loadRoutesAndRecs();
      await openRouteDetail(TG.state.activeRouteId);
    } catch (err) {
      TG.ui.toast(err.message, "error");
    }
  });

  TG.events.on("routes-changed", () => {
    loadRoutesAndRecs();
    if (TG.state.activeRouteId) openRouteDetail(TG.state.activeRouteId);
  });

  TG.routes = { openPublishModal, loadRoutesAndRecs };

  TG.events.on("session-expired", () => {
    TG.ui.closeModal("publish-modal");
    setCurrentUser(null);
    TG.ui.openModal("auth-modal");
  });

  document.addEventListener("DOMContentLoaded", async () => {
    try {
      const user = await TG.api.session();
      if (!TG.state.currentUser) setCurrentUser(user);
    } catch (err) {
      TG.ui.toast(err.message, "error");
      loadRoutesAndRecs();
    }
  });
})();
